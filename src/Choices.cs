using System;
using System.Linq;
using Code.dungeon.ui;
using HarmonyLib;
using UnityEngine;
using static KrumitAccess.Words;

namespace KrumitAccess
{
    public sealed partial class Plugin
    {
        static readonly System.Reflection.MethodInfo takeDraft = AccessTools.Method(typeof(DraftScreen), "TakeSelectedTile");
        static readonly System.Reflection.MethodInfo selectTreasure = AccessTools.Method(typeof(TreasureScene), "SelectTileInSlot");
        static readonly System.Reflection.MethodInfo treasureCount = AccessTools.Method(typeof(TreasureScene), "NumTileSelections");
        static readonly System.Reflection.MethodInfo acceptTreasure = AccessTools.Method(typeof(TreasureScene), "Ok");
        static readonly System.Reflection.MethodInfo selectPerk = AccessTools.Method(typeof(TraitSelectionScreen), "SelectRow");

        ShopBox changingShop;
        TreasureScene closingTreasure;
        bool Busy(StackableUi top) => top is ShopBox shop && changingShop == shop ||
            top is TreasureScene treasure && closingTreasure == treasure;
        static bool Choice(StackableUi t) => t is DraftScreen || t is TreasureScene || t is TraitSelectionScreen;
        static bool Direct(StackableUi t) => ResultPage(t) || Choice(t) || t is BuyItemView || t is ShopBox || t is DeckBox ||
            t is MutationDialog || t is ExplorerDialog || t is ChooseModeDialog || t is SelectHeroScene || t is ConfirmHeroScreen ||
            t is NextDungeonPreview || t is SelectRewardOverviewDialog || t is DungeonCompletionView ||
            t is AreYouSureDialog || t is ReplaceTileScreen || t is SelectItemScreen ||
            t is DailyChallengeDialog || t is RunHistoryScreen || t is Encyclopedia || t is HelpDialog ||
            t is SettingsDialog || t is Credits || t is PerkDetailScreen || t is KrumitsNotes ||
            t is NewPrestigeLevelDialog || t is EnterNameDialog || t is Code.dungeon.ChoosePortraitDialog ||
            t is ImportDataDialog || t is ExportDataDialog || t is WebView;

        // A shop stays on the stack while its inventory is being replaced or
        // a purchase preview is opening. Its old buttons can still be active.
        [HarmonyPostfix, HarmonyPatch(typeof(ShopBox), "Attach")]
        static void Stocking(ShopBox __instance)
        {
            if (!Enabled) return;
            if (instance.changingShop != __instance) instance.Say("Opening shop");
            instance.changingShop = __instance;
        }
        [HarmonyPostfix, HarmonyPatch(typeof(ShopBox), "StartReroll")]
        static void Rerolling(ShopBox __instance)
        {
            if (!Enabled) return;
            instance.changingShop = __instance;
            instance.menu.Reset();
            instance.Say("Rerolling shop");
        }
        [HarmonyPostfix, HarmonyPatch(typeof(ShopBox), "HandleItemClicked")]
        static void OpeningPurchase(ShopBox __instance)
        {
            if (!Enabled) return;
            instance.changingShop = __instance;
            instance.Say("Inspect item");
        }
        [HarmonyPostfix, HarmonyPatch(typeof(BuyItemView), "Show")]
        static void PurchaseReady() { if (Enabled) instance.changingShop = null; }
        [HarmonyPostfix, HarmonyPatch(typeof(ShopBox), "ShowBottomBar")]
        static void ShopReady(ShopBox __instance)
        {
            if (!Enabled) return;
            instance.changingShop = null;
            if (ReferenceEquals(instance.observed, __instance)) instance.ContextChanged(__instance, false);
        }
        [HarmonyPostfix, HarmonyPatch(typeof(BuyItemView), "BuyCurrentItem")]
        static void Bought(BuyableItem ____item)
        {
            if (!Enabled) return;
            try { instance.Say(Join("Bought " + Cards.Name(____item as Tile), CurrentRun.Meta.Gems + " gems left")); }
            catch (Exception ex) { instance.Report(ex); }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(TreasureScene), "StartDismiss")]
        static void Closing(TreasureScene __instance) { if (Enabled) instance.closingTreasure = __instance; }
        [HarmonyPostfix, HarmonyPatch(typeof(TreasureScene), "Show")]
        static void TreasureOpened()
        {
            if (!Enabled) return;
            instance.closingTreasure = null;
            instance.Say("Opening treasure");
        }

