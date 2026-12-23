using System;
using Code.dungeon.ui;
using HarmonyLib;
using UnityEngine;
using static KrumitAccess.Words;

namespace KrumitAccess
{
    // DefeatScreen has its own lifecycle and is never pushed on the UI stack.
    // Present it to the mod only, underneath real dialogs such as level unlocks.
    internal sealed class ResultPanel : StackableUi
    {
        public DefeatScreen View;
        public string Outcome;
        public bool Ready;
        public bool Closing;
        public bool Announced;
        public GameObject GetGameObject() => View ? View.gameObject : null;
        public bool IsDismissable() => false;
        public bool PopAutomaticallyOnDismiss() => false;
        public void OnDismiss() { }
        public void OnGainFocus() { }
        public void OnLoseFocus() { }
        public void OnKeyPress(KeyCode key) { }
    }

    public sealed partial class Plugin
    {
        ResultPanel results;
        FinalBoard finalBoard;
        ScoreBreakdown breakdown;
        bool reviewing;

        static bool ResultPage(StackableUi t) => t is ResultPanel || t is SummaryScreen || t is ScoreCalculationDialog;

        [HarmonyPrefix, HarmonyPatch(typeof(PlayerDeathTask), "StartExecute")]
        static void RememberBoard()
        {
            if (!Enabled) return;
            instance.FinishRound();
            instance.ClearForecast();
            instance.results = new ResultPanel();
            instance.finalBoard = null;
            instance.ClearTargets();
            var tiles = Run?.Board?.Tiles;
            if (tiles?.Count != 9) return;
            var copy = new FinalBoard(instance.cell);
            for (int i = 0; i < 9; ++i)
            {
                var card = tiles[i];
                string name = Cards.Name(card);
                try { copy.Set(i, name, Cards.Details(card, Cards.GoldCost(card)), Cards.Illustration(card)); }
                catch (Exception ex)
                {
                    copy.Set(i, name, "", "No art description available");
                    instance.Report(ex);
                }
                try { copy.SetKeywords(i, Keywords.For(card)); }
                catch (Exception ex) { instance.Report(ex); }
            }
            instance.finalBoard = copy;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(DefeatScreen), "Show")]
        static void ShowResults(DefeatScreen __instance, int xpEarned, GameState metaState)
        {
            if (!Enabled) return;
            if (metaState.IsVictory) instance.finalBoard = null;
            else if (instance.finalBoard == null) RememberBoard();
            instance.results = new ResultPanel {
                View = __instance,
                Outcome = Join(metaState.IsVictory ? "Victory" : "Game over", "Score " + xpEarned)
            };
        }

        // The native Continue button is created after XP and any unlocks.
        [HarmonyPostfix, HarmonyPatch(typeof(DefeatScreen), "SetupAndShowBottomBar")]
        static void ContinueReady(DefeatScreen __instance)
        {
            if (!Enabled || instance.results?.View != __instance) return;
            instance.results.Ready = true;
            if (ReferenceEquals(Top, instance.results))
            {
                instance.menu.Reset();
                instance.announceAt = Time.unscaledTime;
                instance.retryAt = instance.announceAt + 1.6f;
            }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(DefeatScreen), "Dismiss")]
        static void ClosingResults(DefeatScreen __instance)
        {
            if (!Enabled || instance.results?.View != __instance) return;
            instance.results.Closing = true;
            instance.reviewing = false;
            instance.menu.Reset();
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Cleanup), "Reset")]
        static void ForgetResults()
        {
            if (!Enabled) return;
            instance.results = null;
            instance.travel = null;
            instance.mainMenu = null;
            instance.finalBoard = null;
            instance.reviewing = false;
            instance.breakdown = null;
        }

        // The default summary registers a Pop listener which clears the stack
        // while Pop still indexes it. Run the same navigation just after Pop.
        // History screens supply their own callback and must keep it.
        [HarmonyPrefix, HarmonyPatch(typeof(UiStackManager), "Pop")]
        static void BeforeSummaryPop(string channel, out SummaryScreen __state)
        {
            __state = null;
            if (!Enabled || channel != "main" || !(UiStackManager.Peek(channel) is SummaryScreen summary) ||
                summary.OnDismissAction != null) return;
            __state = summary;
            summary.OnDismissAction = () => { };
        }

        [HarmonyPostfix, HarmonyPatch(typeof(UiStackManager), "Pop")]
        static void AfterSummaryPop(SummaryScreen __state)
        {
            if (__state == null) return;
            __state.OnDismissAction = null;
            SceneNavigator.GoToMainMenu();
        }

        static ScoreBreakdown ReadRows(ScoreCalculationDialog screen)
        {
            var score = new ScoreBreakdown();
            for (int i = 0; i < screen.contentRoot.childCount; ++i)
            {
                var child = screen.contentRoot.GetChild(i);
                if (!child.gameObject.activeSelf) continue;
                var row = child.GetComponent<ScoreCalculationRow>();
                if (row) score.Add(row.label.text, row.value.text);
            }
            return score;
        }

        bool ReviewAvailable(StackableUi top) => finalBoard != null && ResultPage(top) &&
            !(top is ResultPanel panel && (!panel.View || panel.Closing));

        void ToggleReview()
        {
            reviewing = !reviewing;
            if (!reviewing && Top is ResultPanel panel && panel.Ready)
            {
                // The XP animation may have finished while reading the board.
                menu.Scan(panel);
                if (menu.HasFocus) announceAt = 0;
            }
            Say(reviewing ? Join(finalBoard.Focus, "Final dungeon. Read only. Tab for results") : FocusDescription());
        }

        bool HandleResults(StackableUi top, bool confirm)
        {
            bool back = Press(KeyCode.Backspace) || Up(KeyCode.Escape);
            if (reviewing)
            {
                Consume();
                if (back) ToggleReview();
                else if (confirm) Say("Final dungeon. Read only. Tab for results");
                else if (TryBoardMove(finalBoard.Cell, DX, DY, out int next))
                    Say(finalBoard.FocusAt(next));
                return true;
            }
            if (top is ScoreCalculationDialog dialog)
            {
                Consume();
                if (back || confirm) Back(dialog);
                else Say(breakdown.Step(DX + DY));
                return true;
            }
            if (top is ResultPanel panel && (!panel.Ready || panel.Closing))
            {
                if (!panel.Closing) Say(FocusDescription());
                return true;
            }
            return false;
        }
    }
}
