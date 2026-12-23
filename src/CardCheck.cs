using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using static KrumitAccess.Words;

namespace KrumitAccess
{
    public sealed partial class Plugin
    {
        // Opt-in only. Follow the same public factory list as AllTiles, but
        // inspect detached instances and never acquire, equip or play a tile.
        IEnumerator CheckCards()
        {
            var factories = typeof(TileFactory).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(m => m.ReturnType == typeof(Tile) && m.GetParameters().Length == 0).ToArray();
            var terms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var issues = new List<string>();
            var prices = new Dictionary<string, int> { ["Tier1CompanionAbility"] = 1, ["Tier2CompanionAbility"] = 3,
                ["Tier3CompanionAbility"] = 5, ["PetFood"] = 4 };
            int read = 0, missing = 0, ranged = 0, variable = 0;
            var placeholder = new Regex(@"\{\d+\}|<sprite|<link|icon \d+|#\w+|\b(ranged|passive)[.: ]+\1\b", RegexOptions.IgnoreCase);
            var budget = System.Diagnostics.Stopwatch.StartNew();
            foreach (var factory in factories)
            {
                if (budget.ElapsedMilliseconds >= 4)
                {
                    yield return null;
                    if (!previousMenu || !previousMenu.activeInHierarchy || Top != null)
                    {
                        Logger.LogInfo("Card check stopped on leaving main menu");
                        yield break;
                    }
                    budget.Restart();
                }
                try
                {
                    var tile = TileFactory.TileById(factory.Name, GlobalProvider.Provider);
                    string label = Speech.Pronounce(Cards.Describe(tile));
                    if (prices.TryGetValue(factory.Name, out int price) && label.Contains(price + " gold to use"))
                        prices.Remove(factory.Name);
                    string effect = tile is Monster ? "" : Cards.EffectText(tile);
                    if (Clean(Cards.Name(tile)).Length == 0 || string.IsNullOrWhiteSpace(label))
                        issues.Add(factory.Name + " missing name");
                    if (tile is Ability && string.IsNullOrWhiteSpace(effect))
                    {
                        missing++;
                        issues.Add(factory.Name + " missing ability text");
                    }
                    if (effect.Contains("variable")) variable++;
                    if (tile is Item item && item.ItemType == ItemType.Ranged)
                    {
                        ranged++;
                        if (Regex.Matches(label, @"\branged\b", RegexOptions.IgnoreCase).Count > 1)
                            issues.Add(factory.Name + " repeated Ranged");
                    }
                    var problem = placeholder.Match(label);
                    if (problem.Success) issues.Add(factory.Name + " unexpanded " + problem.Value);
                    var cardTerms = Keywords.Collect(tile, new List<string>());
                    foreach (string id in cardTerms.Ids)
                    {
                        if (!terms.Add(id)) continue;
                        string definition = Keywords.Definition(id);
                        if (definition.Length == 0 || placeholder.IsMatch(definition))
                            issues.Add(factory.Name + " check term " + id);
                    }
                    if (factory.Name == "HuntersRifle" || factory.Name == "Frenzy" || factory.Name == "TakeAim")
                        Logger.LogInfo($"Card check: {factory.Name} terms {string.Join(", ", cardTerms.Ids)}");
                    read++;
                }
                catch (Exception ex) { issues.Add(factory.Name + " " + ex.GetBaseException().GetType().Name); }
            }
            foreach (var name in prices.Keys) issues.Add(name + " missing use price");
            Logger.LogInfo($"Companion check: {4 - prices.Count}/4 prices");
            foreach (string issue in issues) Logger.LogInfo("Card check review: " + issue);
            Logger.LogInfo($"Card check complete: {read}/{factories.Length} cards, {ranged} ranged, {terms.Count} term IDs, {variable} contextual previews, {missing} empty abilities, {issues.Count} review items");
        }
    }
}
