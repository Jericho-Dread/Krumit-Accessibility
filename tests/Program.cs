using System;
using System.IO;
using System.Linq;
using KrumitAccess;
using static KrumitAccess.Words;

static class Program
{
    static void Check(bool result, string test)
    {
        if (!result) throw new Exception(test);
    }
    static void Main(string[] args)
    {
        CheckSetup();
        CheckMenus();
        CheckKeywords();
        for (int i = 0; i < 9; ++i)
        {
            Check(Move(Move(i,1,0,true),-1,0,true) == i,"Horizontal move");
            Check(Move(Move(i,0,1,true),0,-1,true) == i,"Vertical move");
            Check(Move(i,-1,0,false) == (i % 3 == 0 ? i : i-1), "Left wall");
            Check(Move(i,1,0,false) == (i % 3 == 2 ? i : i+1), "Right wall");
            Check(Move(i,0,-1,false) == (i < 3 ? i : i-3), "Top wall");
            Check(Move(i,0,1,false) == (i >= 6 ? i : i+3), "Bottom wall");
        }
        Check(Move(0,-1,0,true)==2 && Move(0,0,-1,true)==6 && Move(8,1,0,true)==6 && Move(8,0,1,true)==2, "Grid edges");
        Check(BossAnnouncement("<b>King of Bats</b>", "Bat", "My cave.") ==
            "Boss appears. King of Bats. My cave. Space to continue", "Boss title and quote before prompt");
        Check(BossAnnouncement("", "Bat", null) == "Boss appears. Bat. Space to continue", "Boss title fallback");
        Check(Enumerable.Range(0,3).All(i => OptionPosition(i,3,true) == ""), "Reward and perk positions omitted");
        Check(OptionPosition(3,3,true) == "Unavailable" && OptionPosition(1,3,false) == "2 of 3", "Restrictions and ordinary menu positions");
        Console.WriteLine("PASS. Board walls, wrapping, boss introductions and reward speech.");
        Check(Wrap(0,-1,4)==3 && Wrap(3,1,4)==0 && Wrap(0,1,0)==0,"Menu edges");
        Check(Clean("<color=red>Heal</color> 3 <sprite name=\"health\">")=="Heal 3 HP", "Rich text");
        Check(Clean("Gain 1 <sprite=8>, lose 2 <sprite=2>.")=="Gain 1 gold, lose 2 HP", "Numeric gold and heart sprites");
        Check(Clean("1<sprite index=0> and 2<sprite=4>")=="1 attack and 2 block", "Numbered combat icons");
        Check(Clean("<sprite=1> <u color=#009900><link=\"poison\"><color=#009900>Poison</color></link></u>")=="Poison", "Linked icons read once");
        Check(Clean("<sprite=14> <sprite=19> <sprite=17>")=="minion perk parry", "Other game icons");
        Check(Join(Reward("+1","gold"),Reward("-2","HP"))=="Gain 1 gold. Lose 2 HP", "Take card rewards");
        Check(Reward("+-1","HP")=="Lose 1 HP" && Reward("+0","gold")=="Gain 0 gold", "Signed discard resources");
        Check(Join("A","a","  ","B")=="A. B", "Deduplication");
        var lines = File.ReadAllLines("Art.tsv");
        Check(lines.Length == 450 && lines.Select(x=>x.Split('\t')[0]).Distinct().Count()==450, "Art keys");
        foreach(var line in lines)
        {
            var parts=line.Split('\t');
            var key=parts[0].Split('/');
            Check(Art(key[0],"assets/"+key[1]+".psd")==parts[1] && parts[1].Length>8, parts[0]);
        }
        Check(Art("items","unknown")==null,"Unknown illustration");
        Console.WriteLine("PASS. Grid, menus, text and 450 art lookups.");
        CheckChoices();
        CheckResults();
        CheckBoardCues();
        OutcomeTests.Run();
        if (args.Contains("--prism"))
        {
            for (int i=0; i<2; i++)
                using(var prism=new Prism(Path.GetFullPath(@"lib\prism.dll")))
                    Console.WriteLine("Prism initialization " + (i+1) + ", " + prism.Name);
        }
    }

