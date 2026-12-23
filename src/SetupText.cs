using static KrumitAccess.Words;

namespace KrumitAccess
{
    internal static class SetupText
    {
        public const string MutationHelp = "Choose one mutation. Space replaces the current choice. Choose your hero after Continue";
        public const string ExplorerHelp = "Choose any number of options. Space switches each one on or off";

        public static string Switch(string label, bool on) => Join(label, on ? "On" : "Off");

        public static string BossOption(bool supported, bool forced, bool checkedNow) =>
            supported ? Switch("Boss dungeons only", checkedNow) :
            forced ? "Boss dungeons only, always on" : "Boss dungeons only unavailable";

        public static string Mutation(string name, bool selected, string effect, string restriction, string boss) =>
            Join(name, selected ? "Selected" : "Not selected", effect, restriction, boss);

        public static string Changed(string name, string previous, bool same, string boss) =>
            Join(name, same ? "Already selected. Choose another mutation to replace it" : "Selected",
                !same && !string.IsNullOrEmpty(previous) ? previous + " deselected" : "", boss);

        public static string Access(bool allowed, bool unlocked, string prerequisite, bool needsDlc, string price) =>
            !allowed ? "Unavailable for this mutation" :
            !unlocked ? "Locked. Reach level 3 with " + prerequisite :
            needsDlc ? Join("DLC required", price, "Opens purchase") : "Available";

        public static string HeroDetails(string name, string role, string access, string level, string health,
            int attack, string perks) =>
            Join(name, role, access, level, health, "Attack " + attack, "Starting perk", perks);
    }
}
