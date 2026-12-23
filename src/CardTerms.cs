using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace KrumitAccess
{
    // Read only the card's own links. Do not look for more keywords in
    // a definition or inside the name of another card, such as Quick Shot.
    internal sealed class CardTerms
    {
        static readonly Regex link = new Regex(@"<link\s*=\s*[""']?([\w:-]+)[""']?\s*>.*?</link>|#card\((\w+)\)",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);
        static readonly Regex plain = new Regex(@"\b(mark(?:ed|s)?|frenzy|frenzied|ranged|blitz|piercing|passive|companions?|shots?|tag[- ]team|poison(?:ed)?|parry|block|thorns|draft|bleed|burn(?:ed|ing)?|freeze|frozen|stun(?:ned)?|exhaust|lifesteal|stealth|wound(?:ed)?|overheal|regeneration|depleted|overwhelmed|solitary|corrupt(?:ed|ion)?|blessings?|curses?|minions?|repent)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        readonly HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly List<string> ids = new List<string>();
        public IEnumerable<string> Ids => ids;

        public void Add(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            switch (id.ToLowerInvariant())
            {
                case "marked": case "marks": id = "mark"; break;
                case "frenzy": id = "card:Frenzy"; break;
                case "frenzybuff": id = "frenzied"; break;
                case "blitz": id = "quick"; break;
                case "tag-team": case "tag team": id = "tagteam"; break;
                case "shots": id = "shot"; break;
                case "companions": id = "companion"; break;
                case "minions": id = "minion"; break;
                case "blessings": id = "blessing"; break;
                case "curses": id = "curse"; break;
                case "burned": case "burning": id = "burn"; break;
                case "poisoned": id = "poison"; break;
                case "stunned": id = "stun"; break;
                case "frozen": id = "freeze"; break;
                case "wounded": id = "wound"; break;
                case "corrupt": case "corrupted": id = "corruption"; break;
                case "regenerate": id = "regeneration"; break;
            }
            if (seen.Add(id)) ids.Add(id);
        }

        public void Read(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;
            int start = 0;
            foreach (Match match in link.Matches(raw))
            {
                if (match.Index > start) ReadPlain(raw.Substring(start, match.Index - start));
                Add(match.Groups[1].Success ? match.Groups[1].Value : "card:" + match.Groups[2].Value);
                start = match.Index + match.Length;
            }
            if (start < raw.Length) ReadPlain(raw.Substring(start));
        }

        void ReadPlain(string text)
        {
            foreach (Match word in plain.Matches(Words.Clean(text))) Add(word.Value);
        }
    }
}
