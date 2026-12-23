using System;
using System.Linq;
using System.Collections.Generic;
using static KrumitAccess.Words;

namespace KrumitAccess
{
    internal static class Cards
    {
        static string Safely(Func<string> value, string fallback = "")
        {
            try { return value() ?? fallback; } catch { return fallback; }
        }

        public static string Name(Tile t)
        {
            if (t == null || t is EmptyTile) return "Empty";
            string name = Safely(t.GetName, t.Name);
            return string.IsNullOrWhiteSpace(name) ? Label(t.Id) : name;
        }

        public static string EffectText(Tile tile)
        {
            try { return tile.GetDescription() ?? ""; }
            catch
            {
                // Some effects require a live dungeon or a selected target.
                var dynamicText = tile.EffectsReadOnly.OfType<DynamicDescription>().LastOrDefault();
                string text = dynamicText?.BaseDescription ?? tile.Description ?? "";
                var args = dynamicText?.Args ?? tile.DescriptionArgs;
                return Words.FormatPreview(text, args);
            }
        }

        public static bool Hidden(string effect) => !string.IsNullOrEmpty(effect) &&
            effect == StringResource.Challenge.UnidentifiedDescription;

        public static Attack NextAttack(Monster m) => m.CurrentAttack ?? m.Attacks?.ElementAtOrDefault(m.AttackIndex);
        public static string Health(Hero h)
        {
            if (h?.Hp == null) return "No hero";
            // Hero.MaxHp walks the dungeon belt, which doesn't exist during setup.
            var run = CurrentRun.Dungeon;
            int max = run?.Belt != null && ReferenceEquals(h, run.Hero) ? h.MaxHp : h.Hp.Max;
            return $"HP {h.CurrentHp} of {max}";
        }
        static string Buffs(IEnumerable<Buff> buffs) => string.Join(", ", buffs.Select(b => (b.Name ?? b.Id) +
            (b.IsStackable ? " " + b.NumberRepresentation : "")));
        public static string Stats(Hero h)
        {
            if (h == null) return "No hero";
            return Join(h.Name, Health(h), "Attack " + h.Attack.Current,
                CurrentRun.Dungeon?.Hero == h ? Safely(() => "Block " + h.BlockAmount) : "",
                Safely(() => Buffs(h.SafeBuffList)));
        }
        public static string Perks(Hero h) => h?.Perks == null || h.Perks.Count == 0 ? "No perks" :
            Join(h.Perks.Select(p => Join(p.Name, Safely(p.GetDescription, p.Description))).ToArray());

        public static string Intent(Monster m)
        {
            if (m == null || m.CurrentHp <= 0) return "";
            if (!m.CanAttack()) return m.IsStunned ? "Next, stunned. Cannot attack" : "Next, cannot attack";
            // The board normally has the pattern but no live CurrentAttack
            // until battle begins. Never advance or generate an attack here.
            bool live = CurrentRun.Dungeon?.Battle?.Monster == m;
            var a = NextAttack(m);
            if (a == null) return "Next move unknown";
            int damage = a.Damage;
            if (live && damage > 0) damage = ModifiedDamage(a, damage);
            int hits = a.Details.Count(d => d.Type == AttackDetail.DetailType.Damage);
            bool piercing = a.Details.Any(d => d.Type == AttackDetail.DetailType.Piercing);
            int healing = live ? a.Healing : a.Details.Where(d => d.Type == AttackDetail.DetailType.Healing).Sum(d => d.Value);
            string name = string.IsNullOrWhiteSpace(a.Name) ? (damage > 0 ? "attack" : "action") : a.Name;
            var specials = a.Details.Where(d => d.Type == AttackDetail.DetailType.Special).Select(d => d.Description);
            return Join(a.IsNoop ? "Next, no attack" : "Next, " + name, a.IsQuick ? "Quick" : "",
                m.IsFrozen ? "Frozen" : "", piercing ? "Piercing" : "",
                hits > 1 ? $"{hits} hits for {damage} damage total" : a.Damage > 0 ? damage + " damage" : "",
                healing > 0 ? "Heals " + healing : "", a.Armor > 0 ? "Gains " + a.Armor + " block" : "",
                a.SelfDamage != 0 ? Math.Abs(a.SelfDamage) + " self damage" : "",
                a.IsPoisonous ? "Poison" : "", a.IsWounding ? "Wound" : "", a.IsDisarm ? "Disarm" : "",
                a.Buff?.Name, Join(specials.ToArray()), Safely(() => a.Description));
        }

