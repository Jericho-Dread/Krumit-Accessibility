using System;
using UnityEngine;
using static KrumitAccess.Words;

namespace KrumitAccess
{
    public sealed partial class Plugin
    {
        int dailyFocus, dailyCount;
        string dailyMessage, dailyDate;

        static string Message(DailyChallengeDialog d) =>
            d.Message.gameObject.activeInHierarchy ? d.Message.text : "";

        static string DailyStatus(DailyChallengeDialog d) => Join(Message(d),
            d.Scores.childCount > 0 ? "Leaderboard, " + d.Scores.childCount + " scores" :
            Message(d).Length == 0 ? "No scores" : "");

        static bool Today(DailyChallengeDialog d) => d.TimeRemaining.gameObject.activeSelf;
        static string DailyDetails(DailyChallengeDialog d)
        {
            string hero = "";
            try
            {
                int seed = DailyChallengeUtil.DateToSeed(Field<DateTime>(d, "_currentDate")) + DailyChallengeApiClient.SeedOverride;
                var heroes = DailyChallengeUtil.GetChallengeForSeed(seed).AvailableClasses;
                if (heroes.Length > 0) hero = RunSetup.HeroName(heroes[new System.Random(seed).Next(heroes.Length)]);
            }
            catch (Exception) { hero = "Hero unavailable"; }
            return MenuText.Daily(d.CurrentDate.text, d.Title.text, hero, d.Modifiers.text,
                Today(d) ? d.TimeRemaining.text : "", DailyStatus(d), Today(d));
        }

        void TrackDaily(DailyChallengeDialog d)
        {
            bool opening = announceAt > 0 || dailyDate != d.CurrentDate.text;
            if (!opening && dailyCount == d.Scores.childCount && dailyMessage == Message(d)) return;
            announceAt = 0;
            dailyDate = d.CurrentDate.text;
            dailyCount = d.Scores.childCount;
            dailyMessage = Message(d);
            if (opening)
            {
                dailyFocus = MenuText.Details;
                Say(Join("Daily challenge", DailyDetails(d)));
            }
            else
            {
                if (dailyFocus > dailyCount) dailyFocus = MenuText.Details;
                Say(DailyStatus(d), false);
            }
        }

        string DailyRead(DailyChallengeDialog d)
        {
            if (dailyFocus == MenuText.Start && Today(d)) return "Start today's challenge. Space to play";
            if (dailyFocus > 0 && dailyFocus <= d.Scores.childCount)
            {
                var row = d.Scores.GetChild(dailyFocus - 1).GetComponent<DailyScoreRow>();
                if (row)
                {
                    Menus.ScrollTo(row);
                    return MenuText.Score(row.Rank.text, row.Name.text, row.Score.text, row.Duration.text,
                        row.Name.color == Color.yellow);
                }
            }
            return DailyDetails(d);
        }

        void DailyTab(DailyChallengeDialog d)
        {
            if (d.Scores.childCount == 0) { Say(Join(DailyStatus(d), d.UpdateFrequencyText.text)); return; }
            dailyFocus = dailyFocus > 0 ? MenuText.Details : 1;
            Say(DailyRead(d));
        }

        void HandleDaily(DailyChallengeDialog d, bool confirm)
        {
            if (announceAt > 0 || dailyDate != d.CurrentDate.text) { TrackDaily(d); return; }
            if (DX != 0)
            {
                if (!Menus.Click(DX < 0 ? d.PreviousDateButton : d.NextDateButton))
                    Say(DX < 0 ? "No earlier date" : "No later date");
                else TrackDaily(d);
                return;
            }
            if (confirm && dailyFocus == MenuText.Start && Today(d))
            {
                var bar = Field<OkCancelBottomBar>(d, "_bottomBar");
                if (!bar || !Menus.Click(bar.OkButton)) Say("Start unavailable");
                return;
            }
            if (!confirm) dailyFocus = MenuText.DailyMove(dailyFocus, DY, Today(d), d.Scores.childCount);
            Say(DailyRead(d));
        }
    }
}
