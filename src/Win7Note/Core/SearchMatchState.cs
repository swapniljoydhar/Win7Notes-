using System;
using System.Collections.Generic;

namespace Win7Note
{
    // Find/Replace match tracking: every match position in the current editor
    // text plus which one is selected. Pure index math — the window owns the
    // editor, the query box and the status label. Extracted from NoteWindow so
    // the navigation maths is unit-testable on its own.
    public sealed class SearchMatchState
    {
        readonly List<int> positions = new List<int>();
        int currentIndex = -1;

        public int Count { get { return positions.Count; } }
        public int CurrentIndex { get { return currentIndex; } }

        public void Clear()
        {
            positions.Clear();
            currentIndex = -1;
        }

        // Rescans the text from the start; resets the current selection index.
        public void Rebuild(string text, string query, bool matchCase)
        {
            positions.Clear();
            currentIndex = -1;
            if (string.IsNullOrEmpty(query) || string.IsNullOrEmpty(text)) return;
            StringComparison comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            int pos = 0;
            while ((pos = text.IndexOf(query, pos, comparison)) >= 0)
            {
                positions.Add(pos);
                pos += query.Length;
            }
        }

        public int PositionAt(int index)
        {
            return index >= 0 && index < positions.Count ? positions[index] : -1;
        }

        public int IndexOf(int position) { return positions.IndexOf(position); }

        public void SetCurrent(int index) { currentIndex = index; }

        // Wrapping navigation maths, extracted verbatim from NoteWindow:
        // when the list was just rebuilt, the first forward hit selects the
        // first match and the first backward hit selects the last one.
        public static int AdvanceMatchIndex(int current, int count, bool backwards, bool rebuilt)
        {
            if (count <= 0) return -1;
            if (rebuilt) current = backwards ? 0 : -1;
            return backwards ? (current - 1 + count) % count : (current + 1) % count;
        }
    }
}