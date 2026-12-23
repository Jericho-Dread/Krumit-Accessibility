# Krumit's Tale Accessibility 0.7.1

This Windows x64 BepInEx 5 plugin adds spoken menus, card details and keyboard controls to the Steam version of Meteorfall Krumit's Tale. It uses Prism 0.18.4 and the screen reader that Prism selects. Start NVDA before the game. After the startup announcement, press F1 for help. Press R to hear the current selection.

## Install on Windows

1. Install Meteorfall Krumit's Tale through Steam, then close the game.
2. [Download the complete Windows x64 release](https://github.com/Jericho-Dread/Krumit-Accessibility/releases/download/v0.7.1/Krumit.Accessibility-0.7.1-win-x64.zip). On the releases page choose the file ending in **win-x64.zip** under Assets. The GitHub source archives are for developers.
3. Extract the ZIP to a temporary folder. It includes BepInEx 5.4.23.5, Prism, the mod, this README and third-party notices. You do not need to download an NVDA controller DLL.
4. In your Steam Library, open the game's context menu and choose **Manage**, then **Browse local files**. You should find `krumit.exe`. If BepInEx 5 x64 is already installed, skip to step 6.
5. On a fresh install, copy the **contents** of the extracted folder directly into the folder containing `krumit.exe`. Check that `winhttp.dll` and `doorstop_config.ini` sit beside the executable. The paths below must have only one BepInEx folder.
   - `BepInEx\core\BepInEx.dll`
   - `BepInEx\plugins\Krumit.Accessibility.dll`
   - `BepInEx\KrumitAccess\prism.dll`
6. **If you already use BepInEx 5 x64 for Unity Mono**, copy only the extracted `BepInEx\KrumitAccess` folder and `BepInEx\plugins\Krumit.Accessibility.dll` into the matching locations. Replace the previous mod files. Keep your loader, other plugins and configuration.
7. Start NVDA and launch the game through Steam. Listen for “Loading Krumit's Tale. F1 for help.” Press **R** to repeat focus or **F2** to reconnect Prism.

## Startup and transitions

When the main menu opens, you hear **Main menu**, the game's Start or Resume option, then “Arrows to browse. Space to select.” The hint plays once per launch. **F4** reads the main menu text.

While screens change, the mod skips leftover buttons. The map announces the destination. When the board becomes playable, you hear **Dungeon board** followed by the focused tile. Returning from a fight or closing a card reads the tile without repeating the heading. Press **Tab** to explore additional controls.

To disable the mod, close the game and move `Krumit.Accessibility.dll` out of `BepInEx\plugins`. To remove the mod's remaining files, remove `BepInEx\KrumitAccess`. Keep BepInEx if other mods use it.

## Daily Challenge

On opening the menu you hear the date, challenge name, assigned hero, rules, remaining time when available, and leaderboard status. The game loads scores separately. A reply announces the number of scores, an empty board or an error without moving focus.

- **Left and Right** move to earlier or later dates. Each date opens on its description.
- **Up and Down** cycle through the description, Start when available and individual scores. **Down once from today's description** focuses Start. **Space or Enter on Start** uses the game's normal start and replay rules. On a description or score these keys repeat the text. Past dates are for review.
- **Tab** jumps to the first score or returns to the description. Each score reads rank, player, score and duration. Your highlighted entry is identified. If there are no entries, Tab reads the status and update schedule.
- **R** repeats focus. **F4** reads the challenge and leaderboard information. **K** explains recognized keywords in the rules. **Backspace** leaves the menu.

## Other menus

- **Run history** reads the hero, outcome, score, duration, difficulty or mode, and date. Open a run to review the summary and score calculation.
- **Encyclopedia** lets you select a category, inspect discovered cards, switch pages and open Krumit's notes. Press **F4** for the current section, progress and page. The mod skips undiscovered cards.
- **Settings** uses Up and Down to browse and Space or Enter to open tabs or toggle switches. Left and Right adjust sliders in five percent steps and browse resolution and language. Activate the matching Apply button to confirm those selections.
- **Profile and transfer dialogs** identify the field and action. Space or Enter starts editing. While editing, typing goes to the game. Enter can save a player name. Importing replaces the current save. **F4 in Export** reads the private transfer code aloud, so use it in private.
- **Help** identifies guide, wiki and community links. Some open another app or website. Steam overlays and external windows use their own accessibility support.

## Choosing a mode and hero

Use the arrows to browse. Press **Space or Enter** to activate the focused choice and **Backspace** to return. **R** repeats the current choice.

- **Mutation** allows exactly one mutation. Focus starts on the selected one. Each row reads its name, selection state, effect and any hero restriction. Browsing leaves your selection unchanged. Space replaces it and tells you what changed. Selecting it again keeps it on.
- **Boss dungeons only** is a separate switch. Some mutations lock it on or make it unavailable. **Tab or F4** reads the current selection and the boss rule from anywhere in the menu. Choose **Continue to hero selection** to pick the hero for the run.
- **Explorer** has eight independent options. Space toggles an option and announces its new state. **Tab or F4** lists enabled options. Choose **Continue to hero selection** to play with the selected rules.
- **Hero selection** reads each character's name, class, availability, level when applicable, starting health, attack and starting perk. **H**, **S** and **P** read health, stats and perks for the highlighted hero. Listen for lock requirements, mutation restrictions and DLC purchase options.
- **Confirm hero** starts on Start run. Use Up or Down to browse the next reward when available and the Back button. Space opens the focused reward or activates the focused button. When difficulty is unlocked, Left and Right adjust it and read the effects.
- **Shift+P** repeats the mutation rules during the run, including the second hero if the game assigned one.

The mod works with the base Steam game and uses its roster to check whether you own Varfa the Ranger. An unowned ranger card may appear as a purchase option. The mod does not change DLC ownership or unlocks.

## Playing with the keyboard

On the main menu, use Down or Right to go forward and Up or Left to go back. Space or Enter activates the spoken choice. Mod navigation, reading keys, inventory numbers and Space on the board and in combat respond on key press. Native selection screens and shortcuts such as Enter retain the game's key-release behavior.

On the world map, listen for the destination name. Space skips travel. When you arrive, the mod reads the location description and tells you when you can press Space to enter. **R** repeats the map information.

- **Arrows** move around the three-by-three board. You hear the card name, cost, durability and other details, then the row and column. Cards skip fields that don't apply. The same order applies when targeting and reviewing the final board. Row 1 is the top row. Column 1 is the left column.
- **Board walls** are on by default. Pressing an arrow past an edge plays the game's error sound. You stay on the same tile and its description keeps playing. This also works on the final board after defeat. Menus still wrap.
- **F8** switches between walls and wrapping for this session. With wrapping on, two notes mark the tile you left and the tile you reached. Pitch follows the row and stereo position follows the column. For example, Up from the top-left tile plays high then low on the left. Left from that tile plays two high notes from left to right. Reversing direction reverses the notes.
- **Space or Enter** opens a board card. For an item, listen for Take or Discard, use arrows to switch, then confirm. Discarding can remove the card permanently. When the inventory is full, arrows and confirm choose a card to replace.
- A coin means **gold** and a heart means **HP**. Take and Discard name the resources you gain or lose. For example, “Pay 1 gold. Gain 2 HP.” The price and any bonuses are read separately.
- **1 through 4** equip or unequip the corresponding inventory slot using the game's own rules. The numeric keypad works with Num Lock on. Press the same number again to toggle it off. Some passive effects start as soon as equipment is selected.
- **Shift plus 1 through 4** reads one slot without changing it. Hold Shift before pressing the number. **I** lists the inventory and equipped slots.
- **Ranger companion** abilities announce their gold cost to use, including level ups and pet food. Listen for “Not enough gold” if the current balance is too low. **G** checks your balance. **S** includes the companion's abilities.
- **Space** uses an equipped card with a confirmation button, preferring the last selected slot. Weapons that modify attacks apply when you fight. The game controls charges and durability.
- **Targeted cards** focus a legal target when equipped outside combat. Right or Down moves forward, Left or Up moves backward, and **B** lists only valid targets. The list includes inventory targets for cards that affect allies or equipment. With walls on, the list stops at the first and last targets. **Space or Enter** uses the card on the spoken target. If that target disappeared, listen for the updated focus and confirm again. **Backspace or the same slot number** puts the card back. Put it back before selecting another slot or switching to dungeon controls.
- **Space in combat** attacks if there is no pending card to confirm or target. **Enter in combat** retains the game's attack shortcut. Up or Left reads your combat stats. Down or Right reads the opponent and its next attack.
- **Backspace** backs out of a dismissible screen. In battle it activates Cancel before the first attack and **Flee after attacking**. On the board it can deselect a pending card. Some game prompts require a choice.
- **Escape** keeps the game's normal behavior, including opening settings. The original D, X and Delete handlers are left in place.
- **Tab** switches between board or combat focus and additional dungeon controls. Press Tab again to return. In most menus Tab repeats the selection. Daily Challenge, Explorer, Mutation and run results have special Tab commands described in their sections.
- In settings, use Up and Down to move between controls. Left and Right change a focused slider. Space or Enter switches a toggle.
- Press Space to continue a tutorial when prompted.

## Card keywords

Press **K** to hear what the focused card's keywords mean. It also explains cards directly referenced in the text. For example, if a perk gives you Frenzy, K explains what that card does. Repeated terms are read once. Press **R** to return to the normal description.

- **Marked** means the next direct hit from a targeted item or ability deals 2 extra damage, then the mark clears.
- **Frenzy** costs 2 hit points and adds 2 attack for the rest of the battle.
- On the board, use the arrows to focus a card. In the inventory, use **Shift plus its number** and then **K**.
- While aiming, **K** explains the current target. **Shift+K** explains the card you're using without changing the target.
- K also works on shop offers, draft cards, rewards, perk choices and the final board. On a hero preview it explains the starting perk. For monsters it includes active effects and keywords from the next attack.

## Pirate Lockbox and other choices

Use the card with Space, then release it. Listen for the name and details of the first option. Card drafts, treasure and perk rewards skip position counts. **Right or Down** goes to the next choice. **Left or Up** goes to the previous one. **R** repeats it and **A** describes card art. Press **Space or Enter again** to take the focused option. Releasing the key that opened the draft leaves it open. A mandatory draft requires a selection.

## Between dungeons

- **Victory** interrupts earlier speech to announce dungeon completion, gems and the unused item bonus. Listen for Continue when it becomes available. On the reward overview, arrow through the available card, perk and deck options. Confirm to open one. Treasure and perks use the same choice keys as the lockbox and skip position counts such as “one of three.” Backspace returns from a treasure or optional perk choice. Remaining rewards appear until all are claimed.
- **Next dungeon** announces your gem balance and deck size. Arrow through Shop, View deck and Continue. **E** lists the previewed enemies and their quantities on this screen or the reward overview.
- **Shop** reads each price in gems. Confirm once to inspect an item, then confirm again to buy. In the purchase preview, arrows browse adjacent offers and Backspace returns without buying. The shop also has View deck, Reroll and Leave shop. **Confirming Reroll immediately spends the quoted gems** if you have enough. Listen for the refreshed stock and balance. **G** repeats currency.
- **Deck** lets you inspect cards. When changes are allowed, Keep card is the first option. Arrow to Remove to hear the gems you receive or the cost to remove a curse. The game asks for confirmation before removing a card. Backspace closes the detail screen or deck.

## After defeat

The mod switches to results automatically and announces your score. Once the game finishes awarding XP and showing any unlocks, you hear **Continue to run summary**. Press **Space or Enter** to continue. The summary reads the result, score, duration and difficulty. Its first option is **Score calculation**. Arrow through the other options for Main menu or Retry when available.

Open **Score calculation** to hear each category and its points, followed by the total. **R or F4** repeats the whole calculation. **Right or Down** reviews one row at a time. **Left or Up** moves backward, starting with the total. **Backspace, Space or Enter** closes the calculation.

From results, the summary or the calculation, press **Tab** to review the final dungeon. The arrows explore the nine tiles, **R** repeats the tile, **A** describes its art and **B** lists the board. This copy is read-only. **Tab or Backspace** returns to results. The copy is discarded when you retry or leave the run.

## Following a fight

When a **boss appears**, the mod interrupts earlier speech to read the boss's title and quote. Press **R or F4** to hear the introduction again, **E** for the boss's details or **Space** to continue.

Highlight a monster to hear its next move when available. The board uses the monster's attack pattern. Battle uses its current move and modified damage. Press **E** to check again. The announced attack damage can change with equipment, blocking and other effects.

**Fatal to you**, **Fatal to your Skeleton** or **Fatal to Goblin** tells you who the game predicts will die in the next exchange. The warning follows the game's visible indicators. If changing equipment removes the last warning, you hear “No fatal blow.” Press **E** in battle to repeat the current warnings and enemy action.

During a round, you hear hits, blocks, healing and other effects in the order they happen. Quick enemies may hit first. The mod reads both sides' remaining HP together at the end, including your fighting minion's HP if it survived. You hear “Your Skeleton defeated” once when it falls. A weapon or armor that runs out of durability is announced as broken. A spent consumable is announced as used up.

HP is spoken as “hit points” throughout the mod. For example, you might hear “Your Skeleton hits Goblin for 3 damage. Goblin hits your Skeleton for 2 damage. You, 8 hit points. Your Skeleton, 1 hit point. Goblin, 4 hit points.” A confirmed potion can say “Used Health Potion. Used up. You recovered 2 hit points. Now 10 of 10.”

Use **F6** to hear the latest round or action from the start. **Page Up** moves to an older entry and **Page Down** moves toward the latest. The last 32 entries are kept in memory for the current dungeon. New navigation can interrupt speech without erasing this history. **F5** repeats just the last announcement.

## Reading commands

- **R** repeats focus or the current card.
- **A** describes the art for the focused card. To hear inventory art, first read that slot with Shift and its number.
- **K** explains the focused card's keywords and direct card references. **Shift+K** explains the equipped card while targeting.
- **B** lists the board by row, or the valid targets while aiming.
- **H** reads current and maximum HP.
- **G** reads dungeon gold and run gems when available.
- **S** reads hero stats, buffs, currency and dungeon progress. With a companion it also reads the companion's details and abilities. **I** identifies the companion inventory while it is active.
- **E** reads the highlighted monster or current battle enemy, including its next move and any fatal warnings. On the dungeon preview it lists upcoming enemies.
- **P** reads perks and their descriptions.
- **T** repeats the active tutorial prompt.
- **F1** reads the key summary.
- **F2** reconnects Prism, for example after restarting NVDA.
- **F3** toggles mod speech for this session.
- **F4** reads text from the current screen or dialog. This can include decorative or repeated labels.
- **F5** repeats the last announcement.
- **F6** repeats the latest combat round or action.
- **F7** toggles wall and wrap sounds for this session. The game still plays its own sounds for rejected actions.
- **F8** toggles board wrapping for this session. Each launch starts with walls on.
- **Page Up and Page Down** review earlier and later actions.

## Coverage and troubleshooting

The included English art descriptions cover 207 item images, 209 ability icons and 34 creature prefabs. Creature descriptions refer to the base artwork. Skins and animations can vary. If the mod cannot match a card, it says so. No screenshots or network service are needed. The game supplies card and tooltip text in its selected language. The mod's prompts are in English.

The mod sends speech to Prism on a dedicated thread. Results from the same frame are combined. The mod does not wait for animations or speech to finish before it handles the next input. The game determines when attacks and effects resolve, and NVDA determines when speech becomes audible. Some special effects, companion interactions and custom dialogs may have incomplete feedback. Some icons may use object names as labels. Moving the mouse over a card can change the active tooltip. Use an arrow to return to keyboard focus.

If there is no speech, start NVDA and press F2. Check BepInEx/LogOutput.log in the game folder for the backend name, hook count and any errors from Krumit's Tale Accessibility. Prism may choose another voice when NVDA is unavailable.

## Building from source

Run `.\deploy.ps1` from PowerShell with a .NET SDK installed to build, run the checks and stage the release under dist. Use `.\deploy.ps1 -Install` to install it with the game closed. Pass `-GameDir` for a nondefault Steam library. Run `.\tests\bin\Release\net472\Checks.exe --prism` from the project folder to check backend creation and disposal twice without speaking. The optional `.\tests\GameBindings.ps1 -GameDir "path to the game"` checks the game's private fields, methods and calls used by the mod without starting a run.

To run the optional startup diagnostics, create an empty `BepInEx\KrumitAccess\CheckSetup.txt` file before launching. Wait at the main menu until the card and menu checks finish in the log, then remove the marker. These checks use detached copies and sample leaderboard data. They do not start a challenge or test the live score service.

For the complete release, run `.\release.ps1` after building. It verifies the loader and source archives and packages only the named dependencies, mod, README and notices. See the script parameters for local archive paths.

## Third-party software

The project includes the native DLL and C header from the [official Prism v0.18.4 release](https://github.com/ethindp/prism/releases/tag/v0.18.4). The Windows x64 archive SHA-256 is `623ab4d0efb00d0cd278ed9e6c79c96b60951d285bf2ba8524ce4b718d003520`. The unmodified library is distributed under MPL 2.0. See the included NOTICE and LICENSES folder and [corresponding Prism source](https://github.com/ethindp/prism/tree/v0.18.4). No game assemblies or images are included.

The complete ZIP includes the [BepInEx 5.4.23.5 Windows x64 release](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5) and its dependencies. The notices folder includes license texts and the corresponding [Unity Doorstop 4.5.0 source](https://github.com/NeighTools/UnityDoorstop/tree/v4.5.0). Doorstop is distributed under the GNU LGPL 2.1. Its DLL can be replaced independently. This is an unofficial community mod.