        static TraitSelectionRow PerkRow(TraitSelectionScreen traits, int i) =>
            traits.Rows.GetChild(i).GetComponent<TraitSelectionRow>();

        static int ChoiceCount(StackableUi top)
        {
            if (top is DraftScreen draft) return draft.DraftModel.Tiles.Count;
            if (top is TreasureScene treasure)
                return Math.Min(treasure.Contents.Count, (int)treasureCount.Invoke(treasure, null));
            var traits = (TraitSelectionScreen)top;
            int count = Math.Min(traits.Data.Traits.Count, traits.Rows.childCount);
            // Prestige marks the last rows as prohibited.
            while (count > 0 && PerkRow(traits, count-1).TraitSticker.prohibited.gameObject.activeSelf) count--;
            return count;
        }

        static void SelectChoice(StackableUi top, int i)
        {
            if (top is DraftScreen draft) draft.SelectTileInSlot(i);
            else if (top is TreasureScene treasure) selectTreasure.Invoke(treasure, new object[] { i, false });
            else selectPerk.Invoke(top, new object[] { PerkRow((TraitSelectionScreen)top, i) });
        }

        bool PrepareChoice(StackableUi top)
        {
            if (top is DraftScreen) return Selection(top) >= 0 && Field<TileView>(top, "_selectedTile");
            if (top is TreasureScene && !Field<bool>(top, "_isAnimationCompleted")) return false;
            // On desktop the game previews treasure zero without selecting it.
            if (Selection(top) < 0 && ChoiceCount(top) > 0) SelectChoice(top, 0);
            return true;
        }

        string ReadChoice(StackableUi top)
        {
            int i = Selection(top), count = ChoiceCount(top);
            if (count == 0) return "No choices available";
            if (i < 0) return "Opening choices";
            var perk = (top as TraitSelectionScreen)?.Data.Traits.ElementAtOrDefault(i);
            if (i >= count) return "Unavailable";
            return perk == null ? Cards.Describe(FocusCard()) : Join(perk.Name, perk.GetDescription());
        }

        void HandleChoice(StackableUi top, bool confirm)
        {
            if (!PrepareChoice(top)) return;
            if (Press(KeyCode.Backspace) || Up(KeyCode.Escape))
            {
                if (top is TreasureScene || top is TraitSelectionScreen && Field<Delegate>(top, "Finished") != null)
                    top.OnKeyPress(KeyCode.Escape);
                else Say("Choose an option to continue");
                return;
            }
            int count = ChoiceCount(top), i = Selection(top);
            if (count <= 0) { Say("No choices available"); return; }
            // Do not commit a default that has never been announced, or a new
            // mouse selection that arrived in the same frame as the key press.
            bool heard = ChoiceInput.CanConfirm(i, previousSelection, count, announceAt == 0);
            Consume();
            if (!confirm || !heard)
            {
                if (i < 0 || i >= count) SelectChoice(top, 0);
                else if (!confirm) SelectChoice(top, Wrap(i, DX + DY, count));
                previousSelection = Selection(top);
                Say(ReadChoice(top));
                return;
            }
            string name = top is TraitSelectionScreen traits ? traits.Data.Traits[i].Name : Cards.Name(FocusCard());
            if (top is DraftScreen draft) takeDraft.Invoke(draft, null);
            else if (top is TreasureScene treasure) acceptTreasure.Invoke(treasure, null);
            else ((TraitSelectionScreen)top).Continue();
            if (Busy(top) || !ReferenceEquals(Top, top)) Say("Chose " + name, false);
        }
    }
}