    static void CheckKeywords()
    {
        var terms = new CardTerms();
        terms.Read("<u><link=\"mark\">Marked</link></u> enemy. Mark an unmarked enemy.");
        terms.Add("Marked");
        Check(terms.Ids.SequenceEqual(new[] { "mark" }), "Mark aliases deduplicated");
        var hana = new CardTerms();
        hana.Read("Swap your starting perk and #corrupt (2) enemies in the same row");
        Check(hana.Ids.SequenceEqual(new[] { "corruption" }) && Clean("#corrupt (2) enemies") == "corrupt (2) enemies",
            "Hana's Fury uses a lowercase unlinked token");
        var granting = new CardTerms();
        granting.Read("Add [<u><link=\"card:Frenzy\">Frenzy</link></u>] or #card(QuickShot)");
        Check(granting.Ids.SequenceEqual(new[] { "card:Frenzy", "card:QuickShot" }), "No nested terms or keywords from linked card names");
        var rifle = new CardTerms();
        const string effect = "Ranged. Deal 2 <sprite=12><u><link=\"piercing\">piercing</link></u> damage. Gain 1 <sprite=8>";
        rifle.Add("ranged");
        rifle.Read(effect);
        Check(rifle.Ids.SequenceEqual(new[] { "ranged", "piercing" }), "Only the rifle's own terms");
        Check(CardDetails("1 gold", "", "Ranged", "", "", false, effect) ==
            "1 gold. Ranged. Deal 2 piercing damage. Gain 1 gold", "One ranged label");
        Check(CardDetails("", "", "Ranged", "", "", false, "Ranged weapons cost 1 less").Contains("Ranged weapons"), "Preserve meaningful references");
        Check(CardDetails("", "", "Item", "", "", true, "<link=passive>Passive</link>: Heal 1") ==
            "Item. Passive: Heal 1", "One passive label");
        Check(Clean("Gain 1 <sprite=2> <u><link=\"exhaust\">Exhaust</link></u>") == "Gain 1 HP Exhaust", "Keep unrelated resource icons");
        Check(Clean("<sprite=5> <u><link=\"burn\">Burn</link></u>") == "Burn" && Clean("<sprite=5>") == "burn", "Burn label and icon");
        Check(FormatPreview("Pay {0} for {1}", new object[] { 2 }) == "Pay 2 for variable", "Contextual fallback keeps known values");
        var none = new CardTerms();
        none.Read("Unmarked. A sharp edge.");
        Check(!none.Ids.Any(), "No unrelated definitions or partial words");
        Console.WriteLine("PASS. Scoped keywords, referenced cards, Marked, rifle, passive and icon handling.");
    }

    static void CheckMenus()
    {
        foreach (string action in new[] { "Start quest", "Resume quest" })
        {
            var arrival = new ArrivalSpeech();
            Check(arrival.Home("") == "" && arrival.Home(action) ==
                "Main menu. " + action + ". Arrows to browse. Space to select", "Main menu opening");
            Check(arrival.Home(action) == "Main menu. " + action, "Menu returns skip the hint");
            for (int i = 0; i < 2; i++)
            {
                arrival.NewDungeon();
                Check(arrival.Board("") == "" && arrival.Board("Sword") == "Dungeon board. Sword", "Board ready");
                Check(arrival.Board("Potion") == "Potion", "Returning to the same board");
            }
        }
        Console.WriteLine("PASS. Start and Resume, one-time hints, board entry and returning from combat.");
        Check(MenuText.UseCost(3,2) == "3 gold to use. Not enough gold" &&
            MenuText.UseCost(3,3) == "3 gold to use" && MenuText.UseCost(5,null) == "5 gold to use", "Use cost");
        Check(MenuText.Explorer(Array.Empty<string>()) == "No options on" &&
            MenuText.Explorer(new[] { "Extra health", "More gold" }) == "2 on. Extra health. More gold", "Explorer summary");
        foreach (bool today in new[] { true, false })
        foreach (int n in new[] { 0, 1, 3, 100 })
        {
            int[] order = (today ? new[] {0,-1} : new[] {0}).Concat(Enumerable.Range(1,n)).ToArray();
            for (int i=0; i<order.Length; i++)
            foreach (int step in new[] { -1, 0, 1 })
                Check(MenuText.DailyMove(order[i],step,today,n) == order[Wrap(i,step,order.Length)], "Daily navigation");
        }
        Check(MenuText.DailyMove(-1,0,true,100) == -1 && MenuText.DailyMove(-1,0,false,2) == 0 &&
            MenuText.DailyMove(1,0,true,0) == 0, "Scores cannot shift focus onto Start");
        string info = MenuText.Daily("July 3","Test","Bruno","Gain 1 <sprite=8>", "", "Offline", false);
        Check(info.Contains("July 3. Test. Bruno. Gain 1 gold. Offline") && !info.Contains("Start"), "Past daily rules and offline notice");
        Check(MenuText.Score("2", "Example", "321", "12 minutes", true) == "Your score. Rank 2. Example. Score 321. Duration 12 minutes", "Leaderboard");
        Console.WriteLine("PASS. Companion prices, Explorer, daily rules, dates, leaderboard and focus stability.");
    }

