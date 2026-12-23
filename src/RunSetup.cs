using System;
using System.Linq;
using Code.dungeon.ui;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using static KrumitAccess.Words;

namespace KrumitAccess
{
    internal static class RunSetup
    {
        // The row only renders the title. The description panel belongs to the
        // selected mutation, so reading it while browsing would read the wrong one.
        static readonly System.Reflection.FieldInfo challenge = AccessTools.Field(typeof(MutationRow), "_challenge");
        static readonly System.Reflection.FieldInfo selected = AccessTools.Field(typeof(MutationDialog), "_selectedMod");
        static readonly System.Reflection.FieldInfo preview = AccessTools.Field(typeof(MutationDialog), "_heroClass");
        static readonly System.Reflection.FieldInfo iconHero = AccessTools.Field(typeof(HeroIcon), "_hero");
        static readonly System.Reflection.FieldInfo chosen = AccessTools.Field(typeof(ConfirmHeroScreen), "_currentHero");

        public static DailyChallenge Choice(MutationDialog dialog) => (DailyChallenge)selected.GetValue(dialog);
        public static DailyChallenge Option(MutationRow row) => (DailyChallenge)challenge.GetValue(row);

        internal static string HeroName(HeroClass id)
        {
            switch (id)
            {
                case HeroClass.warrior: return StringResource.Heroes.BRUNO;
                case HeroClass.rogue: return StringResource.Heroes.MISCHIEF;
                case HeroClass.mage: return StringResource.Heroes.GREYBEARD;
                case HeroClass.necromancer: return StringResource.Heroes.MULDORF;
                case HeroClass.priest: return StringResource.Heroes.ROSE;
                case HeroClass.hunter: return StringResource.Heroes.VARFA;
                case HeroClass.electromancer: return StringResource.Monsters.ITCHITAH;
                default: return Label(id.ToString());
            }
        }

        public static string Boss(MutationDialog dialog, DailyChallenge mod) =>
            SetupText.BossOption(mod.SupportsBossMode, mod.UseBossMode, dialog.isBossMode.isOn);

        static string Restriction(DailyChallenge mod)
        {
            var classes = mod.AvailableClasses;
            if (classes.Length == 1) return HeroName(classes[0]) + " only";
            if (HeroFactory.AllHeroes.All(id => classes.Contains(id))) return "";
            return "Eligible heroes. " + string.Join(", ", classes.Select(HeroName));
        }

        public static string Describe(MutationDialog dialog, DailyChallenge mod) =>
            DescribeOption(mod, ReferenceEquals(mod, Choice(dialog)), dialog.isBossMode.isOn);

        internal static string DescribeOption(DailyChallenge mod, bool active, bool bossChecked) =>
            SetupText.Mutation(mod.Name, active, mod.Description, Restriction(mod), active || !mod.SupportsBossMode ?
                SetupText.BossOption(mod.SupportsBossMode, mod.UseBossMode, bossChecked) : "");

        public static string Summary(MutationDialog dialog)
        {
            var mod = Choice(dialog);
            return Join(Describe(dialog, mod), "Choose one mutation. Continue to hero selection");
        }

        public static string Summary(ExplorerDialog explorer)
        {
            var enabled = explorer.labels.Where((_, i) => explorer.toggles[i].isOn).Select(label => label.text).ToArray();
            return MenuText.Explorer(enabled);
        }

        public static string ActiveRules(DailyChallenge mod) => mod == null ? "No active mutation" :
            Join(mod.Name, mod.Description, Restriction(mod), mod.UseBossMode ? "Boss dungeons only" : "",
                mod.SecondClass.HasValue ? "Second hero. " + HeroName(mod.SecondClass.Value) : "");

        public static Hero Focused(StackableUi screen, Component control)
        {
            if (screen is ConfirmHeroScreen confirm) return (Hero)chosen.GetValue(confirm);
            if (screen is SelectHeroScene && control) return control.GetComponent<HeroCardView>()?.Data as Hero;
            if (screen is MutationDialog && control is HeroIcon icon) return (Hero)iconHero.GetValue(icon);
            return null;
        }

