using KrumitAccess;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

internal static class OutcomeTests
{
    static void Expect(bool condition, string scenario)
    {
        if (!condition) throw new Exception("FAIL " + scenario);
    }

    public static void Run()
    {
        Expect(Speech.Pronounce("HP 8 of 10. +1 HP. 11hp. Max Hp. 0 HP") ==
            "hit points 8 of 10. +1 hit point. 11 hit points. Max hit points. 0 hit points", "Health pronunciation");
        Expect(Speech.Pronounce(Words.Clean("Lose 1 <sprite=2>. Gain 3 <sprite=2>")) ==
            "Lose 1 hit point. Gain 3 hit points", "Card and icon pronunciation");
        Expect(Speech.Pronounce("Touchpad. XP. H.P. PHP") == "Touchpad. XP. hit points. PHP", "Only health abbreviations");
        var feed = new ActionFeed();
        feed.Begin();
        feed.Add(ActionFeed.Hit("Goblin", "You", 9, 6, 0, false, "", true));
        Expect(feed.Flush() == "Goblin hits you for 3 damage", "Quick hit before totals");
        feed.Add(ActionFeed.Hit("You", "Goblin", 8, 5, 0, false, "", true));
        feed.Add(ActionFeed.Heal("You", 6, 7, 9, true));
        Expect(feed.Flush() == "You hit Goblin for 3 damage. You recovered 1 HP", "Actions omit intermediate HP totals");
        feed.Add(ActionFeed.RoundHealth(7, "Goblin", 5));
        Expect(feed.Flush()=="You, 7 HP. Goblin, 5 HP", "HP once at end of exchange");
        Expect(feed.Review(0)=="Goblin hits you for 3 damage. You hit Goblin for 3 damage. You recovered 1 HP. You, 7 HP. Goblin, 5 HP", "Complete exchange replay");
        Expect(ActionFeed.RoundHealth(8, "Goblin", 0, "Your Skeleton", 1)=="You, 8 HP. Your Skeleton, 1 HP. Goblin, 0 HP", "Minion and lethal outcome");
        Expect(ActionFeed.RoundHealth(8, "Goblin", 3, "Your Skeleton", 0, true) == "You, 8 HP. Goblin, 3 HP", "Do not repeat a defeated minion");
        Expect(ActionFeed.RoundHealth(5, "Bat", 2, "Your Wolf", 0) == "You, 5 HP. Your Wolf defeated. Bat, 2 HP", "Report otherwise silent minion defeat");
        Expect(ActionFeed.DurabilityDetail(0, 3, true) == "Broken" && ActionFeed.DurabilityDetail(-1, 4, false) == "Used up", "No empty durability readings");
        Expect(ActionFeed.DurabilityDetail(2, 3, true) == "Durability 2 of 3", "Usable equipment retains counts");
        Expect(ActionFeed.Skulls(true,null,"Bat")=="Fatal to you. Fatal to Bat", "Mutual fatal indicators");
        Expect(ActionFeed.Skulls(false,"Skeleton",null)=="Fatal to your Skeleton", "Minion is at risk");
        Expect(ActionFeed.Skulls(false,null,"Goblin")=="Fatal to Goblin", "Enemy only");
        Expect(ActionFeed.Skulls(false,null,null)=="", "No skull");
        Console.WriteLine("PASS. Attack order, health pronunciation, minion and simultaneous fatal warnings.");
        feed.Clear();
        feed.Begin();
        feed.Add(ActionFeed.Hit("Your Skeleton", "Goblin", 7, 4, 2, false, ""));
        Expect(feed.Interrupt && feed.Flush() == "Your Skeleton hits Goblin for 3 damage. Armor absorbed 2. Goblin has 4 HP", "Minion, armor and actual hit");
        feed.Add(ActionFeed.Hit("Goblin", "Your Skeleton", 1, 0, 0, false, ""));
        Expect(!feed.Interrupt && feed.Flush().Contains("Your Skeleton defeated"), "Minion defeat");
        Expect(feed.Review(0).Contains("absorbed 2") && feed.Review(0).Contains("defeated"), "Full exchange retained");
        feed.Begin();
        feed.Add("Used Potion");
        feed.Add(ActionFeed.Heal("You", 9, 10, 10));
        feed.Add(ActionFeed.Durability("Potion", 0, false));
        Expect(feed.Flush()=="Used Potion. You recovered 1 HP. Now 10 of 10. Potion used up", "Capped heal plus consumption in one frame");
        Expect(feed.Review(1).Contains("Goblin") && feed.Review(-1).Contains("Potion"), "History");
        Expect(ActionFeed.Hit("Goblin", "You", 5, 5, 0, true, "").EndsWith("You block"), "Full block");
        Expect(ActionFeed.Hit(null, "You", 3, 1, 0, false, "poison") == "You take 2 poison damage. You have 1 HP", "Poison");
        Expect(ActionFeed.Hit("You", "Goblin", 3, 0, 0, false, "").Contains("Goblin defeated"), "Lethal hit");
        Expect(ActionFeed.Durability("Sword", 0, true) == "Sword broken", "Weapon");
        Expect(ActionFeed.Durability("Zap", 1, false) == "Zap, 1 use left", "One charge");
        Expect(ActionFeed.Heal("You", 5, 5, 5) == "You at full HP", "Full health");
        for (int i=0; i<50; i++) { feed.Begin(); feed.Add("Hit " + i); feed.Flush(); }
        for (int i=0; i<50; i++) feed.Review(1);
        Expect(feed.Review(1)=="Hit 18" && feed.Review(0)=="Hit 49", "Bounded history");
        feed.Clear();
        Expect(!feed.Pending && feed.Review(0)=="No actions yet","New dungeon");
        Console.WriteLine("PASS. Combat, healing, item charges, same-frame grouping and bounded replay.");
        SlowReader();
    }

    sealed class TestVoice : IVoice
    {
        public readonly ManualResetEvent entered = new ManualResetEvent(false);
        public readonly ManualResetEvent unblock = new ManualResetEvent(false);
        public readonly ManualResetEvent received = new ManualResetEvent(false);
        public readonly ManualResetEvent closed = new ManualResetEvent(false);
        public readonly List<string> messages = new List<string>();
        public string Name => "Simulated";
        public void Stop() {}
        public void Say(string text, bool interrupt)
        {
            messages.Add(text);
            if (text == "first") { entered.Set(); unblock.WaitOne(5000); }
            if (text == "result") received.Set();
        }
        public void Dispose() { closed.Set(); }
    }

    static void SlowReader()
    {
        var slow = new TestVoice();
        using (var speech = new Speech(()=>slow, m=>{}))
        {
            speech.Say("first",true);
            Expect(slow.entered.WaitOne(2000),"Worker starts");
            var timer = Stopwatch.StartNew();
            for (int i=0; i<10000; i++) speech.Say("stale",true);
            speech.Say("current 1 HP",true);
            speech.Say("result",false);
            timer.Stop();
            slow.unblock.Set();
            Expect(timer.ElapsedMilliseconds < 1000, "Slow speech blocked producer");
            Expect(slow.received.WaitOne(2000),"Result reached worker");
            Expect(string.Join("/",slow.messages)=="first/current 1 hit point/result","Health expanded on output, obsolete announcements removed without losing result");
            Console.WriteLine("PASS. 10,002 submissions with simulated blocked output in " + timer.Elapsed.TotalMilliseconds.ToString("F2") + " ms.");
        }
        Expect(slow.closed.WaitOne(2000), "Dispose on worker");
    }
}
