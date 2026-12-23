using System;
using HarmonyLib;
using static KrumitAccess.Words;

namespace KrumitAccess
{
    public sealed partial class Plugin
    {
        Monster forecastEnemy;
        string forecast = "";
        bool forecastChanged;

        void ClearForecast()
        {
            forecastEnemy = null;
            forecast = "";
            forecastChanged = false;
        }

        // Observe the game's own prediction. Read the overlays after it has
        // handled tag-team exceptions and redirected attacks against minions.
        [HarmonyPostfix, HarmonyPatch(typeof(DeathPredictor), nameof(DeathPredictor.SyncBattle))]
        static void PredictionReady(DeathPredictor.Outcome __result)
        {
            if (!Enabled || __result == null || instance.inRound) return;
            try
            {
                var monster = Enemy;
                if (monster == null || monster.CurrentHp <= 0 || Hero == null || Hero.CurrentHp <= 0) return;
                var ally = ActiveHeroManager.Instance.ActiveUnit as Minion;
                var heroView = Hero.View as HeroCardView;
                var allyView = (ally?.View as MinionView)?.MonsterView;
                var enemyView = monster.View;
                string next = ActionFeed.Skulls(
                    heroView && heroView.DeathOverlay && heroView.DeathOverlay.activeSelf,
                    allyView && allyView.DeathOverlay && allyView.DeathOverlay.activeSelf ? Cards.Name(ally) : null,
                    enemyView && enemyView.DeathOverlay && enemyView.DeathOverlay.activeSelf ? Cards.Name(monster) : null);
                if (instance.forecastEnemy == monster && instance.forecast == next) return;
                instance.forecastChanged = next.Length != 0 || instance.forecastEnemy == monster && instance.forecast.Length != 0;
                instance.forecastEnemy = monster;
                instance.forecast = next;
            }
            catch (Exception ex) { instance.Report(ex); }
        }

        string ReadForecast(bool changesOnly = false)
        {
            if (forecastEnemy == null || forecastEnemy != Enemy || inRound || !(Top is BattleScene)) return "";
            bool changed = forecastChanged;
            forecastChanged = false;
            if (changesOnly && !changed) return "";
            return changed && forecast.Length == 0 ? "No fatal blow" : forecast;
        }

        string EnemyDetails() => Join(ReadForecast(), Cards.Describe(Enemy));
    }
}
