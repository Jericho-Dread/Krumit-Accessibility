using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Code.dungeon;
using Code.dungeon.ui;
using static KrumitAccess.Words;

namespace KrumitAccess
{
    public sealed partial class Plugin
    {
        readonly Menus menu = new Menus();
        StackableUi observed;
        DungeonState dungeon;
        int cell, previousHp, previousGold;
        bool hud, onBoard;
        Tile lastSlot, hover;
        float announceAt, retryAt;
        int previousSelection = -1;
        bool onMain;
        readonly ArrivalSpeech arrivals = new ArrivalSpeech();

        static DungeonState Run => CurrentRun.Dungeon;
        static Hero Hero => Run?.Hero ?? CurrentRun.Meta?.Hero;
        Hero ReadingHero => RunSetup.Focused(Top, menu.FocusedControl) ?? Hero;
        void ReadRules()
        {
            if (Top is MutationDialog || Top is ExplorerDialog) { ReadScreen(); return; }
            var mod = Top is ConfirmHeroScreen confirm ? confirm.CustomMods :
                Top is SelectHeroScene ? (menu.FocusedControl as SelectHeroBehavior)?.CustomMods : CurrentRun.Meta?.CustomModifiers;
            Say(RunSetup.ActiveRules(mod));
        }
        static Monster Enemy => Run?.Battle?.Monster;
        static Belt Belt => BeltManager.Instance.CurrentBelt ?? Run?.Belt;
        static bool BoardOpen
        {
            get
            {
                if (Top != null || instance.travel || instance.MainOpen) return false;
                var run = Run;
                if (run?.Board?.Tiles?.Count != 9 || !ViewLocator.Instance || !ViewLocator.Instance.BoardView ||
                    !ViewLocator.Instance.BoardView.gameObject.activeInHierarchy) return false;
                if (run.CurrentTutorial != null) return true;
                if (!run.AreInitialTasksCompleted) return false;
                // A live monster on the board rules out normal dungeon completion.
                // Avoid allocating the game's full deck and task lists each frame.
                if (CurrentRun.Meta?.CustomModifiers?.IsDungeonFinishedOverrideFunction == null)
                    foreach (var card in run.Board.Tiles)
                        if (card is Monster m && m.Hp != null && m.CurrentHp > 0) return true;
                return !DungeonUtil.IsCurrentDungeonCompleted();
            }
        }
        static T Field<T>(object o, string name) => (T)AccessTools.Field(o.GetType(), name).GetValue(o);
        Tile Cell => Run?.Board?.Tiles?.ElementAtOrDefault(cell);
        static bool NativeConfirm(StackableUi t) => t is BossIntroScene || t is Tutorials.Tutorial;

        static Button Accept(Tile t)
        {
            if (t?.View == null) return null;
            // Confirmation controls are created on activation. A battle target uses
            // its own RequiresConfirmation instance that is not in EffectsReadOnly.
            foreach (var effect in t.EffectsReadOnly)
            {
                object confirm = effect;
                if (effect is TargetedEffect) confirm = AccessTools.Field(typeof(TargetedEffect), "_inBattleConfirmation")?.GetValue(effect);
                if (!(confirm is Code.dungeon.effects.ConfirmationButtonCommon)) continue;
                var root = AccessTools.Field(confirm.GetType(), "_confirmButton")?.GetValue(confirm) as GameObject;
                if (root && root.activeInHierarchy && root.transform.IsChildOf(t.View.transform))
                    return root.GetComponentInChildren<Button>();
            }
            return null;
        }

