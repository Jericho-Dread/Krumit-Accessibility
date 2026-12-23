using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace KrumitAccess
{
    internal static class Words
    {
        static readonly Dictionary<string,string> art = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        static Words()
        {
            using (var reader = new StreamReader(typeof(Words).Assembly.GetManifestResourceStream("Art.tsv")))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var parts = line.Split('\t');
                    if (parts.Length == 2) art[parts[0]] = parts[1];
                }
            }
        }

        // TextMeshPro indices used by StringResource.Colorizer and AttackDetail.
        static readonly Dictionary<string,string> icons = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase)
        {
            ["0"]="attack", ["1"]="poison", ["2"]="HP", ["3"]="quick", ["4"]="block", ["5"]="burn",
            ["6"]="corruption", ["7"]="disarm", ["8"]="gold", ["9"]="wound", ["10"]="no attack",
            ["12"]="piercing", ["13"]="lifesteal", ["14"]="minion", ["17"]="parry", ["19"]="perk",
            ["coin"]="gold", ["gold"]="gold", ["heart"]="HP", ["health"]="HP"
        };
        static readonly Regex sprite = new Regex(@"<sprite\b(?:\s+(?:name|index))?\s*=\s*['""]?([\w-]+)[^>]*>", RegexOptions.IgnoreCase);
        static readonly Regex iconBeforeLink = new Regex(@"<sprite=(\d+)>\s*(?=<u(?:\s[^>]*)?><link=[""']?([\w-]+))", RegexOptions.IgnoreCase);

        public static string Reward(string raw, string resource)
        {
            string text = Clean(raw).TrimStart('+').Replace('−','-');
            if (!int.TryParse(text, out int amount)) return Join(text, resource);
            return (amount < 0 ? "Lose " : "Gain ") + Math.Abs((long)amount) + " " + resource;
        }

        public static string Clean(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            // Hana's Fury uses lowercase #corrupt, which the game leaves unlinked.
            if (value.IndexOf("#corrupt", StringComparison.Ordinal) >= 0)
                value = Regex.Replace(value, @"#corrupt\b", "corrupt");
            if (value.IndexOf('<') < 0 && value.IndexOf('\n') < 0 && value.IndexOf('\r') < 0 &&
                value.IndexOf('&') < 0 && value.IndexOf('\u00a0') < 0 && value.IndexOf('\t') < 0 &&
                value.IndexOf("  ", StringComparison.Ordinal) < 0) return value.Trim(' ', '.');
            if (value.IndexOf("<sprite", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // Only discard a sprite when the link represents that same icon.
                value = iconBeforeLink.Replace(value, m => icons.TryGetValue(m.Groups[1].Value, out var word) &&
                    word.Equals(m.Groups[2].Value, StringComparison.OrdinalIgnoreCase) ? " " : m.Value);
                value = sprite.Replace(value, match => {
                    string token = match.Groups[1].Value;
                    return " " + (icons.TryGetValue(token, out var word) ? word :
                        int.TryParse(token, out _) ? "icon " + token : token.Replace('_',' ')) + " ";
                });
                value = Regex.Replace(value, @" +([,.!?])", "$1");
            }
            value = Regex.Replace(value, @"<br\s*/?>|\r?\n", ". ", RegexOptions.IgnoreCase);
            value = Regex.Replace(value, @"</?[a-z#][^>]*>", "", RegexOptions.IgnoreCase);
            return Regex.Replace(value.Replace("&amp;", "&").Replace("\u00a0"," "), @"\s+", " ").Trim(' ', '.');
        }

        public static string Label(string raw) =>
            Clean(Regex.Replace((raw ?? "").Replace("(Clone)", "").Replace("_"," "), @"(?<=[a-z])(?=[A-Z])", " "));

        public static string Join(params string[] parts) =>
            string.Join(". ", parts.Select(Clean).Where(x => x.Length != 0).Distinct(StringComparer.OrdinalIgnoreCase));

        public static string Art(string group, string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            string key = Path.GetFileNameWithoutExtension(id.Replace('\\','/'));
            return art.TryGetValue(group + "/" + key, out var description) ? description : null;
        }

        public static int Move(int index, int dx, int dy, bool wrap)
        {
            int row = index / 3 + dy, column = index % 3 + dx;
            if (!wrap && (row < 0 || row >= 3 || column < 0 || column >= 3)) return index;
            return ((row + 3) % 3) * 3 + (column + 3) % 3;
        }

        public static string BossAnnouncement(string title, string name, string quote) =>
            Join("Boss appears", Clean(title).Length == 0 ? name : title, quote, "Space to continue");

        public static string OptionPosition(int index, int total, bool reward) =>
            index >= total ? "Unavailable" : reward ? "" : $"{index+1} of {total}";

        public static string Coordinates(int index) => $"Row {index/3+1}, column {index%3+1}";

        public static string CardDetails(string cost, string durability, string type, string stats,
            string block, bool passive, string description)
        {
            string effect = Clean(description);
            // Only consume a standalone label. "Ranged weapons ..." is a rule.
            if (!string.IsNullOrEmpty(type) && effect.StartsWith(type + ".", StringComparison.OrdinalIgnoreCase))
                effect = effect.Substring(type.Length + 1).TrimStart();
            if (effect.StartsWith("Passive:", StringComparison.OrdinalIgnoreCase) ||
                effect.StartsWith("Passive.", StringComparison.OrdinalIgnoreCase)) passive = false;
            return Join(cost, durability, type, stats, block, passive ? "Passive" : "", effect);
        }

        public static string TileAt(string name, string details, string position) => Join(name, details, position);

        public static string FormatPreview(string text, object[] args)
        {
            if (text.IndexOf('{') < 0) return text;
            return Regex.Replace(text, @"\{(\d+)\}", m => {
                if (int.TryParse(m.Groups[1].Value, out int i) && args != null && i < args.Length)
                {
                    try { return args[i]?.ToString() ?? "variable"; }
                    catch (Exception) { }
                }
                return "variable";
            });
        }

        public static int Wrap(int index, int step, int count) => count < 1 ? 0 : (index + step + count) % count;
    }
}
