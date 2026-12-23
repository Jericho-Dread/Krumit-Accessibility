using System;
using System.Linq;
using static KrumitAccess.Words;

namespace KrumitAccess
{
    public sealed partial class Plugin
    {
        // Opt-in integration check. Read localized models after resources load.
        // Do not push a screen, initialize a challenge, or select a hero.
        void CheckRunSetup()
        {
            var mods = DailyChallengeUtil.AllMods;
            var heroes = HeroFactory.AllHeroes.Concat(mods.SelectMany(m => m.AvailableClasses)).Distinct().ToArray();
            int mutations = 0, characters = 0;
            foreach (var mod in mods)
            {
                try
                {
                    string effect = Clean(mod.Description);
                    string selected = RunSetup.DescribeOption(mod, true, true);
                    string other = RunSetup.DescribeOption(mod, false, false);
                    if (Clean(mod.Name).Length == 0 || effect.Length == 0 || !selected.Contains(effect) ||
                        !other.Contains(effect) || !selected.Contains(". Selected.") || !other.Contains(". Not selected."))
                        throw new InvalidOperationException("Missing effect or selection state");
                    Logger.LogInfo($"Setup check: {mod.GetType().Name}, effect length {effect.Length}");
                    mutations++;
                }
                catch (Exception ex) { Logger.LogWarning($"Setup check: {mod.GetType().Name} {ex}"); }
            }
            foreach (var id in heroes)
            {
                try
                {
                    var hero = HeroFactory.CreateHero(id);
                    string label = RunSetup.DescribeHero(hero, null);
                    var all = HeroFactory.AllHeroes;
                    var baseOnly = all.Where(c => c != HeroClass.hunter).ToArray();
                    if (RunSetup.DescribeHero(hero, null, owned: all).Contains("DLC required") ||
                        RunSetup.DescribeHero(hero, null, owned: baseOnly).Contains("DLC required") != (id == HeroClass.hunter))
                        throw new InvalidOperationException("DLC availability mismatch");
                    string perk = Clean(hero.Perks[0].GetDescription());
                    if (hero.HeroClass != id || perk.Length == 0 || !label.Contains(perk) ||
                        !label.Contains(Clean(hero.Name)) || !label.Contains("HP ") || !label.Contains("Attack "))
                        throw new InvalidOperationException("Missing hero details or starting perk");
                    foreach (var mod in mods)
                    {
                        string description = RunSetup.DescribeHero(hero, mod);
                        if (description.Contains("Unavailable for this mutation") == mod.AvailableClasses.Contains(id))
                            throw new InvalidOperationException("Eligibility mismatch for " + mod.Name);
                    }
                    Logger.LogInfo($"Setup check: {id}, starting perk length {perk.Length}");
                    characters++;
                }
                catch (Exception ex) { Logger.LogWarning($"Setup check: {id} {ex}"); }
            }
            Logger.LogInfo($"Setup check complete: {mutations}/{mods.Count} mutations, {characters}/{heroes.Length} heroes");
            try { CheckMenus(); }
            catch (Exception ex) { Logger.LogWarning("Menu check failed: " + ex); }
            StartCoroutine(CheckCards());
        }
    }
}
