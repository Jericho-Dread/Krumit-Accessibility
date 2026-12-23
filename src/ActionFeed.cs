using System;
using System.Text;

namespace KrumitAccess
{
    // Combine only events from the same frame. Earlier hits stay reviewable even
    // when a navigation command cuts speech short. Keep no game objects here.
    internal sealed class ActionFeed
    {
        readonly string[] history = new string[32];
        readonly StringBuilder frame = new StringBuilder();
        int head, count, cursor;
        bool newEntry = true;
        public bool Interrupt { get; private set; }
        public bool Pending => frame.Length != 0;

        public void Begin(bool interrupt = true)
        {
            newEntry = true;
            Interrupt |= interrupt;
        }

        public void Add(string text)
        {
            text = Words.Clean(text);
            if (text.Length == 0) return;
            if (Pending) frame.Append(". ");
            frame.Append(text);
            if (newEntry || count == 0 || history[head].Length + text.Length > 1800)
            {
                head = (head + 1) % history.Length;
                count = Math.Min(count + 1, history.Length);
                history[head] = text;
                newEntry = false;
                cursor = 0;
            }
            else history[head] += ". " + text;
        }

        public string Flush()
        {
            var result = frame.ToString();
            frame.Clear();
            Interrupt = false;
            return result;
        }

        public string Review(int step)
        {
            if (count == 0) return "No actions yet";
            cursor = step == 0 ? 0 : Math.Max(0, Math.Min(count - 1, cursor + step));
            return history[(head + history.Length - cursor) % history.Length];
        }

        public void Clear()
        {
            Array.Clear(history, 0, history.Length);
            count = cursor = head = 0;
            newEntry = true;
            frame.Clear();
            Interrupt = false;
        }

        public static string Hit(string source, string target, int before, int after,
            int armorLost, bool blocked, string kind, bool inRound = false)
        {
            int damage = Math.Max(0, before - after);
            string attack = string.IsNullOrEmpty(source) ? target + (target == "You" ? " take" : " takes") :
                source + (source == "You" ? " hit " : " hits ") + (target == "You" ? "you" : target) + " for";
            if (damage == 0)
            {
                if (blocked) return (source == null ? "" : source == "You" ? "You attack. " : source + " attacks. ") +
                    target + (target == "You" ? " block" : " blocks");
                attack += " no damage";
            }
            else attack += " " + damage + (string.IsNullOrEmpty(kind) ? "" : " " + kind) + " damage";
            if (armorLost > 0) attack += ". Armor absorbed " + armorLost;
            if (after <= 0) return attack + ". " + (target == "You" ? "You fell" : target + " defeated");
            return inRound || damage == 0 ? attack : attack + ". " + (target == "You" ? "You have " : target + " has ") + after + " HP";
        }

        public static string Heal(string target, int before, int after, int maximum, bool inRound = false)
        {
            if (after == before) return target + (after == maximum ? " at full HP" : " gained no HP");
            return target + (after > before ? " recovered " : " lost ") + Math.Abs(after-before) + " HP" +
                (inRound ? "" : ". Now " + after + " of " + maximum);
        }

        public static string RoundHealth(int hp, string enemy, int enemyHp, string ally = null, int allyHp = 0,
            bool defeatAnnounced = false) =>
            Words.Join($"You, {Math.Max(0,hp)} HP", ally == null ? "" : allyHp > 0 ? $"{ally}, {allyHp} HP" :
                defeatAnnounced ? "" : ally + " defeated",
                $"{enemy}, {Math.Max(0,enemyHp)} HP");

        public static string Skulls(bool hero, string minion, string enemy) =>
            Words.Join(hero ? "Fatal to you" : "", minion == null ? "" : "Fatal to your " + minion,
                enemy == null ? "" : "Fatal to " + enemy);

        public static string DurabilityDetail(int left, int max, bool gear) =>
            max <= 0 || max >= 999 ? "" : left > 0 ? $"Durability {left} of {max}" : gear ? "Broken" : "Used up";

        public static string Durability(string name, int left, bool gear)
        {
            if (left <= 0) return name + (gear ? " broken" : " used up");
            return name + (gear ? " durability " + left : ", " + left + (left == 1 ? " use left" : " uses left"));
        }
    }
}