    static void CheckSetup()
    {
        Check(SetupText.Mutation("Test", false, "Gain 3 <sprite=8>", "Greybeard only", "") ==
            "Test. Not selected. Gain 3 gold. Greybeard only", "Preview describes the highlighted mutation");
        Check(SetupText.Mutation("Test", true, "Gain 1 <sprite=2>", "", SetupText.BossOption(true,false,false)) ==
            "Test. Selected. Gain 1 HP. Boss dungeons only. Off", "Selected mutation and optional toggle");
        Check(SetupText.Changed("New","Old",false,"") == "New. Selected. Old deselected", "Single choice replacement");
        Check(SetupText.Changed("New","New",true,"").Contains("Already selected"), "Cannot turn off sole mutation");
        Check(SetupText.BossOption(false,true,false).Contains("always on"), "Boss Rush");
        Check(SetupText.BossOption(false,false,true).Contains("unavailable"), "Ignore hidden switch");
        Check(SetupText.BossOption(true,false,true).EndsWith(". On"), "Switch on");
        Check(SetupText.Access(false,true,"",false,"").Contains("Unavailable"), "Restricted hero");
        Check(SetupText.Access(true,false,"Bruno",false,"").Contains("level 3 with Bruno"), "Locked hero");
        Check(SetupText.Access(true,true,"",true,"9").Contains("Opens purchase"), "DLC disclosure");
        Check(SetupText.HeroDetails("Hero","mage","Available","Level 1","HP 10 of 10",2,"Example. Gain 1 <sprite=4>") ==
            "Hero. mage. Available. Level 1. HP 10 of 10. Attack 2. Starting perk. Example. Gain 1 block", "Starting perk and stats");
        Console.WriteLine("PASS. Mutation selection, boss options, eligibility, DLC and hero previews.");
    }

    static void CheckResults()
    {
        var score = new ScoreBreakdown();
        score.Add("<b>Enemies defeated</b>", "20");
        score.Add("Deck value", "20");
        score.Add("Leftover gems", "0");
        score.Add("Bonus", "1");
        score.Add("", " ");
        score.Add("Total", "41");
        const string expected = "Score breakdown. Enemies defeated. 20 points. Deck value. 20 points. Leftover gems. 0 points. Bonus. 1 point. Total. 41 points. Arrows review each row. Backspace to close";
        Check(score.Read() == expected, "One complete utterance, duplicate values preserved and close hint last");
        Check(score.Step(-1) == "Total. 41 points", "Reverse from beginning reads total");
        Check(score.Step(1) == "Enemies defeated. 20 points", "Row wrapping");
        Check(score.Step(1) == "Deck value. 20 points", "Next score component");
        Check(score.Read() == expected && score.Step(1) == "Enemies defeated. 20 points", "Repeat from first row");
        var board = new FinalBoard(5);
        board.SetKeywords(5, "Marked");
        Check(board.Keywords == "Marked", "Review copied keywords");
        for (int i = 0; i < 9; ++i) board.Set(i, "Tile " + i, "Details " + i, "Art " + i);
        Check(board.Focus == "Tile 5. Details 5. Row 2, column 3", "Final focus retains last dungeon position");
        string beforeWall = board.Focus;
        Check(board.FocusAt(Move(board.Cell,1,0,false)) == beforeWall && board.Cell == 5 && board.Art == "Art 5", "Final board wall");
        Check(board.FocusAt(Move(board.Cell,1,0,true)) == "Tile 3. Details 3. Row 2, column 1" && board.Art == "Art 3", "Review details and art");
        Check(board.Keywords == "No keywords on this card", "No stale definitions on review");
        Check(board.All.Contains("Row 3. Tile 6, Tile 7, Tile 8"), "Final board can be read after cleanup");
        Console.WriteLine("PASS. Score ordering, replay, row review and read-only final board.");
    }

