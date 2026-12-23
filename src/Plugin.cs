using System;
using System.IO;
using System.Collections.Concurrent;
using System.Linq;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using static KrumitAccess.Words;

namespace KrumitAccess
{
    [BepInPlugin(Id, "Krumit's Tale Accessibility", "0.7.0")]
    public sealed partial class Plugin : BaseUnityPlugin
    {
        const string Id = "local.krumit.accessibility";
        const string Help = "Arrows move. Space activates or uses. Enter confirms or fights. Backspace goes back. Escape is unchanged. " +
            "1 to 4 toggle equipment. Arrows move between valid targets or choices. Backspace puts a targeted card back. Tab reviews mutation or Explorer settings. " +
            "Daily challenge. Left and right change date. Down to Start. Tab for scores. Shift plus a number reads a slot. I inventory. H health. G gold or gems. S status. E enemy or next dungeon enemies. P perks. Shift P mutation rules. " +
            "B board. A art. K card keywords. Shift K targeting card. R repeat focus or score breakdown. T tutorial. Tab dungeon controls, or final board after defeat. F2 reconnect Prism. F3 toggle speech. F4 screen text. F5 repeat last message. " +
            "F6 repeat last action or combat round. F7 toggle board edge sounds. F8 toggle board wrapping. Page up and page down review earlier and later actions.";
        static Plugin instance;
        readonly Harmony patches = new Harmony(Id);
        Speech voice;
        readonly ConcurrentQueue<string> speechLog = new ConcurrentQueue<string>();
        string lastMessage;
        float nextError;
        bool muted;
        int consumedFrame = -1, releasedFrame = -1;
        bool ready;

        void Awake()
        {
            instance = this;
            try
            {
                patches.PatchAll(typeof(Plugin));
                ready = true;
                Logger.LogInfo("Accessibility hooks loaded: " + patches.GetPatchedMethods().Count());
            }
            catch (Exception ex) { Logger.LogError(ex); }
        }

        bool checkSetup;
        void Start()
        {
            Connect();
            checkSetup = File.Exists(Path.Combine(Paths.BepInExRootPath, "KrumitAccess", "CheckSetup.txt"));
        }
        void Connect()
        {
            try
            {
                voice?.Dispose();
                var path = Path.Combine(Paths.BepInExRootPath, "KrumitAccess", "prism.dll");
                voice = new Speech(() => new Prism(path), speechLog.Enqueue);
                muted = false;
                Say("Krumit's Tale accessibility. F1 for help.");
            }
            catch (Exception ex) { Logger.LogError(ex); }
        }

        void OnDestroy()
        {
            ready = false;
            instance = null;
            patches.UnpatchSelf();
            ReleaseCues();
            voice?.Dispose();
        }

        void Report(Exception ex)
        {
            if (Time.unscaledTime < nextError) return;
            nextError = Time.unscaledTime + 3;
            Logger.LogWarning(ex);
        }
        void Say(string text, bool interrupt = true)
        {
            text = Clean(text);
            if (text.Length == 0) return;
            lastMessage = text;
            if (muted || voice == null) return;
            voice.Say(text, interrupt);
        }

        static bool Editing
        {
            get
            {
                var go = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
                return go && (go.GetComponent<InputField>()?.isFocused == true || go.GetComponent<TMP_InputField>()?.isFocused == true);
            }
        }
        static bool Enabled => instance && instance.ready;
        static bool Up(KeyCode k) => Input.GetKeyUp(k);
        static bool Press(KeyCode k) => Input.GetKeyDown(k);
        static bool Shift => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        static bool Confirm => Up(KeyCode.Space) || Up(KeyCode.Return) || Up(KeyCode.KeypadEnter);
        static int DX => Press(KeyCode.LeftArrow) ? -1 : Press(KeyCode.RightArrow) ? 1 : 0;
        static int DY => Press(KeyCode.UpArrow) ? -1 : Press(KeyCode.DownArrow) ? 1 : 0;
        static StackableUi Top => UiStackManager.Peek("tutorial") ?? UiStackManager.Peek("main") ?? instance?.results;
        static bool BeltAllowed => Top is BattleScene || Top == null && !instance.travel;