        string Gold() => Join(Run == null ? "" : Run.Gold + " gold", CurrentRun.Meta == null ? "" : CurrentRun.Meta.Gems + " gems",
            Run == null && CurrentRun.Meta == null ? "No active run" : "");
        string Progress() => Run == null ? "" : Join(Run.DungeonDeck.TotalCount + " cards remaining",
            Run.Board?.AllMonsters.Count + " enemies on board", CurrentRun.Meta?.DungeonsCompleted + " dungeons completed");
        void ReadStatus()
        {
            var preview = RunSetup.Focused(Top, menu.FocusedControl);
            if (preview != null) { Say(Join(Cards.Stats(preview), Cards.Perks(preview))); return; }
            if (Top is MutationDialog || Top is ExplorerDialog) { ReadScreen(); return; }
            var companion = Run?.Belt?.Tiles.OfType<Code.dungeon.effects.Companion>().FirstOrDefault();
            Say(Join(Cards.Stats(Hero), Gold(), Progress(), companion == null ? "" : Cards.Describe(companion)));
        }
        void ReadInventory()
        {
            if (Belt == null || Run == null) { Say("No inventory"); return; }
            string inventory = Join(Enumerable.Range(0, Belt.Tiles.Length).Select(i => Cards.Slot(Belt, i, false)).ToArray());
            Say(Belt.View is PetBeltView pet ? Join(Cards.Name(pet.Companion), "Companion inventory", inventory) : inventory);
        }
        void ReadEnemy()
        {
            var preview = Top as NextDungeonPreview ?? (Top as Code.dungeon.ui.SelectRewardOverviewDialog)?.nextDungeonPreview;
            if (!preview)
            {
                if (Enemy != null) Say(EnemyDetails());
                else if (FocusCard() is Monster monster) Say(Cards.Describe(monster));
                else Say("No enemy selected");
                return;
            }
            var enemies = preview.Grid.GetComponentsInChildren<MonsterView>()
                .Select(view => Join(Cards.Name(view.Data), view.GetComponentInChildren<Code.dungeon.ui.MonsterQuantityOverlay>()?.value.text));
            Say(Join(CurrentRun.Meta.CurrentDungeon.Name, Join(enemies.ToArray())));
        }
        void Number(int i)
        {
            if (!BeltAllowed || Belt == null || Run == null || i >= Belt.Tiles.Length) return;
            var t = Belt.Tiles[i];
            if (Shift || t == null)
            {
                lastSlot = t;
                hover = null;
                Say(Cards.Slot(Belt, i, true));
            }
        }
        void ReadBoard()
        {
            if (ReviewAvailable(Top)) { Say(finalBoard.All); return; }
            if (Top == null && Targeting)
            {
                RefreshTargets(0);
                Say(targets.Count == 0 ? DescribeTarget() :
                    Join(targets.Select(tile => Join(Cards.Name(tile), Position(tile))).ToArray()));
                return;
            }
            if (Run?.Board?.Tiles.Count != 9) { Say("No board"); return; }
            Say(Join(Enumerable.Range(0,3).Select(row => $"Row {row+1}. " +
                string.Join(", ", Run.Board.Tiles.Skip(3*row).Take(3).Select(Cards.Name))).ToArray()));
        }
        string Square()
        {
            var tile = Cell;
            return Cards.Describe(tile, Cards.GoldCost(tile), Coordinates(cell));
        }

        int Selection(StackableUi top)
        {
            if (top is TraitSelectionScreen) return Field<int>(top, "_selectedItemIndex");
            if (top is TreasureScene) return Field<int>(top, "_selectedTileIndex");
            if (top is DraftScreen) return Field<int>(top, "_selectedSlotIndex");
            if (top is BuyItemView) return Field<int>(top, "_currentShopModelIndex");
            return -1;
        }
        Tile FocusCard()
        {
            var top = Top;
            if (top is BossIntroScene intro) return intro.Boss;
            if (top is KrumitsNotes notes) return notes.Tile;
            if (top is SelectItemScreen item) return item.Data;
            if (top is TreasureScene treasure) return treasure.Contents?.ElementAtOrDefault(Selection(top));
            if (top is DraftScreen draft) return draft.DraftModel.Tiles.ElementAtOrDefault(Selection(top));
            if (top is BuyItemView) return Field<BuyableItem>(top, "_item") as Tile;
            if (top is ConfirmHeroScreen confirm && menu.FocusedControl is ClickMonitorBehavior)
                return RunSetup.Reward(confirm);
            if (top == null && Targeting) return target;
            if (Direct(top)) return menu.Card;
            if (hover != null) return hover;
            if (BeltAllowed && lastSlot != null && Belt?.ContainsTile(lastSlot) == true) return lastSlot;
            if (!hud && top is BattleScene) return Enemy;
            return !hud && BoardOpen ? Cell : menu.Card;
        }