    static void CheckBoardCues()
    {
        string durability = ActionFeed.DurabilityDetail(2, 3, true);
        string sword = CardDetails("2 gold", durability, "Attack", "3 damage", "", false, "Quick");
        Check(TileAt("Sword", sword, Coordinates(4)) ==
            "Sword. 2 gold. Durability 2 of 3. Attack. 3 damage. Quick. Row 2, column 2", "Price and durability before stats");
        Check(TileAt("Shield", CardDetails("5 gems", durability, "Armor", "", "Block 2", true, ""), null) ==
            "Shield. 5 gems. Durability 2 of 3. Armor. Block 2. Passive", "Shop gem price after name");
        Check(TileAt("Shield", CardDetails(null, durability, "Armor", "", "", false, ""), null) ==
            "Shield. Durability 2 of 3. Armor", "No cost on owned item");
        Check(TileAt("Bat", "Next, bite", Coordinates(4)) == "Bat. Next, bite. Row 2, column 2", "Enemy intent before location");
        Check(TileAt("Empty", "", Coordinates(2)) == "Empty. Row 1, column 3", "Empty position");
        Check(TileAt("Goblin", "Monster", Join("Target 1 of 3", Coordinates(3))) ==
            "Goblin. Monster. Target 1 of 3. Row 2, column 1", "Coordinates last when targeting");
        for (int i = 0; i < 9; i++)
        {
            Check(BoardCues.Crossed(i, Move(i,-1,0,true),-1,0) == (i % 3 == 0 ? Edge.Left : Edge.None), "Left wrap");
            Check(BoardCues.Crossed(i, Move(i,1,0,true),1,0) == (i % 3 == 2 ? Edge.Right : Edge.None), "Right wrap");
            Check(BoardCues.Crossed(i, Move(i,0,-1,true),0,-1) == (i < 3 ? Edge.Top : Edge.None), "Top wrap");
            Check(BoardCues.Crossed(i, Move(i,0,1,true),0,1) == (i >= 6 ? Edge.Bottom : Edge.None), "Bottom wrap");
        }
        Check(BoardCues.Crossed(0,2,1,0) == Edge.None && BoardCues.Crossed(2,2,1,0) == Edge.None &&
              BoardCues.Crossed(-1,0,1,0) == Edge.None, "No false cue for sparse, single or inventory targets");
        int noteBytes = 4 * BoardCues.NoteFrames, second = noteBytes + 4 * BoardCues.GapFrames;
        int pairs = 0;
        for (int from = 0; from < 9; from++)
        for (int to = 0; to < 9; to++)
        {
            bool wraps = BoardCues.Crossed(from,to,-1,0) != Edge.None || BoardCues.Crossed(from,to,1,0) != Edge.None ||
                BoardCues.Crossed(from,to,0,-1) != Edge.None || BoardCues.Crossed(from,to,0,1) != Edge.None;
            Check(BoardCues.OppositeEdges(from,to) == wraps, "Preload every legal edge transition");
            if (!wraps) continue;
            pairs++;
            var pcm = BoardCues.Pair(from,to);
            Check(pcm.Length == 4 * BoardCues.SampleRate * 110 / 1000, "110 ms stereo pair");
            CheckNote(pcm,0,from);
            CheckNote(pcm,second,to);
            for (int i = noteBytes; i < second; i++) Check(pcm[i] == 0, "Silent gap");
            var reverse = BoardCues.Pair(to,from);
            for (int i = 0; i < noteBytes; i++)
                Check(pcm[i] == reverse[second+i] && pcm[second+i] == reverse[i], "Reverse movement reverses notes");
        }
        Check(pairs == 32, "All 12 standard and 20 other edge pairs");
        Console.WriteLine("PASS. Card name, cost, durability, details, coordinates. 36 moves, 32 two-note cues, reversals, pitch, stereo position and fades.");
    }

