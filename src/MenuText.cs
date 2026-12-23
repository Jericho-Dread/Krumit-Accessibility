using static KrumitAccess.Words;

namespace KrumitAccess
{
    internal sealed class ArrivalSpeech
    {
        bool visitedHome, visitedBoard;
        public void NewDungeon() => visitedBoard = false;

        public string Home(string option)
        {
            if (string.IsNullOrWhiteSpace(option)) return "";
            string hint = visitedHome ? "" : "Arrows to browse. Space to select";
            visitedHome = true;
            return Join("Main menu", option, hint);
        }

        public string Board(string tile)
        {
            if (string.IsNullOrWhiteSpace(tile)) return "";
            if (visitedBoard) return tile;
            visitedBoard = true;
            return Join("Dungeon board", tile);
        }
    }

    internal static class MenuText
    {
        public static string UseCost(int price, int? gold) =>
            Join(price + " gold to use", gold < price ? "Not enough gold" : "");

        public static string Explorer(string[] enabled) => enabled.Length == 0 ?
            "No options on" : Join(enabled.Length + " on", Join(enabled));

        // Stable positions even if the leaderboard arrives after the user moves.
        public const int Details = 0, Start = -1;
        public static int DailyMove(int focus, int step, bool today, int scores)
        {
            if (focus > scores || focus == Start && !today) return Details;
            int index = focus == Start ? 1 : today && focus > 0 ? focus + 1 : focus;
            index = Wrap(index, step, scores + (today ? 2 : 1));
            if (!today || index == 0) return index;
            return index == 1 ? Start : index - 1;
        }

        public static string Daily(string date, string title, string hero, string rules, string remaining,
            string status, bool today) => Join(date, title, hero, rules, remaining, status,
                today ? "Down for Start" : "Past challenge", "Left and right change date. Tab for scores. Backspace to return");

        public static string Score(string rank, string name, string score, string duration, bool mine) =>
            Join(mine ? "Your score" : "", rank == "?" ? "Unranked" : "Rank " + rank, name,
                "Score " + score, string.IsNullOrWhiteSpace(duration) ? "" : "Duration " + duration);
    }
}