        public static string DescribeHero(Hero hero, DailyChallenge mod, HeroCardView card = null,
            bool confirming = false, System.Collections.Generic.ICollection<HeroClass> owned = null)
        {
            if (hero == null) return "Hero unavailable";
            var id = hero.HeroClass;
            bool allowed = mod == null || mod.AvailableClasses.Contains(id);
            bool unlocked = HeroUtil.IsUnlocked(id);
            // Hunter is unlocked for progress purposes even without the DLC.
            // Use the game's roster, not the timing of the purchase banner.
            bool dlc = id == HeroClass.hunter && !(owned ?? HeroFactory.OwnedHeroes).Contains(id);
            string access = confirming ? "" : SetupText.Access(allowed, unlocked,
                unlocked ? "" : HeroName(HeroUtil.HeroThatUnlocksHero(id)), dlc, dlc && card ? card.dlcPrice?.text : "");
            string level = !unlocked || dlc || !HeroFactory.AllHeroes.Contains(id) ? "" :
                "Level " + (HeroUtil.GetLevelForHero(id) + 1);
            return SetupText.HeroDetails(hero.Name, id == HeroClass.hunter ? "Ranger" : Label(id.ToString()), access, level,
                Cards.Health(hero), hero.Attack.Current, Cards.Perks(hero));
        }

        public static string Preview(MutationDialog dialog, HeroIcon icon) =>
            Join("Hero preview", DescribeHero((Hero)iconHero.GetValue(icon), Choice(dialog)),
                (HeroClass)preview.GetValue(dialog) == icon.Hero ? "Preview selected" : "");

        public static string Difficulty(ConfirmHeroScreen screen)
        {
            var widget = screen.AscensionWidget;
            return widget && widget.gameObject.activeInHierarchy ?
                Join(widget.NewGameTitle.text, widget.NewGameDescription.text, "Left or right changes difficulty") : "";
        }

        public static string Confirmation(ConfirmHeroScreen screen) =>
            Join(DescribeHero(Focused(screen, null), screen.CustomMods, confirming: true),
                screen.CustomMods?.Name, screen.CustomMods?.UseBossMode == true ? "Boss dungeons only" : "",
                Difficulty(screen), "Space to start", Reward(screen) == null ? "" : "Down for next reward");

        public static Tile Reward(ConfirmHeroScreen screen)
        {
            var widget = screen.RewardWidget;
            return widget && widget.gameObject.activeInHierarchy && widget.RewardObject ?
                widget.RewardObject.GetComponent<TileView>()?.Data : null;
        }
    }

    internal sealed partial class Menus
    {
        void AddContinue(StackableUi screen, string title)
        {
            var bar = Bar<OkCancelBottomBar>(screen, "_okCancelBottomBar");
            if (!bar) return;
            Add(bar.OkButton, title);
            Add(bar.CancelButton, "Back");
        }

        void ScanMutation(MutationDialog dialog, ref Component old)
        {
            var selected = RunSetup.Choice(dialog);
            foreach (var row in dialog.modListRoot.GetComponentsInChildren<MutationRow>())
            {
                Add(row);
                if (!old && ReferenceEquals(RunSetup.Option(row), selected)) old = row;
            }
            if (selected.SupportsBossMode) Add(dialog.isBossMode, "Boss dungeons only");
            foreach (var icon in dialog.heroIcons)
                if (icon && icon.isClickable) Add(icon);
            AddContinue(dialog, Join("Continue to hero selection", selected.Name, RunSetup.Boss(dialog, selected)));
        }

        void ScanExplorer(ExplorerDialog dialog)
        {
            for (int i = 0; i < dialog.toggles.Length; ++i)
                Add(dialog.toggles[i], dialog.labels[i].text);
            AddContinue(dialog, Join("Continue to hero selection", RunSetup.Summary(dialog)));
        }

        void ScanConfirmation(ConfirmHeroScreen screen)
        {
            if (!screen.BottomBar || !Visible(screen.BottomBar.OkButton)) return;
            Add(screen.BottomBar.OkButton, "Start run");
            if (RunSetup.Reward(screen) != null)
                Add(screen.RewardWidget.GetComponent<ClickMonitorBehavior>(), "Next reward");
            Add(screen.BottomBar.CancelButton, "Back to hero selection");
        }

        string ReadSetup()
        {
            if (setup is MutationDialog dialog)
            {
                if (Current.Target is MutationRow row) return RunSetup.Describe(dialog, RunSetup.Option(row));
                if (Current.Target is HeroIcon icon) return RunSetup.Preview(dialog, icon);
            }
            if (setup is ConfirmHeroScreen confirm)
            {
                if (Current.Target is ClickMonitorBehavior) return Join("Next reward",
                    Cards.Describe(RunSetup.Reward(confirm)), "Space for details");
                if (Current.Target == confirm.BottomBar.OkButton) return RunSetup.Confirmation(confirm);
            }
            if (Current.Target is Toggle toggle) return SetupText.Switch(Current.Title, toggle.isOn);
            return Current.Read();
        }
    }
}