        string FocusDescription()
        {
            var t = Top;
            if (reviewing) return finalBoard.Focus;
            if (t == null && travel) return TravelText();
            if (t == null && MainOpen) return menu.Read();
            if (t == null && !BoardOpen) return "Loading";
            if (t is BossIntroScene intro)
                return BossAnnouncement(intro.Boss?.FancyBossName, intro.Boss == null ? "" : Cards.Name(intro.Boss),
                    intro.Quote && !string.IsNullOrWhiteSpace(intro.Quote.text) ? intro.Quote.text : intro.Boss?.Quote);
            if (t is ScoreCalculationDialog score) return (breakdown ?? ReadRows(score)).Read();
            if (t is ResultPanel panel)
                return Join(panel.Outcome, panel.Ready ? menu.Read() : "Waiting for results",
                    ReviewAvailable(t) ? "Tab to review the final board" : "");
            if (t is SummaryScreen summary)
                return Join(summary.ResultValue.text, "Score " + summary.ScoreValue.text,
                    "Duration " + summary.RunDurationValue.text, summary.Difficulty.text, menu.Read());
            if (t is DailyChallengeDialog daily) return DailyRead(daily);
            if (t is KrumitsNotes notes) return Join(notes.Title.text, Cards.Describe(notes.Tile),
                Menus.Visible(notes.Flavor) ? notes.Flavor.text : "", menu.Read());
            if (t is RunHistoryScreen history) return Join(Menus.Visible(history.NoRunData) ? history.NoRunData.text : "", menu.Read());
            if (t is Encyclopedia book) return Join(Menus.BookPage(book), menu.Read());
            if (t is SettingsDialog settings) return Join(Menus.SettingsPage(settings), menu.Read());
            if (t is WebView web) return Join(web.Title.text, web.Content.text, menu.Read());
            if (t is Credits credits) return Join(Menus.TextOf(credits.gameObject), menu.Read());
            if (t is NewPrestigeLevelDialog level) return Join(level.NewUnlockTitle.text, level.UnlockLevel.text, level.Description.text, menu.Read());
            if (t is EnterNameDialog name) return Join(name.description.text, menu.Read());
            if (t is ImportDataDialog import) return Join(import.instructions.text, import.warning.text,
                Menus.Visible(import.loadingInfo) ? import.loadingInfo.text : "", menu.Read());
            if (t is ExportDataDialog export) return Join(export.description.text, "F4 to hear the private transfer code", menu.Read());
            if (t is ChoosePortraitDialog portrait) return Join(Menus.PortraitInfo(portrait), menu.Read());
            if (t == null && Targeting) return DescribeTarget();
            if (Busy(t)) return "Updating selection";
            if (Choice(t)) return ReadChoice(t);
            if (t is DungeonCompletionView victory)
                return Join(victory.VictoryTitle.text, victory.RewardAmount.text + " gems",
                    "Unused item bonus " + victory.UnusedItemBonusAmount.text + " gems",
                    Menus.Visible(victory.PlusDeckSizeAmount) ? "Maximum deck size " + victory.PlusDeckSizeAmount.text : "", menu.Read());
            if (t is NextDungeonPreview)
            {
                var bar = ViewLocator.Instance.UpgradeBottomBarView;
                return Join(CurrentRun.Meta.CurrentDungeon.Name, CurrentRun.Meta.Gems + " gems",
                    bar ? "Deck " + bar.DeckSizeText.text : "", bar && bar.DeckTooBigExclamation.activeSelf ? "Deck too large" : "",
                    menu.Read(), "E for upcoming enemies");
            }
            if (t is DeckBox deck) return Join(deck.DeckTitle.text, Menus.Visible(deck.CardCountText) ? deck.CardCountText.text : "", menu.Read());
            if (t is ShopBox) return Join(CurrentRun.Meta.Gems + " gems available", menu.Read());
            if (t is BuyItemView) return Join(Menus.Offer(Field<BuyableItem>(t, "_item")),
                CurrentRun.Meta.Gems + " gems available", "Space to buy. Backspace to return");
            if (t is Tutorials.Tutorial tutorial) return tutorial.Text;
            if (t is PerkDetailScreen) return Join(Cards.Perks(Hero), "Backspace to close");
            if (t is AreYouSureDialog q) return Join(q.Title.text, q.Description.text, menu.Read());
            if (t is SelectItemScreen item)
            {
                var acquire = item.BottomBar as AcquireTileBar;
                return Join(Cards.Describe(item.Data, acquire ? Cards.GoldCost(item.Data) : null),
                    Menus.Visible(item.SpecialMessage) ? item.SpecialMessage.text : "", menu.Read(acquire));
            }
            if (t is ReplaceTileScreen replace) return Join("Choose a card to replace with " + Cards.Name(replace.AcquiredTile), menu.Read());
            if (!hud && BeltAllowed && (hover != null || lastSlot != null && Belt?.ContainsTile(lastSlot) == true))
                return Cards.Describe(FocusCard());
            if (!hud && BoardOpen) return Square();
            if (!hud && t is BattleScene) return Join(EnemyDetails(), Cards.Health(Hero), "Space to use or attack. Backspace to cancel or flee");
            if (menu.HasFocus) return menu.Read();
            return Menus.TextOf(t?.GetGameObject());
        }