        static int ModifiedDamage(Attack attack, int fallback)
        {
            try { return attack.ModifiedDamage; } catch { return fallback; }
        }

        public static string GoldCost(Tile t) => t is BuyableItem buy && !t.HideGoldCost ?
            Safely(() => buy.GetAdjustedGoldCost() is int n && n >= 0 ? n + " gold" : "") : "";

        static readonly System.Reflection.FieldInfo usePrice = HarmonyLib.AccessTools.Field(
            typeof(Code.dungeon.effects.RequireConfirmationWithGoldCost), "_goldCost");

        // This is the live price charged by the confirmation button, independent of acquisition.
        static string UseCost(Tile t)
        {
            if (t == null || usePrice == null) return "";
            foreach (var effect in t.EffectsReadOnly)
                if (effect is Code.dungeon.effects.RequireConfirmationWithGoldCost &&
                    usePrice.GetValue(effect) is ValueProvider.IProvidesValue<int> price)
                    return Safely(() => MenuText.UseCost(price.Value, CurrentRun.Dungeon?.Gold));
            return "";
        }

        static string Brief(Tile t) => Join(Name(t), UseCost(t));

        public static string Describe(Tile t, string cost = null, string position = null) =>
            TileAt(Name(t), Details(t, cost), position);

        public static string Details(Tile t, string cost = null)
        {
            if (t == null || t is EmptyTile) return "";
            if (t is Monster m)
                return Join(Safely(() => Intent(m), "Next move unknown"), m.IsBoss ? "Boss" : m.IsElite ? "Elite" : "Monster",
                    $"{m.CurrentHp} of {m.MaxHp} HP", m.Block > 0 ? "Block " + m.Block : "",
                    m.Armor > 0 ? "Armor " + m.Armor : "",
                    Buffs(m.SafeBuffList), m.SpecialDescription);
            string effect = EffectText(t);
            if (Hidden(effect)) return Join(cost, effect);
            string detail = "", type = Label(t.GetType().Name);
            Stat durability = null;
            if (t is Item item)
            {
                type = item.ItemType == ItemType.Other ? "Item" : Label(item.ItemType.ToString());
                durability = item.Durability;
                detail = Safely(() => item.DamageAmount > 0 ? item.DamageAmount + " damage" : "");
            }
            else if (t is Ability ability) durability = ability.Durability;
            else if (t is Minion minion)
            {
                if (minion.CurrentHp <= 0) return "Defeated";
                detail = $"{minion.CurrentHp} HP, attack {minion.Attack}, armor {minion.Armor}";
                if (minion is Code.dungeon.effects.Companion pet && pet.Belt != null)
                    detail = Join(detail, "Abilities", string.Join(", ", pet.Belt.Tiles.Skip(1).Where(x => x != null).Select(Brief)));
            }
            return CardDetails(Join(cost, UseCost(t)),
                durability == null ? "" : ActionFeed.DurabilityDetail(durability.Current, durability.Max, Gear(t)),
                type, detail, Safely(() => t.BlockAdded > 0 ? "Block " + t.BlockAdded : ""),
                t.IsPassive, effect);
        }

        public static bool Gear(Tile tile) => tile is Item item &&
            (item.ItemType == ItemType.Attack || item.ItemType == ItemType.Armor);

        public static string Illustration(Tile t)
        {
            if (t == null) return "No card in focus";
            if ((t is Item || t is Ability) && Hidden(EffectText(t))) return Join(Name(t), "Question mark");
            string text = null;
            if (t is Item item) text = Art("items", item.Sprite) ?? Safely(() => Art("items", item.View.Sprite.sprite.name));
            else if (t is Ability ability) text = Art("abilities", ability.Sprite) ?? Safely(() => Art("abilities", ability.View.Icon.sprite.name));
            else if (t is Monster m) text = Art("creatures", m.SpineAsset);
            else if (t is Minion minion) text = Art("creatures", minion.SpineAsset);
            return Join(Name(t), string.IsNullOrEmpty(text) ? "No art description available" : text);
        }

        public static string Slot(Belt belt, int index, bool full)
        {
            var tile = belt.Tiles[index];
            return Join("Slot " + (index + 1), tile != null && belt.IsTileSelected(tile) ? "Equipped" : "",
                full ? Describe(tile) : Brief(tile));
        }
    }
}
