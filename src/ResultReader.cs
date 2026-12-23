using System.Collections.Generic;
using System.Linq;
using static KrumitAccess.Words;

namespace KrumitAccess
{
    internal sealed class ScoreBreakdown
    {
        readonly List<string> lines = new List<string>();
        int index = -1;

        public void Add(string label, string value)
        {
            label = Clean(label);
            value = Clean(value);
            if (label.Length == 0 && value.Length == 0) return;
            lines.Add(Join(label, value.Length == 0 ? "" : value + (value == "1" ? " point" : " points")));
        }

        public string Read()
        {
            index = -1;
            // One utterance. Keep identical point values paired with their labels.
            return Join("Score breakdown", string.Join(". ", lines), "Arrows review each row. Backspace to close");
        }

        public string Step(int direction)
        {
            if (lines.Count == 0) return Read();
            index = index < 0 ? (direction < 0 ? lines.Count-1 : 0) : Wrap(index, direction, lines.Count);
            return lines[index];
        }
    }

    // No references to Unity objects survive in this copy of the dungeon.
    internal sealed class FinalBoard
    {
        readonly string[] names = new string[9], details = new string[9], art = new string[9];
        readonly string[] keywords = new string[9];
        int cell;
        public FinalBoard(int start) { cell = start; }
        public void Set(int i, string name, string detail, string illustration)
        {
            names[i] = name;
            details[i] = detail;
            art[i] = illustration;
        }
        public int Cell => cell;
        public string Focus => TileAt(names[cell], details[cell], Coordinates(cell));
        public string Art => art[cell];
        public void SetKeywords(int index, string help) { keywords[index] = help; }
        public string Keywords => keywords[cell] ?? "No keywords on this card";
        public string All => Join(Enumerable.Range(0,3).Select(row => $"Row {row+1}. " +
            string.Join(", ", names.Skip(3*row).Take(3))).ToArray());
        public string FocusAt(int index)
        {
            cell = index;
            return Focus;
        }
    }
}