        void ReadScreen()
        {
            if (Top is DailyChallengeDialog daily) { Say(Join(DailyDetails(daily), daily.UpdateFrequencyText.text)); return; }
            if (Top is ExportDataDialog export) { Say(Join(export.description.text, export.code.text)); return; }
            if (Top is ImportDataDialog || Top is ChoosePortraitDialog || Top is EnterNameDialog ||
                Top is Encyclopedia || Top is WebView) { Say(FocusDescription()); return; }
            if (Top is MutationDialog mutations) { Say(RunSetup.Summary(mutations)); return; }
            if (Top is ExplorerDialog explorer) { Say(RunSetup.Summary(explorer)); return; }
            if (Top is ConfirmHeroScreen confirm) { Say(RunSetup.Confirmation(confirm)); return; }
            if (Top is SelectHeroScene) { Say(menu.Read()); return; }
            if (Top == null && travel) { Say(TravelText()); return; }
            if (Top == null && MainOpen) { Say(Join("Main menu", Menus.TextOf(mainMenu.gameObject))); return; }
            if (reviewing) { Say(finalBoard.All); return; }
            if (Top is ScoreCalculationDialog || Top is ResultPanel || Top is BossIntroScene) { Say(FocusDescription()); return; }
            string text = Join(Menus.Roots(Top).Select(Menus.TextOf).ToArray());
            Say(string.IsNullOrEmpty(text) ? FocusDescription() : text);
        }

        void SyncContext(StackableUi top, bool board)
        {
            if (!ReferenceEquals(top, observed) || board != onBoard || (top == null && MainOpen) != onMain)
                ContextChanged(top, board);
        }

        void ContextChanged(StackableUi top, bool board)
        {
            observed = top;
            victorySpoken = false;
            reviewing = false;
            breakdown = top is ScoreCalculationDialog score ? ReadRows(score) : null;
            onBoard = board;
            onMain = top == null && MainOpen;
            menu.Reset();
            hover = lastSlot = null;
            hud = false;
            previousSelection = -1;
            announceAt = Time.unscaledTime;
            retryAt = announceAt + 1.6f;
            if (board && !Targeting && Run.Battle == null && Belt != null)
            {
                // A selected card can survive returning from a menu or battle.
                foreach (var card in Belt.Tiles)
                    if (card != null && Belt.IsTileSelected(card) && card.RequiresTarget)
                    {
                        SetTargets(card, Belt);
                        break;
                    }
            }
        }

