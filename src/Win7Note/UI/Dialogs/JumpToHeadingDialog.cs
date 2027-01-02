using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Win7Note
{
    // Ctrl+J heading palette: fuzzy-jump to any heading in the current document.
    // Scaffolding and keyboard behaviour come from FilterListDialog.
    public sealed class JumpToHeadingDialog : FilterListDialog
    {
        sealed class Row
        {
            public TocEntry Entry;
            public int Index;
        }

        readonly List<TocEntry> entries;

        public int SelectedEntryIndex = -1;

        public JumpToHeadingDialog(List<TocEntry> entries, NotePalette palette)
            : base(palette, "Jump to Heading", "Jump to heading",
                "Type to filter · ↑ ↓ to move · Enter jumps · Esc closes",
                new Size(560, 420), new Size(420, 280), 30)
        {
            this.entries = entries ?? new List<TocEntry>();
            RefreshRows("");
        }

        protected override void RefreshRows(string query)
        {
            rows.Clear();
            string q = (query ?? "").Trim();
            for (int i = 0; i < entries.Count; i++)
            {
                TocEntry entry = entries[i];
                if (q.Length == 0 || FileFinder.Matches(q, entry.Title))
                    rows.Add(new Row { Entry = entry, Index = i });
            }
            if (q.Length > 0)
            {
                rows.Sort(delegate(object a, object b)
                {
                    Row ra = (Row)a;
                    Row rb = (Row)b;
                    int byScore = FileFinder.Score(q, rb.Entry.Title).CompareTo(FileFinder.Score(q, ra.Entry.Title));
                    return byScore != 0 ? byScore : ra.Index.CompareTo(rb.Index);
                });
            }
            ResetList();
        }

        protected override void AcceptSelection()
        {
            Row row = list.SelectedItem as Row;
            if (row == null && rows.Count > 0) row = rows[0] as Row;
            if (row == null) return;
            SelectedEntryIndex = row.Index;
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void DrawRow(DrawItemEventArgs e, object row, bool selected)
        {
            Row item = row as Row;
            if (item == null) return;
            TocEntry entry = item.Entry;
            int indent = 12 + Math.Max(1, entry.Level - 1) * 14;
            string level = entry.Level <= 1 ? "H1" : "H" + entry.Level;
            if (entry.Style == "part") level = "Part";
            else if (entry.Style == "chapter") level = "Ch.";
            TextRenderer.DrawText(e.Graphics, entry.Title, titleFont,
                new Rectangle(e.Bounds.X + indent, e.Bounds.Y + 2, e.Bounds.Width - indent - 70, 16),
                palette.Text, TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(e.Graphics, level, metaFont,
                new Rectangle(e.Bounds.X + indent, e.Bounds.Y + 18, e.Bounds.Width - indent - 70, 12),
                palette.Muted, TextFormatFlags.Left | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(e.Graphics, "#" + (item.Index + 1), metaFont,
                new Rectangle(e.Bounds.Right - 62, e.Bounds.Y + 9, 50, 14),
                palette.Muted, TextFormatFlags.Right | TextFormatFlags.NoPrefix);
        }
    }
}