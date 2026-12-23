using Code.dungeon;
using Code.dungeon.ui;
using UnityEngine;
using UnityEngine.UI;
using static KrumitAccess.Words;

namespace KrumitAccess
{
    internal sealed partial class Menus
    {
        // Mode cards already have click handlers while their scales animate from zero.
        void AddMode(ClickMonitorBehavior control, string label)
        {
            if (control && control.isActiveAndEnabled && control.OnClickAction != null)
                entries.Add(new Entry { Target = control, Title = label });
        }

        void CloseButton(OkCancelBottomBar bar, string label = "Back")
        {
            if (bar) Add(bar.CancelButton, label);
        }

        internal static string BookPage(Encyclopedia book)
        {
            object page = HarmonyLib.AccessTools.Field(typeof(Encyclopedia), "_page")?.GetValue(book);
            return Join(book.title.text, book.subtitle.text, page is int n ? "Page " + (n + 1) : "",
                book.tileGrid.GetComponentInChildren<ShowTileInfoBehavior>() ? "" : "No discovered cards on this page");
        }

        internal static string PortraitInfo(ChoosePortraitDialog p) => p.codeSection.activeInHierarchy ?
            Join(p.codeDescription.text, Visible(p.invalidCodeError) ? p.invalidCodeError.text : "") :
            Join(p.streamerName.text, p.lockIcon.activeSelf ? "Locked" : "Selected", p.streamerDescription.text);

        bool ScanSecondary(StackableUi top)
        {
            if (top is Encyclopedia book)
            {
                if (!book.okCancelBottomBar) return true;
                Add(book.monsterTab, "Enemies tab");
                Add(book.itemTab, "Items tab");
                Add(book.abilityTab, "Abilities tab");
                Add(book.specialTilesTab, "Special tiles tab");
                // Only discovered tiles have the game's information handler.
                foreach (var tile in book.tileGrid.GetComponentsInChildren<ShowTileInfoBehavior>()) Add(tile);
                Add(book.previousButton, "Previous page");
                Add(book.nextButton, "Next page");
                CloseButton(book.okCancelBottomBar);
            }
            else if (top is RunHistoryScreen h)
            {
                foreach (var row in h.Content.GetComponentsInChildren<RunDetailRow>())
                    if (row.Data != null) Add(row, Join(RunSetup.HeroName(row.Data.HeroClass), row.VictoryText.text,
                        "Score " + row.Score.text, "Duration " + row.Duration.text, row.Difficulty.text, row.Date.text));
                CloseButton(h.CancelBar);
            }
            else if (top is HelpDialog help)
            {
                Add(help.gettingStartedLink, Join(help.gettingStartedHeader.text, help.gettingStartedText.text, "Open guide"));
                Add(help.wikiLink, Join(help.wikiHeader.text, help.wikiText.text, "Open wiki"));
                Add(help.patchNotesButton, "Patch notes link");
                Add(help.roadmapButton, "Roadmap link");
                Add(help.redditButton, "Reddit link");
                Add(help.discordButton, "Discord link");
                Add(help.emailButton, "Email support");
                Add(help.qqButton, "QQ link");
                Add(help.twitterButton, "Twitter link");
                CloseButton(Bar<OkCancelBottomBar>(help, "_bottomBar"));
            }
            else if (top is ChoosePortraitDialog p)
            {
                Add(p.addCodeButton, "Add portrait code");
                Add(p.defaultPortraitRoot.GetComponentInChildren<Button>(), "Select default portrait");
                foreach (var icon in p.scrollContentRoot.GetComponentsInChildren<StreamerPortraitButton>())
                    Add(icon.Button, Join(icon.Streamer.Name, icon.lockIcon.activeSelf ? "Locked" : "Select portrait"));
                Add(p.linkOutButton, "External link " + p.linkOutText.text);
                Add(p.codeInput, "Portrait code, edit");
                AddContinue(p, "Submit portrait code");
            }
            else if (top is EnterNameDialog name)
            {
                Add(name.nameInput, "Player name, edit. Enter to save");
                var bar = Bar<OkCancelBottomBar>(name, "_okCancelBar");
                if (bar) Add(bar.OkButton, "Save name");
                CloseButton(bar);
            }
            else if (top is ImportDataDialog import)
            {
                Add(import.codeInput, "Transfer code, edit");
                AddContinue(import, "Import data and replace current save");
            }
            else if (top is ExportDataDialog || top is PerkDetailScreen)
                CloseButton(Bar<OkCancelBottomBar>(top, "_okCancelBottomBar"));
            else if (top is Credits credits) CloseButton(credits.Bar);
            else if (top is WebView web) CloseButton(web.BottomBar);
            else if (top is NewPrestigeLevelDialog unlock) CloseButton(unlock.BottomBar, "Continue");
            else if (top is KrumitsNotes notes && notes.OkBar is OkCancelBottomBar actions && !actions.OkButton.gameObject.activeSelf)
                CloseButton(actions);
            else return false;
            return true;
        }

        internal static string SettingsPage(SettingsDialog s) =>
            Join(s.sTitle.text, Visible(s.InfoDescription) ? s.InfoDescription.text : "");

        static bool IsTab(SettingsDialog s, Component c) => c == s.InfoTab || c == s.AudioTab ||
            c == s.VideoTab || c == s.ControlsTab || c == s.MiscTab;

        static string SettingsLabel(SettingsDialog s, Component c)
        {
            if (c == s.InfoTab) return "Information tab";
            if (c == s.AudioTab) return "Audio tab";
            if (c == s.VideoTab) return "Video tab";
            if (c == s.ControlsTab) return "Controls tab";
            if (c == s.MiscTab) return "Other settings tab";
            if (c == s.AudioSlider) return s.sAudio.text;
            if (c == s.MusicSlider) return s.sMusic.text;
            if (c == s.VoiceSlider) return s.Voice.text;
            if (c == s.chattyKrumitToggle) return Join(s.chattyKrumitLabel.text, s.chattyKrumitDescription.text);
            if (c == s.fastAnimationsToggle) return s.fasterAnimationsLabel.text;
            if (c == s.RunInBackgroundToggle) return s.RunInBackgroundText.text;
            if (c == s.isAutosaveEnabledToggle) return s.isAutosaveEnabledText.text;
            if (c == s.tutorialCompleteToggle) return s.tutorialCompleteText.text;
            if (c == s.syncWithCloudToggle) return s.syncWithCloudText.text;
            if (c == s.LanguageDropdown) return "Language";
            if (c == s.ResolutionDropdown) return "Resolution";
            if (c == s.ConfirmLanguageButton) return "Apply language";
            if (c == s.ConfirmResolutionButton) return "Apply resolution";
            if (c == s.SelectPortraitButton) return "Choose portrait";
            if (c == s.QuitButton) return s.sQuitText.text;
            if (s.OkCancelBottomBar && c == s.OkCancelBottomBar.CancelButton) return "Back";
            return null;
        }
    }
}
