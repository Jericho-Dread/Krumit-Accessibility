using System;
using Code.dungeon.ui;
using HarmonyLib;
using UnityEngine;
using static KrumitAccess.Words;

namespace KrumitAccess
{
    public sealed partial class Plugin
    {
        NavigableMap travel;
        string destination, mapDescription;
        bool mapReady, victorySpoken;
        MainMenuButtons mainMenu;
        bool MainOpen => mainMenu && mainMenu.isActiveAndEnabled;

        // The home screen is not on the modal stack. Its buttons are reused,
        // and stay active for most of a second after dismissal starts.
        [HarmonyPostfix, HarmonyPatch(typeof(MainMenuButtons), nameof(MainMenuButtons.DoIntroAnimation))]
        static void HomeOpened(MainMenuButtons __instance)
        {
            if (Enabled) instance.mainMenu = __instance;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(MainMenuButtons), nameof(MainMenuButtons.DoOutroAnimation))]
        static void HomeClosed(MainMenuButtons __instance)
        {
            if (Enabled && instance.mainMenu == __instance) instance.mainMenu = null;
        }

        // The path starts at home, so its goal index is one ahead of the
        // dungeon index. Use the same destination as VisitMapNodeView.Sync.
        [HarmonyPostfix, HarmonyPatch(typeof(NavigableMap), "Show")]
        static void MapOpened(NavigableMap __instance)
        {
            if (!Enabled) return;
            try
            {
                instance.travel = __instance;
                instance.mapReady = false;
                instance.mapDescription = "";
                instance.destination = CurrentRun.Meta?.CurrentDungeon?.Name;
                instance.Say(instance.TravelText());
            }
            catch (Exception ex) { instance.Report(ex); }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(VisitMapNodeView), "Sync")]
        static void Arrived(VisitMapNodeView __instance)
        {
            if (!Enabled) return;
            try
            {
                instance.destination = CurrentRun.Meta?.CurrentDungeon?.Name;
                instance.mapDescription = __instance.LocationDescription.text;
                instance.Say(Join("Arrived at " + instance.destination, instance.mapDescription));
            }
            catch (Exception ex) { instance.Report(ex); }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(NavigableMap), "Dismiss")]
        static void MapClosed(NavigableMap __instance)
        {
            if (Enabled && instance.travel == __instance) instance.travel = null;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(ShowNextMapDestinationTask), "Play")]
        static void OtherJourney()
        {
            if (!Enabled) return;
            try { instance.Say(Join("World map", CurrentRun.Meta?.CurrentDungeon?.Name)); }
            catch (Exception ex) { instance.Report(ex); }
        }

        string TravelText() => Join("World map", destination, mapDescription,
            mapReady ? "Space to enter" : string.IsNullOrEmpty(mapDescription) ? "Space to skip travel" : "");

        void TrackMap()
        {
            announceAt = 0;
            if (!mapReady && travel.OnContinueAction != null)
            {
                mapReady = true;
                Say("Space to enter " + destination, false);
            }
        }

        string ScreenName(StackableUi screen, bool board)
        {
            if (board) return "Dungeon board";
            if (screen == null) return travel ? "World map" : MainOpen ? "Main menu" : "";
            if (screen is BattleScene) return "Battle";
            if (screen is ChooseModeDialog) return "Choose a game mode";
            if (screen is MutationDialog) return Join("Mutation mode", SetupText.MutationHelp);
            if (screen is ExplorerDialog) return Join("Explorer mode", SetupText.ExplorerHelp);
            if (screen is SelectHeroScene) return Join("Choose a hero", (menu.FocusedControl as SelectHeroBehavior)?.CustomMods?.Name);
            if (screen is ConfirmHeroScreen) return "Confirm hero";
            if (screen is TraitSelectionScreen) return "Choose a perk";
            if (screen is TreasureScene) return "Choose treasure";
            if (screen is DraftScreen) return "Choose a card";
            if (screen is DungeonCompletionView) return "Dungeon complete";
            if (screen is SelectRewardOverviewDialog) return "Dungeon rewards";
            if (screen is NextDungeonPreview) return "Next dungeon";
            if (screen is ShopBox) return "Shop";
            if (screen is BuyItemView) return "Purchase";
            if (screen is DeckBox) return "Deck";
            if (screen is SelectItemScreen item) return item.BottomBar is AcquireTileBar ? "Take or discard" : "Card details";
            if (screen is SummaryScreen) return "Run summary";
            if (screen is ResultPanel) return "Run results";
            var name = Label(screen.GetType().Name);
            foreach (string suffix in new[] { " Scene", " Screen", " View", " Dialog" })
                if (name.EndsWith(suffix, StringComparison.Ordinal)) return name.Substring(0, name.Length - suffix.Length);
            return name == "Scene" ? "" : name;
        }
    }
}
