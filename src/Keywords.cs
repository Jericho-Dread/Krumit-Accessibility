using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Code.dungeon.ui;
using static KrumitAccess.Words;

namespace KrumitAccess
{
    internal static class Keywords
    {
        // StringResource contains the same localized labels and help text used
        // by KeywordUtil, even when a card has no visible text component yet.
        static readonly Dictionary<string, FieldInfo> fields = typeof(StringResource.Keywords)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(string))
            .ToDictionary(f => f.Name.Replace("_", ""), StringComparer.OrdinalIgnoreCase);

        static string Text(string key) => fields.TryGetValue(key, out var field) ? field.GetValue(null) as string : null;

        internal static string Definition(string id)
        {
            if (id.StartsWith("card:", StringComparison.OrdinalIgnoreCase))
            {
                string key = id.Substring(5);
                if (key == "Frenzy") return Join(StringResource.Abilities.FRENZY, StringResource.Abilities.FRENZY_DESCRIPTION);
                // Only follow a direct card link, just like the game's tooltip.
                var factory = typeof(TileFactory).GetMethod(key, BindingFlags.Static | BindingFlags.Public);
                if (factory?.ReturnType != typeof(Tile) || factory.GetParameters().Length != 0) return "";
                var linked = TileFactory.TileById(key, GlobalProvider.Provider);
                if (linked == null) return "";
                var effect = Cards.EffectText(linked);
                return string.IsNullOrWhiteSpace(effect) ? Cards.Describe(linked) : Join(Cards.Name(linked), effect);
            }
            switch (id.ToLowerInvariant())
            {
                case "ranged": return "Ranged. Use this weapon on a valid dungeon target outside battle";
                case "mark": return Join(StringResource.Buffs.Marked, StringResource.Keywords.MarkDescription);
                case "frenzied": return Join(StringResource.Buffs.FRENZIED, string.Format(StringResource.Buffs.FRENZIED_DESCRIPTION, 2));
                case "disarm": return Join(StringResource.Buffs.DISARM, StringResource.Buffs.DISARM_DESCRIPTION);
            }
            string description = Text(id.Equals("stun", StringComparison.OrdinalIgnoreCase) ? "StunnedDescription" : id + "Description");
            return string.IsNullOrWhiteSpace(description) ? "" : Join(Text(id) ?? Label(id), description);
        }

        static void ReadBuff(CardTerms terms, List<string> states, Buff buff)
        {
            if (buff == null) return;
            if (buff.Id == "Marked") terms.Add("mark");
            else if (buff.Id == "FrenzyBuff")
                states.Add(Join(buff.Name, string.Format(StringResource.Buffs.FRENZIED_DESCRIPTION, buff.FlatDamageDealt)));
            else if (buff.Id == "Disarm" || buff.Id == "Wounded" || buff.Id == "Stunned" ||
                buff.Id == "Corrupted" || buff.Id == "Frozen" || buff.Id == "Regenerate" ||
                fields.ContainsKey(buff.Id ?? "")) terms.Add(buff.Id);
            else if (!string.IsNullOrEmpty(buff.Description) && !buff.Description.Contains("{0}"))
                states.Add(Join(buff.Name, buff.Description));
            else terms.Add(buff.Id);
        }

        static void ReadMonster(CardTerms terms, List<string> states, Monster enemy)
        {
            terms.Read(enemy.SpecialDescription);
            if (enemy.Block > 0) terms.Add("block");
            foreach (var buff in enemy.SafeBuffList) ReadBuff(terms, states, buff);
            if (enemy.CurrentHp <= 0 || !enemy.CanAttack()) return;
            var next = Cards.NextAttack(enemy);
            if (next == null) return;
            if (next.IsQuick) terms.Add("quick");
            if (next.IsPoisonous) terms.Add("poison");
            if (next.IsDisarm) terms.Add("disarm");
            if (next.IsWounding) terms.Add("wound");
            foreach (var part in next.Details)
            {
                if (part.Type == AttackDetail.DetailType.Piercing) terms.Add("piercing");
                if (part.Type == AttackDetail.DetailType.Armor) terms.Add("block");
                if (part.Type == AttackDetail.DetailType.Special) terms.Read(part.Description);
                ReadBuff(terms, states, part.Buff);
            }
            terms.Read(next.Description);
        }

        internal static CardTerms Collect(Tile tile, List<string> states)
        {
            var terms = new CardTerms();
            if (tile == null || tile is EmptyTile) return terms;
            if (tile is Monster monster)
            {
                ReadMonster(terms, states, monster);
                return terms;
            }
            string raw = Cards.EffectText(tile);
            if (Cards.Hidden(raw)) return terms;
            if (tile.Id == "Frenzy") terms.Add("card:Frenzy");
            if (tile is Item item && item.ItemType == ItemType.Ranged) terms.Add("ranged");
            if (tile is Minion ally)
            {
                terms.Add(ally is Code.dungeon.effects.Companion ? "companion" : "minion");
                foreach (var buff in ally.SafeBuffList) ReadBuff(terms, states, buff);
            }
            terms.Read(raw);
            if (tile.IsPassive) terms.Add("passive");
            if (tile.IsCurse) terms.Add("curse");
            if (tile.IsBlessing) terms.Add("blessing");
            if (tile.isShot) terms.Add("shot");
            if (tile.BlockAdded > 0) terms.Add("block");
            return terms;
        }

        static string Explain(CardTerms terms, List<string> states)
        {
            foreach (var id in terms.Ids)
            {
                try { states.Add(Definition(id)); }
                catch (Exception) { states.Add(Join(Label(id), "Definition unavailable")); }
            }
            string result = Join(states.ToArray());
            return result.Length == 0 ? "No keywords on this card" : result;
        }

        public static string For(Tile tile)
        {
            if (tile == null) return "No card in focus";
            var states = new List<string>();
            return Explain(Collect(tile, states), states);
        }

        public static string ForPerk(Trait perk)
        {
            if (perk == null) return "No perk in focus";
            return ForText(perk.GetDescription());
        }

        public static string ForText(string text)
        {
            var terms = new CardTerms();
            terms.Read(text);
            return Explain(terms, new List<string>());
        }
    }

    public sealed partial class Plugin
    {
        string KeywordHelp()
        {
            if (reviewing) return finalBoard.Keywords;
            var top = Top;
            if (top is DailyChallengeDialog daily) return Keywords.ForText(daily.Modifiers.text);
            if (top is TraitSelectionScreen traits)
                return Keywords.ForPerk(traits.Data.Traits.ElementAtOrDefault(Selection(top)));
            if (top == null && Targeting && Shift) return Keywords.For(source);
            var hero = RunSetup.Focused(top, menu.FocusedControl);
            if (hero != null && !(menu.FocusedControl is ClickMonitorBehavior))
                return Keywords.ForPerk(hero.Perks.FirstOrDefault());
            return Keywords.For(FocusCard());
        }
    }
}