        readonly ChoiceInput keys = new ChoiceInput();
        static int Pressed => (Press(KeyCode.Space) ? 1 : 0) | (Press(KeyCode.Return) ? 2 : 0) | (Press(KeyCode.KeypadEnter) ? 4 : 0);
        static int Released => (Up(KeyCode.Space) ? 1 : 0) | (Up(KeyCode.Return) ? 2 : 0) | (Up(KeyCode.KeypadEnter) ? 4 : 0);
        // Navigate on press. Native screens still receive their key-up events.
        // A press that opened a card must never take it on the matching release.
        [HarmonyPrefix, HarmonyPatch(typeof(ViewLocator), "Update")]
        static bool Route()
        {
            if (!Enabled) return true;
            try
            {
                int down = Pressed, up = Released;
                bool swallowed = instance.keys.Swallow(down, up);
                if (swallowed) instance.releasedFrame = Time.frameCount;
                bool move = DX != 0 || DY != 0 || Press(KeyCode.Backspace);
                if (swallowed && down == 0 && !move) return false;
                bool arrowUp = Up(KeyCode.LeftArrow) || Up(KeyCode.RightArrow) || Up(KeyCode.UpArrow) || Up(KeyCode.DownArrow);
                if (!move && down == 0 && up == 0 && !arrowUp && !Up(KeyCode.Escape)) return true;
                if (Editing) return up == 0 && !arrowUp;
                var top = Top;
                if (instance.Busy(top)) { instance.keys.Claim(down); return false; }
                if (Direct(top) || top == null && instance.Targeting)
                {
                    if (down != 0 || move || (Choice(top) || instance.reviewing || top is Code.dungeon.ui.ScoreCalculationDialog) && Up(KeyCode.Escape))
                    {
                        instance.keys.Claim(down);
                        if (instance.consumedFrame != Time.frameCount) instance.Handle(down != 0);
                        return false;
                    }
                    if (up != 0 || arrowUp) return false;
                }
                if (Up(KeyCode.Escape) || Up(KeyCode.D) || Up(KeyCode.X) || Up(KeyCode.Delete)) return true;
                bool earlySpace = (down & 1) != 0 && !instance.hud && (BoardOpen || top is BattleScene);
                if (!earlySpace && up == 0 && !move) return true;
                if (instance.consumedFrame == Time.frameCount) return false;
                bool handled = instance.Handle(earlySpace, up != 0 && !swallowed);
                if (earlySpace && handled) instance.keys.Claim(1);
                return !handled;
            }
            catch (Exception ex)
            {
                instance.Report(ex);
                instance.keys.Claim(Pressed);
                return instance.consumedFrame != Time.frameCount;
            }
        }

        // AcquireTileBar also polls Space independently of the main UI stack.
        [HarmonyPrefix, HarmonyPatch(typeof(AcquireTileBar), "Update")]
        static bool AcquireInput() => !Enabled || !Confirm;

        // DraftScreen polls releases outside ViewLocator and dismisses the
        // screen without ever calling its take action.
        [HarmonyPrefix, HarmonyPatch(typeof(DraftScreen), "Update")]
        static bool DraftInput() => !Enabled;

        // The native Update cycles through hidden campaign and daily buttons
        // and handles Return even when a reward dialog covers this screen.
        [HarmonyPrefix, HarmonyPatch(typeof(ConfirmHeroScreen), "Update")]
        static bool ConfirmHeroInput() => !Enabled;

        // The map also reads releases, including the key that started travel.
        [HarmonyPrefix, HarmonyPatch(typeof(NavigableMap), "Update")]
        static bool MapInput() => !Enabled || !Confirm ||
            (!instance.keys.Owns(Released) && instance.releasedFrame != Time.frameCount && !Direct(Top));

        [HarmonyPrefix, HarmonyPatch(typeof(Code.dungeon.ui.PetBeltView), "HandleInput")]
        static bool PetInput(BeltView __instance) => BeltInput(__instance);

