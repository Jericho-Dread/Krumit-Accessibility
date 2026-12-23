using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Code.dungeon.ui;
using static KrumitAccess.Words;
using Object = UnityEngine.Object;

namespace KrumitAccess
{
    internal sealed partial class Menus
    {
        sealed class Entry
        {
            public Component Target;
            public string Title;
            public Tile Tile => Target.GetComponentInParent<TileView>()?.Data ??
                Target.GetComponent<BuyItemBehavior>()?.Data as Tile;

            public string Read()
            {
                if (!Target) return "";
                if (Target.GetComponent<HeroCardView>() is HeroCardView card && card.Data is Hero hero)
                    return RunSetup.DescribeHero(hero, (Target as SelectHeroBehavior)?.CustomMods, card);
                if (Target is BuyItemBehavior buy) return Offer(buy.Data);
                if (Title == null && Tile != null) return Cards.Describe(Tile);
                string label = Title ?? TextOf(Target.gameObject);
                if (string.IsNullOrEmpty(label)) label = Label(Target.name);
                if (Target is Slider s) return $"{label}, slider, {Mathf.RoundToInt(100*s.normalizedValue)} percent";
                if (Target is Toggle t) return Join(label, t.isOn ? "Checked" : "Unchecked");
                if (Target is Dropdown d) return Join(label, d.options.ElementAtOrDefault(d.value)?.text, "Left and right to change");
                return Join(label, Target is Selectable sel && !sel.IsInteractable() ? "Unavailable" : "");
            }
        }

        readonly List<Entry> entries = new List<Entry>();
        int index;
        int deckTotal;
        bool rewardMenu;
        StackableUi setup;
        public Tile Card => Current?.Tile;
        public Component FocusedControl => Current?.Target;
        public StackableUi Owner => Current?.Target.GetComponentsInParent<MonoBehaviour>().OfType<StackableUi>().FirstOrDefault();
        Entry Current => entries.Count > index && entries[index].Target ? entries[index] : null;
        public bool HasFocus => Current != null;
        public int Count => entries.Count;
        public void Reset() { index = deckTotal = 0; setup = null; entries.Clear(); }

        public static string Offer(BuyableItem item)
        {
            int cost = item.GetCost();
            string price = cost + " gems";
            return Join(item is Tile card ? Cards.Describe(card, price) : Join(price, item.GetDescription()),
                cost > CurrentRun.Meta.Gems ? "Not enough gems" : "");
        }

        static string TakeLabel(AcquireTileBar bar, int cost = 0) =>
            Join("Take", bar.ProhibitedIcon.activeInHierarchy ? "Unavailable" : "",
                cost > 0 ? "Pay " + cost + " gold" : "",
                bar.AcquireGoldIcon.activeInHierarchy ? Reward(bar.AcquireGoldRewardText.text, "gold") : "",
                bar.AcquireHealthIcon.activeInHierarchy ? Reward(bar.AcquireHealthRewardText.text, "HP") : "");

        static T Bar<T>(StackableUi screen, string field) where T : Component =>
            HarmonyLib.AccessTools.Field(screen.GetType(), field)?.GetValue(screen) as T;

        void ScanShop(ShopBox shop)
        {
            var bar = Bar<CancelRerollDeckBar>(shop, "_bottomBar");
            if (!bar || shop.Items == null || shop.Data == null) return;
            for (int i = 0; i < shop.Items.Count && i < shop.Data.Items.Count; ++i)
            {
                if (shop.Data.Items[i] == null || !shop.Items[i]) continue;
                var buy = shop.Items[i].GetComponent<BuyItemBehavior>();
                if (buy && buy.Bubble && buy.IsClickEnabled && ReferenceEquals(buy.Data, shop.Data.Items[i])) Add(buy);
            }
            Add(bar.deckButton.GetComponent<Button>(), "View deck");
            Add(bar.rerollButton, Join("Reroll for " + ShopUtil.RerollCost + " gems",
                ShopUtil.RerollCost > CurrentRun.Meta.Gems ? "Not enough gems" : ""));
            Add(bar.cancelButton, "Leave shop");
        }

        public static bool Visible(Component c)
        {
            if (!c || !c.gameObject.activeInHierarchy || c is Behaviour b && !b.isActiveAndEnabled) return false;
            var scale = c.transform.lossyScale;
            if (Mathf.Abs(scale.x * scale.y) < 0.00001f) return false;
            foreach (var group in c.GetComponentsInParent<CanvasGroup>())
            {
                if (group.alpha < 0.03f || !group.interactable) return false;
                if (group.ignoreParentGroups) break;
            }
            return true;
        }

