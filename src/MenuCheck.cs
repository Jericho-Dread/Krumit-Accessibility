using System;
using Code.dungeon.ui;
using UnityEngine;
using UnityEngine.UI;
using static KrumitAccess.Words;

namespace KrumitAccess
{
    public sealed partial class Plugin
    {
        // Opt-in only. Never call Show, submit a score, or change a saved preference.
        static T Prefab<T>(BaseAssetLoader loader, string key) where T : Component
        {
            var source = loader.Bundle.LoadAsset<GameObject>(key);
            if (!source || !source.GetComponent<T>()) throw new InvalidOperationException("Missing menu " + key);
            return source.GetComponent<T>();
        }

        void CheckMenus()
        {
            var pre = Assets.PreDungeonAssetsLoader;
            var core = Assets.CoreUiAssets;
            var root = new GameObject("Menu check");
            try
            {
                void Require(bool pass, string label)
                {
                    if (!pass) throw new InvalidOperationException(label);
                }
                T Copy<T>(string key) where T : Component
                {
                    var copy = Instantiate(Prefab<T>(pre, key), root.transform, false);
                    copy.transform.localScale = Vector3.one;
                    copy.gameObject.SetActive(true);
                    return copy;
                }
                var d = Copy<DailyChallengeDialog>(Assets.PreDungeonAssets.DailyChallengeDialog);
                var date = DateTime.UtcNow;
                HarmonyLib.AccessTools.Field(typeof(DailyChallengeDialog), "_currentDate").SetValue(d, date);
                d.CurrentDate.text = date.ToString("MMMM dd");
                var challenge = DailyChallengeUtil.GetChallengeForSeed(DailyChallengeUtil.TodaysSeed);
                d.Title.text = challenge.Name;
                d.Modifiers.text = challenge.Description;
                d.TimeRemaining.gameObject.SetActive(true);
                d.Message.gameObject.SetActive(true);
                d.Message.text = "Loading scores";
                d.Scores = new GameObject("Sample scores").transform;
                d.Scores.SetParent(root.transform);
                var info = DailyDetails(d);
                Require(info.Contains(Clean(challenge.Description)) && info.Contains("Loading scores") &&
                    info.Contains("Down for Start") && !info.Contains("Hero unavailable"), "Daily rules");
                d.TimeRemaining.gameObject.SetActive(false);
                d.Message.text = "Offline";
                Require(DailyDetails(d).Contains("Offline") && !DailyDetails(d).Contains("Down for Start"), "Past daily");
                d.Message.gameObject.SetActive(false);
                var score = Copy<DailyScoreRow>(Assets.PreDungeonAssets.DailyScoreRow);
                score.transform.SetParent(d.Scores);
                score.Name.text = "Sample";
                score.Name.color = Color.yellow;
                score.Score.text = "500";
                score.Rank.text = "3";
                score.Duration.text = "12 minutes";
                dailyFocus = 1;
                Require(DailyRead(d).Contains("Your score. Rank 3. Sample. Score 500. Duration 12 minutes"), "Daily row");
                Logger.LogInfo("Menu check: Daily Challenge, rules, leaderboard, offline and past dates passed");

                var explorer = Copy<ExplorerDialog>(Assets.PreDungeonAssets.ExplorerDialog);
                var local = new Menus();
                local.Scan(null, main: mainMenu);
                Require(local.FocusedControl == mainMenu.StartButton &&
                    local.Read() == Clean(mainMenu.StartText.text), "Main menu first option");
                local.Scan(null);
                Require(local.Count == 0 && local.Read().Length == 0, "No controls during transitions");
                Logger.LogInfo("Menu check: main menu start or resume and silent transition passed");
                Require(explorer.toggles.Length == 8 && explorer.labels.Length == 8, "Explorer option count");
                for (int i = 0; i < 8; i++)
                {
                    explorer.labels[i].text = "Option " + i;
                    var toggle = explorer.toggles[i];
                    toggle.onValueChanged = new Toggle.ToggleEvent();
                    toggle.isOn = false;
                }
                local.Scan(explorer);
                Require(local.Count == 8, "Explorer controls " + local.Count);
                for (int i = 0; i < 8; i++)
                {
                    Require(local.Read() == "Option " + i + ". Off", "Explorer label " + i);
                    Require(local.Activate(explorer) == "Option " + i + ". On", "Explorer toggle " + i);
                    local.Move(0, 1);
                }
                Require(RunSetup.Summary(explorer).StartsWith("8 on"), "Explorer selection");
                Logger.LogInfo("Menu check: Explorer 8/8 independent switches, states and summary passed");

                var modes = Copy<ChooseModeDialog>(Assets.PreDungeonAssets.ChooseModeDialog);
                foreach (var card in new[] { modes.standardModeRoot, modes.customModeRoot, modes.explorerModeRoot })
                {
                    card.localScale = Vector3.zero;
                    card.GetComponent<ClickMonitorBehavior>().OnClickAction = () => { };
                }
                local.Scan(modes);
                Require(local.Count == 3, "Game mode cards");
                var help = Prefab<HelpDialog>(pre, Assets.PreDungeonAssets.HelpDialog);
                Require(help.gettingStartedLink && help.wikiLink && help.patchNotesButton && help.roadmapButton, "Help links");
                var book = Prefab<Encyclopedia>(pre, Assets.PreDungeonAssets.Encyclopedia);
                Require(book.tileGrid && book.monsterTab && book.itemTab && book.specialTilesTab && book.abilityTab &&
                    book.nextButton && book.previousButton, "Encyclopedia controls");
                Require(Prefab<RunHistoryScreen>(pre, Assets.PreDungeonAssets.RunHistoryScreen).Content &&
                    Prefab<RunDetailRow>(pre, Assets.PreDungeonAssets.RunDetailRow).Duration, "Run records");
                var settings = Prefab<SettingsDialog>(core, Assets.CoreUiAssetsLoader.SETTINGS_DIALOG);
                Require(settings.AudioTab && settings.MiscTab && settings.VideoTab && settings.AudioSlider &&
                    settings.ResolutionDropdown && settings.LanguageDropdown, "Settings controls");
                Require(Prefab<ImportDataDialog>(pre, Assets.PreDungeonAssets.ImportDataDialog).codeInput &&
                    Prefab<ExportDataDialog>(pre, Assets.PreDungeonAssets.ExportDataDialog).code &&
                    Prefab<EnterNameDialog>(core, Assets.CoreUiAssetsLoader.EnterNameDialog).nameInput &&
                    Prefab<Code.dungeon.ChoosePortraitDialog>(core, Assets.CoreUiAssetsLoader.ChoosePotraitDialog).codeInput, "Profile controls");
                Logger.LogInfo("Menu check complete: modes, Help, Encyclopedia, history, Settings and profile controls passed");
            }
            finally
            {
                dailyFocus = 0;
                root.SetActive(false);
                Destroy(root);
            }
        }
    }
}