        [HarmonyPrefix, HarmonyPatch(typeof(BeltView), "HandleInput")]
        static bool BeltInput(BeltView __instance)
        {
            if (!Enabled) return true;
            // Both views normally poll the same four slots on release. Dispatch the
            // same game task on press, once, only from the current belt's view.
            if (!Input.anyKeyDown) return false;
            try
            {
                var belt = Belt;
                if (belt == null || Run?.Hero == null || Run.Hero.CurrentHp <= 0 || Editing || !BeltAllowed ||
                    (belt.View && belt.View != __instance) || (!belt.View && __instance.Belt != belt)) return false;
                for (int i = 0; i < 4 && i < belt.Tiles.Length; ++i)
                {
                    if (!Press(KeyCode.Alpha1+i) && !Press(KeyCode.Keypad1+i)) continue;
                    if (!Shift && instance.Targeting) instance.TargetNumber(belt.Tiles[i]);
                    else if (Shift || belt.Tiles[i] == null) instance.Number(i);
                    else if (__instance.IsHidden && !(__instance is Code.dungeon.ui.PetBeltView)) instance.Say("Inventory busy");
                    else Timeline.Instance.QueueAction(new SelectTileInBeltTask(belt.Tiles[i], belt));
                    break;
                }
            }
            catch (Exception ex) { instance.Report(ex); }
            return false;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(SelectTileInBeltTask), nameof(SelectTileInBeltTask.ExecuteAnimation))]
        static void Equipped(Tile tileToSelect, Belt belt)
        {
            if (!Enabled) return;
            try
            {
                int i = belt.IndexOfTile(tileToSelect);
                if (i < 0) return;
                bool on = belt.IsTileSelected(tileToSelect);
                if (!on && tileToSelect == instance.source) instance.ClearTargets();
                instance.lastSlot = on ? tileToSelect : null;
                if (on && instance.usedCard == tileToSelect) instance.usedCard = null;
                if (on && tileToSelect.RequiresTarget && Run?.Battle == null)
                {
                    instance.BeginTargets(tileToSelect, belt, i);
                    return;
                }
                if (!on && instance.AutomaticDeselection(tileToSelect)) return;
                instance.Say(Join(instance.ReadForecast(), "Slot " + (i+1), on ? "Equipped" : "Unequipped",
                    on ? Cards.Describe(tileToSelect) : Cards.Name(tileToSelect),
                    !on ? "" : Accept(tileToSelect) ? "Space to use" : tileToSelect.RequiresTarget ? "Choose a target with arrows, then Space" : ""));
            }
            catch (Exception ex) { instance.Report(ex); }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(TileToolTip), "Show", new Type[]{typeof(string),typeof(string),typeof(float),typeof(Tile),typeof(bool)})]
        static void Tooltip(string title, string description, Tile tile)
        {
            if (!Enabled || ResultPage(Top) || Top is DungeonCompletionView || Top is BossIntroScene) return;
            try
            {
                // Equip and consumption both show a tooltip before their own result.
                if (tile != null && (Belt?.IsTileSelected(tile) == true || instance.AutomaticDeselection(tile))) return;
                instance.hover = tile;
                instance.Say(tile == null ? Join(title, description) : Cards.Describe(tile), false);
            }
            catch (Exception ex) { instance.Report(ex); }
        }
        [HarmonyPostfix, HarmonyPatch(typeof(TileToolTip), nameof(TileToolTip.Dismiss))]
        static void DismissTooltip() { if (Enabled) instance.hover = null; }

        [HarmonyPostfix, HarmonyPatch(typeof(Code.dungeon.ui.NewHeroPopup), nameof(Code.dungeon.ui.NewHeroPopup.Show))]
        static void HeroPopup(Code.dungeon.ui.NewHeroPopup __instance)
        {
            if (Enabled && __instance.gameObject.activeInHierarchy)
                instance.Say(Join(__instance.title?.text, __instance.quote?.text), false);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(ErrorMessageView), "Show")]
        static void Error(string message) { if (Enabled) instance.Say(message); }

        [HarmonyPostfix, HarmonyPatch(typeof(TutorialMessageView), "Show")]
        static void Tutorial(TutorialMessageView __instance)
        {
            if (Enabled && __instance.Tutorial != null)
                instance.Say(Join(__instance.Tutorial.Text, __instance.Tutorial.ShowNextButton ? "Space to continue" : ""));
        }

        void LateUpdate()
        {
            while (speechLog.TryDequeue(out string notice)) Logger.LogInfo(notice);
            if (!ready) return;
            if (!Application.isFocused) { if (feed.Pending) feed.Flush(); return; }
            try
            {
                if (Press(KeyCode.F2)) { Connect(); return; }
                if (Press(KeyCode.F3))
                {
                    muted = !muted;
                    if (muted) voice?.Stop(); else Say("Speech on");
                    return;
                }
                if (!ViewLocator.Instance) return;
                PrepareCues();
                FlushActions();
                Track();
                if (Editing) return;
                if (checkSetup && previousMenu && previousMenu.activeInHierarchy && Top == null)
                {
                    checkSetup = false;
                    CheckRunSetup();
                }
                if (forecastChanged && Top is BattleScene) Say(ReadForecast(true), false);
                if (Press(KeyCode.F8))
                {
                    wrapBoard = !wrapBoard;
                    Say(wrapBoard ? "Board wrapping on" : "Board walls on");
                }
                else if (Press(KeyCode.F7))
                {
                    cuesEnabled = !cuesEnabled;
                    Say(!cuesEnabled ? "Board edge sounds off" : wrapBoard && !cuesPrepared ? "Wrap sounds unavailable" : "Board edge sounds on");
                }
                else if (Press(KeyCode.F6)) Say(feed.Review(0));
                else if (Press(KeyCode.PageUp)) Say(feed.Review(1));
                else if (Press(KeyCode.PageDown)) Say(feed.Review(-1));
                else if (Press(KeyCode.F1)) Say(Help);
                else if (Press(KeyCode.F5)) Say(lastMessage);
                else if (Press(KeyCode.F4)) ReadScreen();
                else if (Press(KeyCode.T)) Say(TutorialMessageView.Instance && TutorialMessageView.Instance.gameObject.activeInHierarchy ?
                    TutorialMessageView.Instance.Tutorial.Text : "No tutorial prompt");
                else if (Press(KeyCode.A)) Say(reviewing ? finalBoard.Art : Cards.Illustration(FocusCard()));
                else if (Press(KeyCode.K)) Say(KeywordHelp());
                else if (Press(KeyCode.R)) Say(FocusDescription());
                else if (Press(KeyCode.Tab)) SwitchFocus();
                else if (Press(KeyCode.H)) Say(Cards.Health(ReadingHero));
                else if (Press(KeyCode.G)) Say(Gold());
                else if (Press(KeyCode.S)) ReadStatus();
                else if (Press(KeyCode.P) && Shift) ReadRules();
                else if (Press(KeyCode.P)) Say(Cards.Perks(ReadingHero));
                else if (Press(KeyCode.I)) ReadInventory();
                else if (Press(KeyCode.E)) ReadEnemy();
                else if (Press(KeyCode.B)) ReadBoard();
            }
            catch (Exception ex) { Report(ex); }
        }
    }
}