        void Track()
        {
            var t = Top;
            var now = Time.unscaledTime;
            bool board = BoardOpen;
            SyncContext(t, board);
            if (t is DailyChallengeDialog daily) { TrackDaily(daily); return; }
            if (t == null && travel) { TrackMap(); return; }
            // An empty stack also occurs before the title screen, during travel,
            // and after the last monster falls. Ignore controls left in the scene.
            if (t == null && !board && !onMain) { announceAt = 0; return; }
            if (t is DungeonCompletionView && !victorySpoken)
            {
                // The reward text is already populated. The button slides in later.
                victorySpoken = true;
                Say(Join("Dungeon complete", FocusDescription()), true);
            }
            if (t is Tutorials.Tutorial) { announceAt = 0; return; }
            if (Busy(t)) return;
            if (t is ResultPanel panel && (panel.Closing || !panel.View || reviewing)) return;
            if (t is ScoreCalculationDialog || t is BossIntroScene)
            {
                if (announceAt > 0)
                {
                    announceAt = 0;
                    string message = FocusDescription();
                    string title = t is BossIntroScene ? "Boss introduction" : "Score breakdown";
                    Logger.LogInfo($"Focus: {title}, spoken text length {message.Length}");
                    Say(message);
                }
                return;
            }
            if (announceAt > 0 && now >= announceAt)
            {
                if (Choice(t) && !PrepareChoice(t)) return;
                if (!board && !(t is BattleScene) && !Choice(t) && !(t is BuyItemView))
                {
                    if (onMain && (!Menus.Visible(mainMenu.StartButton) || string.IsNullOrWhiteSpace(mainMenu.StartText.text))) return;
                    menu.Scan(t, main: mainMenu);
                    if (Direct(t) &&
                        !(t is ResultPanel waiting && !waiting.Ready) && !menu.HasFocus && now < retryAt)
                    { announceAt = now + 0.03f; return; }
                }
                announceAt = 0;
                previousSelection = Selection(t);
                string label = FocusDescription();
                if (string.IsNullOrEmpty(label) && now < retryAt)
                    announceAt = now + 0.05f;
                else
                {
                    string location = ScreenName(t, board);
                    if (t is ResultPanel result)
                    {
                        location = "Run results";
                        if (result.Announced && result.Ready) label = menu.Read();
                        result.Announced = true;
                    }
                    if (t is DungeonCompletionView) label = menu.Read();
                    if (string.IsNullOrEmpty(label)) return;
                    string message = onMain ? arrivals.Home(label) : board ? arrivals.Board(label) :
                        t is DungeonCompletionView ? label : Join(location, label);
                    Logger.LogInfo($"Focus: {location}, controls {menu.Count}, spoken text length {message.Length}");
                    Say(message, false);
                }
            }
            else if (announceAt == 0 && (Choice(t) || t is BuyItemView))
            {
                int selection = Selection(t);
                if (previousSelection != selection) { previousSelection = selection; Say(FocusDescription()); }
            }
        }

        void SwitchFocus()
        {
            if (Top is DailyChallengeDialog daily) { DailyTab(daily); return; }
            if (Top is MutationDialog || Top is ExplorerDialog) { ReadScreen(); return; }
            if (ReviewAvailable(Top)) { ToggleReview(); return; }
            if (Targeting || !BoardOpen && !(Top is BattleScene)) { Say(FocusDescription()); return; }
            hud = !hud;
            hover = lastSlot = null;
            if (hud)
            {
                menu.Scan(null, true);
                if (!menu.HasFocus) { hud = false; Say("No extra controls"); return; }
            }
            Say(FocusDescription());
        }

        bool Handle(bool pressedConfirm, bool releasedConfirm = false)
        {
            var top = Top;
            bool board = BoardOpen;
            SyncContext(top, board);
            if (top == null && travel)
            {
                if (!pressedConfirm && !releasedConfirm) Say(TravelText());
                return true; // NavigableMap.Update owns the native confirmation.
            }
            if (top is Tutorials.Tutorial) return false;
            if (top == null && !board && !onMain) return false;
            if (ResultPage(top) && HandleResults(top, pressedConfirm)) return true;
            if (top == null && Targeting) { Consume(); HandleTarget(pressedConfirm); return true; }
            if (Choice(top)) { HandleChoice(top, pressedConfirm); return true; }
            if (Press(KeyCode.Backspace)) { Consume(); Back(top); return true; }
            if (top is DailyChallengeDialog daily) { HandleDaily(daily, pressedConfirm); Consume(); return true; }
            if (NativeConfirm(top)) return false;
            if (top is BuyItemView buy)
            {
                if (pressedConfirm && !ChoiceInput.CanConfirm(Selection(top), previousSelection,
                        CurrentRun.Meta.CurrentShopViewModel.Items.Count, announceAt == 0)) return true;
                Consume();
                if (pressedConfirm) buy.OnKeyPress(KeyCode.Space);
                else if (!Menus.Click(DX + DY < 0 ? buy.LeftArrowButton : buy.RightArrowButton)) Say(FocusDescription());
                return true;
            }
            if (!hud && (board || top is BattleScene))
            {
                if (pressedConfirm || releasedConfirm)
                {
                    if (pressedConfirm && UseCard()) return true;
                    if (top is BattleScene)
                    {
                        if (!pressedConfirm) return false;
                        Consume();
                        UiStackManager.OnKeyPress(KeyCode.Space, "main");
                        return true;
                    }
                    Consume();
                    SelectCell();
                }
                else
                {
                    Consume();
                    if (board)
                    {
                        if (!TryBoardMove(cell, DX, DY, out int next)) return true;
                        cell = next;
                    }
                    hover = lastSlot = null;
                    if (board) Say(Square());
                    else Say(DX + DY < 0 ? Join(ReadForecast(), Cards.Stats(Hero)) : EnemyDetails());
                }
                return true;
            }
            var before = menu.FocusedControl;
            menu.Scan(hud ? null : top, hud, mainMenu);
            if (!menu.HasFocus) return Direct(top);
            Consume();
            hover = lastSlot = null;
            if (Direct(top) && pressedConfirm && !ReferenceEquals(before, menu.FocusedControl))
            {
                Say(FocusDescription());
                return true;
            }
            Say(pressedConfirm || releasedConfirm ? menu.Activate(top) : menu.Move(DX, DY));
            return true;
        }
        void Consume() { consumedFrame = Time.frameCount; announceAt = 0; }