        public static string TextOf(GameObject root)
        {
            if (!root) return "";
            return Join(root.GetComponentsInChildren<Text>().Where(Visible).Select(x => x.text)
                .Concat(root.GetComponentsInChildren<TMP_Text>().Where(Visible).Select(x => x.text)).Take(30).ToArray());
        }

        void Add(Component target, string title = null)
        {
            if (Visible(target) && !entries.Any(e => e.Target.gameObject == target.gameObject))
                entries.Add(new Entry { Target = target, Title = title });
        }

        // Several dialogs own a separate bar on the UI-space canvas.
        public static IEnumerable<GameObject> Roots(StackableUi top)
        {
            var root = top?.GetGameObject();
            if (root) yield return root;
            if (top == null) yield break;
            foreach (var f in top.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                if (!typeof(Component).IsAssignableFrom(f.FieldType) ||
                    f.Name.IndexOf("bar", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (f.GetValue(top) is Component bar && bar && bar != root?.transform) yield return bar.gameObject;
            }
        }

        static bool Control(MonoBehaviour c) => c is Selectable || c is IPointerClickHandler &&
            !(c is KeywordLinkBehavior || c is HeartView || c is ShowInfoInBeltBehavior ||
              c is BeltItemTapListener || c is SelectTileOnBoardBehavior || c is ShowMonsterInfoOnTap ||
              c is Defended || c is StandaloneDialog || c is DialogBottomBar || c.GetType().Name == "DebugListener");

        public void Scan(StackableUi top, bool hud = false)
        {
            var old = Current?.Target;
            entries.Clear();
            deckTotal = 0;
            setup = top is MutationDialog || top is ExplorerDialog || top is ConfirmHeroScreen ? top : null;
            rewardMenu = top is SelectRewardOverviewDialog || top is DungeonCompletionView ||
                top is ChooseModeDialog || top is NewPrestigeLevelDialog || top is KrumitsNotes;
            if (top is ResultPanel result)
            {
                if (result.Ready && !result.Closing && result.View && result.View.OkCancelBottomBar)
                {
                    Add(result.View.OkCancelBottomBar.OkButton, "Continue to run summary");
                    var reward = result.View.RewardWidget;
                    if (entries.Count > 0 && reward && reward.RewardObject)
                        Add(reward.GetComponent<ClickMonitorBehavior>(), "Next reward. " + Cards.Name(reward.RewardObject.GetComponent<TileView>()?.Data));
                }
            }
            else if (top is SummaryScreen summary)
            {
                Add(summary.SCORE_LABEL.GetComponent<TextButton>(), "Score calculation");
                Add(summary._BottomBar.CancelButton, summary.OnDismissAction == null ? "Main menu" : "Back");
                if (summary.ShowRetry) Add(summary._BottomBar.OkButton, "Retry");
            }
            else if (top is ShopBox shop) ScanShop(shop);
            else if (top is NextDungeonPreview)
            {
                var upgrade = ViewLocator.Instance.UpgradeBottomBarView;
                if (upgrade)
                {
                    Add(upgrade.ShopButton, "Shop");
                    Add(upgrade.DeckButton, "View deck " + upgrade.DeckSizeText.text);
                    Add(upgrade.GoButton, Join("Continue to next dungeon",
                        upgrade.DeckTooBigExclamation.activeSelf ? "Deck too large" : ""));
                }
            }
            else if (top is DungeonCompletionView victory)
            {
                if (victory.OkCancelBar) Add(victory.OkCancelBar.OkButton, "Continue");
            }
            else if (top is SelectRewardOverviewDialog rewards)
            {
                Add(rewards.selectTreasureWidget.clickMonitor, rewards.selectTreasureWidget.title.text);
                Add(rewards.selectPerkWidget.clickMonitor, rewards.selectPerkWidget.title.text);
                var deckBar = Bar<OkCancelBottomBar>(top, "_okOrDeckBar");
                if (entries.Count > 0 && deckBar) Add(deckBar.CancelButton, "View deck");
            }
            else if (top is DeckBox deck)
            {
                // The deck renders one card per frame. Use its actual size
                // when reading the first card, even during the opening animation.
                deckTotal = deck.Deck.Cards.Count(card => card != null && card.Id != "spacer");
                if (deck.TileViews != null)
                    foreach (var view in deck.TileViews)
                        if (view) Add(view.GetComponent<ShowTileInfoBehavior>());
                var close = Bar<OkCancelBottomBar>(top, "_okCancelBottomBar");
                if (close) Add(close.CancelButton, "Close deck");
            }
            else if (top is SelectItemScreen detail && detail.BottomBar is OkCancelBottomBar actions &&
                actions.OkButton.GetComponent<ShopPriceBehavior>())
            {
                Add(actions.CancelButton, "Keep card");
                Add(actions.OkButton, detail.Data.IsCurse ? "Remove curse for " + ShopUtil.CurseRemovalCost + " gems" :
                    "Remove card and receive " + ShopUtil.BaseGemsFromTrash + " gems");
            }
            else if (top is SelectItemScreen item && item.BottomBar is AcquireTileBar bar)
            {
                int cost = item.Data is BuyableItem buy && !item.Data.HideGoldCost ? buy.GetAdjustedGoldCost() : 0;
                Add(bar.TakeButton, TakeLabel(bar, cost));
                Add(bar.TrashButton, Join("Discard", Reward(bar.TrashGoldRewardText.text, "gold"), Reward(bar.TrashHealthRewardText.text, "HP")));
            }
            else if (top is AreYouSureDialog dialog)
            {
                Add(dialog.BottomBar.OkButton, "Confirm");
                Add(dialog.BottomBar.CancelButton, "Cancel");
            }
            else if (top is ChooseModeDialog modes)
            {
                AddMode(modes.standardModeRoot.GetComponent<ClickMonitorBehavior>(), Join(modes.standardModeText.text, modes.standardModeDescription.text));
                AddMode(modes.customModeRoot.GetComponent<ClickMonitorBehavior>(), Join(modes.customModeText.text, modes.customModeDescription.text));
                AddMode(modes.explorerModeRoot.GetComponent<ClickMonitorBehavior>(), Join(modes.explorerModeText.text, modes.explorerModeDescription.text));
            }
            else if (top is MutationDialog mutations) ScanMutation(mutations, ref old);
            else if (top is ExplorerDialog explorer) ScanExplorer(explorer);
            else if (top is ConfirmHeroScreen confirm) ScanConfirmation(confirm);
            else if (top is SelectHeroScene)
            {
                foreach (var sleeve in ViewLocator.Instance.Krumit.HeroCoatSleeves)
                    if (sleeve) Add(sleeve.GetComponentInChildren<SelectHeroBehavior>());
                // A mutation can replace a hero or prohibit all but one.
                if (!old && entries.Count > 0 && entries[0].Target is SelectHeroBehavior first && first.CustomMods != null)
                    old = entries.FirstOrDefault(e => e.Target.GetComponent<HeroCardView>()?.Data is Hero h &&
                        first.CustomMods.AvailableClasses.Contains(h.HeroClass) && HeroUtil.IsUnlocked(h.HeroClass))?.Target;
            }
            else if (top is ReplaceTileScreen)
            {
                foreach (var tile in CurrentRun.Dungeon.Belt.Tiles)
                    if (tile?.View) Add(tile.View.GetComponent<SelectThisItemToReplaceBehavior>());
            }
            else if (top == null && !hud && Object.FindAnyObjectByType<MainMenuButtons>() is MainMenuButtons main)
            {
                Add(main.StartButton, main.StartText.text);
                Add(main.RunHistoryButton, main.RunHistoryText.text);
                Add(main.DailyChallengeButton, main.DailyChallengeText.text);
                Add(main.EncyclopediaButton, main.EncyclopediaText.text);
                Add(main.achievementButton, "Achievements");
                Add(main.helpButton, "Help");
                Add(main.CreditsButton, main.CreditsText.text);
                Add(main.QuitButton, main.QuitText.text);
            }
            else if (!ScanSecondary(top))
            {
                var roots = Roots(top).Distinct().ToArray();
                IEnumerable<MonoBehaviour> controls = roots.Length == 0
                    ? Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(Control).OrderByDescending(x => x.transform.position.y).ThenBy(x => x.transform.position.x)
                    : roots.SelectMany(x => x.GetComponentsInChildren<MonoBehaviour>()).Where(Control);
                foreach (var c in controls)
                {
                    if (c is Scrollbar || c.GetComponentInParent<ShadeView>() || c.GetComponentInParent<BeltView>()) continue;
                    if (c is ClickMonitorBehavior && c.name.IndexOf("shade", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (hud && c.GetComponentInParent<TileView>()) continue;
                    Add(c, top is SettingsDialog settings ? SettingsLabel(settings, c) : null);
                }
            }
            index = Math.Max(0, entries.FindIndex(x => x.Target == old));
        }

        public string Read(AcquireTileBar withCard = null)
        {
            if (Current == null) return "";
            if (setup != null) return ReadSetup();
            // The full card has already announced its cost. Keep it on the
            // standalone Take action when moving back from Discard.
            string label = withCard && Current.Target == withCard.TakeButton ? TakeLabel(withCard) : Current.Read();
            return Join(label, deckTotal == 0 ? OptionPosition(index, entries.Count, rewardMenu) :
                Current.Target is ShowTileInfoBehavior ? $"Card {index+1} of {deckTotal}" : "");
        }
        public string Move(int dx, int dy)
        {
            if (Current == null) return "No controls available";
            if (setup is ConfirmHeroScreen confirm && dx != 0 && Visible(confirm.AscensionWidget))
            {
                var widget = confirm.AscensionWidget;
                bool changed = Click(dx < 0 ? widget.LeftButton : widget.RightButton);
                return Join(changed ? "" : "Limit reached", RunSetup.Difficulty(confirm));
            }
            if (dx != 0 && Current.Target is Slider s && s.IsInteractable())
                s.normalizedValue = Mathf.Clamp01(s.normalizedValue + dx * 0.05f);
            else if (dx != 0 && Current.Target is Dropdown d && d.IsInteractable() && d.options.Count > 0)
                d.value = Wrap(d.value, dx, d.options.Count);
            else index = Wrap(index, dx + dy, entries.Count);
            ScrollTo(Current.Target);
            return Read();
        }

        internal static void ScrollTo(Component target)
        {
            var scroll = target.GetComponentInParent<ScrollRect>();
            if (scroll && scroll.content && scroll.vertical)
            {
                var viewport = scroll.viewport ? scroll.viewport : (RectTransform)scroll.transform;
                float range = scroll.content.rect.height - viewport.rect.height;
                if (range > 0)
                {
                    float y = viewport.InverseTransformPoint(target.transform.position).y;
                    scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + (y - viewport.rect.center.y) / range);
                }
            }
        }

        public static bool Click(Component c)
        {
            if (!Visible(c) || c is Selectable s && !s.IsInteractable()) return false;
            if (c is Button button) button.onClick.Invoke();
            else if (c is TMP_InputField tmp) { tmp.Select(); tmp.ActivateInputField(); }
            else if (c is InputField input) { input.Select(); input.ActivateInputField(); }
            else if (c is Toggle toggle) toggle.isOn = !toggle.isOn;
            else if (c is IPointerClickHandler click)
                click.OnPointerClick(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, pointerPress = c.gameObject });
            else return false;
            return true;
        }

        public string Activate(StackableUi top = null)
        {
            var entry = Current;
            if (entry == null) return "No control in focus";
            if (entry.Target is Slider || entry.Target is Dropdown) return "Adjust with left and right";
            if (entry.Target is TMP_InputField || entry.Target is InputField)
                return Click(entry.Target) ? "Editing. Enter to finish" : "Unavailable";
            if (top is ChooseModeDialog && entry.Target is ClickMonitorBehavior mode && mode.isActiveAndEnabled)
            {
                mode.OnPointerClick(new PointerEventData(EventSystem.current) { pointerPress = mode.gameObject });
                return "";
            }
            if (setup is MutationDialog dialog && entry.Target is MutationRow)
            {
                var before = RunSetup.Choice(dialog);
                if (!Click(entry.Target)) return "Unavailable";
                var after = RunSetup.Choice(dialog);
                return SetupText.Changed(after.Name, before.Name, ReferenceEquals(before, after), RunSetup.Boss(dialog, after));
            }
            if (!Click(entry.Target)) return "Unavailable";
            if (top is Encyclopedia book && entry.Target is Button && entry.Target != book.okCancelBottomBar.CancelButton)
            {
                Scan(book);
                return Join(BookPage(book), Read());
            }
            if (top is SettingsDialog settings && IsTab(settings, entry.Target))
            {
                Scan(settings);
                return SettingsPage(settings);
            }
            if (top is Code.dungeon.ChoosePortraitDialog portrait && entry.Target != Bar<OkCancelBottomBar>(portrait, "_okCancelBottomBar")?.CancelButton)
                return PortraitInfo(portrait);
            if (setup is MutationDialog mutations && entry.Target is HeroIcon icon &&
                HeroUtil.IsUnlocked(icon.Hero) && RunSetup.Choice(mutations).AvailableClasses.Contains(icon.Hero))
                return RunSetup.Preview(mutations, icon);
            return entry.Target is Toggle ? Read() : "";
        }
    }
}
