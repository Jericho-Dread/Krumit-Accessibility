using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using static KrumitAccess.Words;

namespace KrumitAccess
{
    public sealed partial class Plugin
    {
        Tile source, target;
        Belt owner;
        bool resolving;
        readonly List<Tile> targets = new List<Tile>();
        static readonly System.Reflection.FieldInfo listeners = AccessTools.Field(typeof(TileTargetBehavior), "Targeted");

        bool Targeting
        {
            get
            {
                if (source == null) return false;
                if (Run != null && Run.Battle == null && owner.ContainsTile(source) && owner.IsTileSelected(source)) return true;
                ClearTargets();
                return false;
            }
        }

        void ClearTargets()
        {
            source = target = null;
            owner = null;
            resolving = false;
            targets.Clear();
        }

        void SetTargets(Tile card, Belt belt)
        {
            ClearTargets();
            source = card;
            owner = belt;
            hud = false;
            hover = lastSlot = null;
            target = Cell;
            RefreshTargets(0);
        }

        void BeginTargets(Tile card, Belt belt, int slot)
        {
            SetTargets(card, belt);
            Say(Join($"Slot {slot+1}. Equipped", Cards.Describe(card), DescribeTarget(),
                "Arrows move between targets. Space to use. Backspace to put back"));
        }

        // Destroy is deferred in Unity. A former targeting component may still
        // exist on the same tile for one frame after changing equipment.
        TileTargetBehavior Handler(Tile tile)
        {
            if (tile?.View == null) return null;
            foreach (var handler in tile.View.GetComponents<TileTargetBehavior>())
                if (handler.isActiveAndEnabled && listeners.GetValue(handler) is Delegate callback &&
                    callback.GetInvocationList().Any(d => d.Target is TargetedEffect effect && effect.Tile == source))
                    return handler;
            return null;
        }

        bool RefreshTargets(int delta)
        {
            targets.Clear();
            var legal = source.GetValidTargets();
            foreach (var tile in Run.Board.Tiles)
                if (tile != null && legal.Contains(tile) && Handler(tile)) targets.Add(tile);
            foreach (var tile in legal)
                if (tile != null && !targets.Contains(tile) && Handler(tile)) targets.Add(tile);
            int index = ChoiceInput.Step(targets, target, delta, wrapBoard, out bool retained);
            target = index < 0 ? null : targets[index];
            int position = target == null ? -1 : Run.Board.Tiles.IndexOf(target);
            if (position >= 0) cell = position;
            return retained;
        }

        string Position(Tile tile)
        {
            int square = Run.Board.Tiles.IndexOf(tile);
            if (square >= 0) return Coordinates(square);
            int slot = Run.Belt.IndexOfTile(tile);
            if (slot >= 0) return "Inventory slot " + (slot+1);
            slot = owner.IndexOfTile(tile);
            return slot < 0 ? "" : "Slot " + (slot+1);
        }

        string DescribeTarget()
        {
            if (target == null) return "No valid targets. Backspace to put back";
            string cost = Run.Board.Tiles.Contains(target) ? Cards.GoldCost(target) : "";
            return Cards.Describe(target, cost, Join($"Target {targets.IndexOf(target)+1} of {targets.Count}", Position(target)));
        }

        void TargetNumber(Tile card)
        {
            if (card == source) PutBack();
            else Say(Join("Targeting with " + Cards.Name(source), "Backspace to put back first"));
        }

        void PutBack()
        {
            if (resolving) return;
            resolving = true;
            try { Timeline.Instance.QueueAction(new SelectTileInBeltTask(source, owner, false)); }
            catch { resolving = false; throw; }
        }

        void HandleTarget(bool confirm)
        {
            if (resolving) return;
            if (Press(KeyCode.Backspace)) { PutBack(); return; }
            var previous = target;
            int delta = confirm ? 0 : DX + DY;
            bool retained = RefreshTargets(delta);
            if (!confirm || !retained)
            {
                if (retained && delta != 0)
                {
                    if (!wrapBoard && ReferenceEquals(previous, target)) { PlayWall(); return; }
                    if (wrapBoard) PlayEdge(Run.Board.Tiles.IndexOf(previous), Run.Board.Tiles.IndexOf(target), DX, DY);
                }
                Say(DescribeTarget());
                return;
            }
            var handler = Handler(target);
            if (!handler) { Say("Target unavailable. Use arrows to review targets"); return; }
            resolving = true;
            try { handler.OnPointerUp(new PointerEventData(EventSystem.current)); }
            catch { resolving = false; throw; }
        }
    }
}