        bool UseCard()
        {
            if (Belt == null) return false;
            var equipped = Belt.SelectedTiles;
            if (lastSlot != null && equipped.Remove(lastSlot)) equipped.Add(lastSlot);
            equipped.Reverse();
            foreach (var t in equipped)
            {
                var button = Accept(t);
                if (!button) continue;
                Consume();
                if (!Menus.Click(button)) Say("Cannot use " + Cards.Name(t) + " now");
                return true;
            }
            if (equipped.Any(t => t.RequiresTarget))
            {
                Consume();
                Say("Choose a valid target");
                return true;
            }
            return false;
        }

        void SelectCell()
        {
            var tile = Cell;
            if (tile?.View == null || tile is EmptyTile) { Say("Empty"); return; }
            if (Belt?.SelectedTiles.Any(t => t.RequiresTarget) == true) { Say("Invalid target"); return; }
            var select = tile.View.GetComponent<SelectTileOnBoardBehavior>();
            if (!Menus.Visible(select) || !select.IsClickEnabled) { Say("Card unavailable"); return; }
            if (tile.View.GetComponent<Defended>()) { Say("Defended"); return; }
            Menus.Click(select);
        }

        void Back(StackableUi top)
        {
            if (hud) { SwitchFocus(); return; }
            if (top is BattleScene scene)
            {
                var go = Run.Battle.HasHeroAttackedAtLeastOnce ? scene.FleeButton : scene.CancelButton;
                if (!go || !Menus.Click(go.GetComponentInChildren<Button>())) Say("Cannot leave battle now");
                return;
            }
            if (top is AreYouSureDialog q) { Menus.Click(q.BottomBar.CancelButton); return; }
            if (top is ChooseModeDialog || top is RunHistoryScreen)
            {
                var bar = top is RunHistoryScreen history ? history.CancelBar : Field<OkCancelBottomBar>(top, "_okCancelBottomBar");
                if (bar && Menus.Click(bar.CancelButton)) return;
                Say("Back unavailable");
                return;
            }
            if (top is SelectHeroScene heroes) { heroes.DoExit(); return; }
            if (top is ReplaceTileScreen) { top.OnKeyPress(KeyCode.Escape); return; }
            if (top == null)
            {
                var active = Belt?.SelectedTiles.LastOrDefault(t => t.RequiresTarget || Accept(t));
                if (active != null && BoardOpen) Timeline.Instance.QueueAction(new SelectTileInBeltTask(active, Belt, false));
                else Say("Nothing to go back to");
                return;
            }
            if (!top.IsDismissable()) { Say("This screen requires a choice"); return; }
            if (top is SettingsDialog || top.PopAutomaticallyOnDismiss()) UiStackManager.Pop("main");
            else
            {
                // Some native dialogs consult IsCancelButtonTapped again in OnKeyPress.
                simulatingCancel = true;
                try { top.OnKeyPress(KeyCode.Escape); }
                finally { simulatingCancel = false; }
            }
        }
        static bool simulatingCancel;
        [HarmonyPostfix, HarmonyPatch(typeof(KeyboardManager), nameof(KeyboardManager.IsCancelButtonTapped))]
        static void Cancel(ref bool __result) { if (simulatingCancel) __result = true; }
    }
}
