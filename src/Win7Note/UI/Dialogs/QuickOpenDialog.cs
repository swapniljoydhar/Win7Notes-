using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Win7Note
{
    // Ctrl+P quick open: fuzzy-matches every note under the notebooks folder as you type.
    // Enter opens the selection; typing a new name and pressing Enter creates that note.
    // Scaffolding and keyboard behaviour come from FilterListDialog.
    public sealed class QuickOpenDialog : FilterListDialog
    {
        sealed class QuickItem
        {
            public FileFinderEntry Entry;
            public string CreateTitle;
        }

        readonly string notesRoot;

        public string SelectedPath;
        public string CreateTitle;

        public QuickOpenDialog(string notesRoot, NotePalette palette)
            : base(palette, "Quick Open", "Quick open",
                "Type to filter · ↑ ↓ to move · Enter opens (or creates a new note) · Esc closes",
                new Size(640, 460), new Size(460, 300), 38)
        {
            this.notesRoot = notesRoot;
            RefreshRows("");
        }

        protected override void RefreshRows(string query)
        {
            rows.Clear();
            string trimmed = (query ?? "").Trim();
            foreach (FileFinderEntry entry in FileFinder.Search(notesRoot, trimmed, 60))
                rows.Add(new QuickItem { Entry = entry });
            if (trimmed.Length > 0)
            {
                bool exact = false;
                foreach (QuickItem item in rows)
                    if (string.Equals(item.Entry.Title, trimmed, StringComparison.OrdinalIgnoreCase)) { exact = true; break; }
                if (!exact) rows.Add(new QuickItem { CreateTitle = trimmed });
            }
            ResetList();
        }

        protected override void AcceptSelection()
        {
            QuickItem item = list.SelectedItem as QuickItem;
            if (item == null && rows.Count > 0) item = rows[0] as QuickItem;
            if (item == null) return;
            if (item.Entry != null) SelectedPath = item.Entry.FullPath;
            else CreateTitle = item.CreateTitle;
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void DrawRow(DrawItemEventArgs e, object row, bool selected)
        {
            QuickItem item = row as QuickItem;
            if (item == null) return;
            if (item.Entry != null)
            {
                TextRenderer.DrawText(e.Graphics, item.Entry.Title, titleFont,
                    new Rectangle(e.Bounds.X + 12, e.Bounds.Y + 3, e.Bounds.Width - 20, 18),
                    palette.Text, TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(e.Graphics, item.Entry.RelativePath, metaFont,
                    new Rectangle(e.Bounds.X + 12, e.Bounds.Y + 21, e.Bounds.Width - 20, 15),
                    palette.Muted, TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
            else
            {
                TextRenderer.DrawText(e.Graphics, "+ Create new note  '" + item.CreateTitle + ".md'", titleFont,
                    new Rectangle(e.Bounds.X + 12, e.Bounds.Y + 10, e.Bounds.Width - 20, 18),
                    palette.Accent, TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }
    }
}