    static void CheckNote(byte[] pcm, int offset, int cell)
    {
        int end = offset + 4 * BoardCues.NoteFrames;
        Check(BitConverter.ToInt32(pcm,offset)==0 && BitConverter.ToInt32(pcm,end-4)==0, "Silent endpoints");
        long left = 0, right = 0;
        int cycles = 0, previous = 0;
        for (int i = offset; i < end; i+=4)
        {
            int l = BitConverter.ToInt16(pcm,i), r = BitConverter.ToInt16(pcm,i+2);
            Check(Math.Abs(l)<=4600 && Math.Abs(r)<=4600,"Bounded amplitude");
            left += l*l;
            right += r*r;
            if (previous <= 0 && l+r > 0) cycles++;
            previous = l+r;
        }
        Check(left > 0 && right > 0, "Audible on either ear");
        Check(cell%3 == 0 ? left > right*36 : cell%3 == 2 ? right > left*36 : left == right, "Stereo column");
        int hz = new[] { 880, 990, 1100, 550, 620, 700, 294, 330, 370 }[cell];
        Check(Math.Abs(cycles - hz * 0.05) < 1.01, "Row pitch in mono");
    }

    static void CheckChoices()
    {
        var keys = new ChoiceInput();
        foreach (int key in new[] { 1, 2, 4 })
        {
            keys.Claim(key);
            Check(keys.Owns(key) && keys.Swallow(0, key), "Release belongs to opening action");
            Check(!keys.Swallow(0, key), "Native key restored");
            keys.Claim(key);
            Check(!keys.Swallow(key, 0) && !keys.Owns(key), "Recover missed release");
        }
        keys.Claim(3);
        Check(keys.Swallow(0, 1) && keys.Owns(2) && keys.Swallow(0, 2), "Overlapping keys");
        Check(!ChoiceInput.CanConfirm(-1, -1, 3, true), "Empty treasure preview");
        Check(!ChoiceInput.CanConfirm(0, 0, 3, false), "Draft still opening");
        Check(!ChoiceInput.CanConfirm(1, 0, 3, true), "Unannounced shop item");
        Check(!ChoiceInput.CanConfirm(2, 2, 2, true), "Prestige restriction");
        Check(ChoiceInput.CanConfirm(1, 1, 3, true), "Confirm current choice");
        var board = Enumerable.Range(0,9).Select(i => new object()).ToArray();
        var options = new[] { board[1], board[6], board[8] }.ToList();
        Check(ChoiceInput.Step(options, board[1], -1, true, out bool retained) == 2 && retained, "Sparse targets wrap");
        Check(ChoiceInput.Step(options, board[1], -1, false, out retained) == 0 && retained, "First target wall");
        Check(ChoiceInput.Step(options, board[8], 1, false, out retained) == 2 && retained, "Last target wall");
        Check(ChoiceInput.Step(options, board[1], 1, false, out retained) == 1 && retained, "Skip invalid tiles");
        options.Remove(board[6]);
        Check(ChoiceInput.Step(options, board[6], 0, false, out retained) == 0 && !retained, "Removed target requires new confirmation");
        options.RemoveAt(0);
        Check(ChoiceInput.Step(options, board[8], 1, false, out retained) == 0 && retained, "Sole valid target");
        options.Clear();
        Check(ChoiceInput.Step(options, board[8], 0, false, out retained) == -1 && !retained, "No valid targets");
        Console.WriteLine("PASS. Key handoff, choice confirmation, sparse and changing targets.");
    }
}
