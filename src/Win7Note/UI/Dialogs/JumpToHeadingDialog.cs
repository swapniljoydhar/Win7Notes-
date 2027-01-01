using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Win7Note
{
    // Ctrl+J heading palette: fuzzy-jump to any heading in the current document.
    public sealed class JumpToHeadingDialog : Form
    {
        sealed class Row
        {
            public TocEntry Entry;
            public int Index;
        }

        readonly List<TocEntry> entries;
        readonly NotePalette palette;
        readonly TextBox searchBox;
        readonly ListBox list;
        readonly Font titleFont;
        readonly Font metaFont;
        readonly List<Row> rows = new List<Row>();

        public int SelectedEntryIndex = -1;

        public JumpToHeadingDialog(List<TocEntry> entries, NotePalette palette)
        {
            this.entries = entries ?? new List<TocEntry>();
            this.palette = palette ?? NotePalette.Create(false);
            titleFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            metaFont = new Font("Segoe UI", 8f);

            Text = "Jump to Heading";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            ShowInTaskbar = false;
            ClientSize = new Size(560, 420);
            MinimumSize = new Size(420, 280);
            BackColor = this.palette.Panel;
            ForeColor = this.palette.Text;
            Font = new Font("Segoe UI", 9f);
            KeyPreview = true;

            var header = new Panel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(12, 10, 12, 6), BackColor = this.palette.Panel };
            header.Controls.Add(new Label { Text = "Jump to heading", Font = new Font("Georgia", 16f), ForeColor = this.palette.Text, AutoSize = true, Location = new Point(14, 4) });
            Controls.Add(header);

            var searchPanel = new Panel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(12, 4, 12, 8), BackColor = this.palette.Panel };
            searchBox = new TextBox { Dock = DockStyle.Fill };
            searchPanel.Controls.Add(UIHelpers.FrameInput(searchBox, this.palette, new Padding(8, 6, 6, 6)));
            Controls.Add(searchPanel);

            list = new ListBox
            {
                Dock = DockStyle.Fill,
                IntegralHeight = false,
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 30,
                BackColor = this.palette.Editor,
                ForeColor = this.palette.Text
            };
            list.DrawItem += DrawItem;
            list.MouseDoubleClick += delegate { AcceptSelection(); };
            Controls.Add(list);

            var footer = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 28,
                Padding = new Padding(12, 7, 12, 0),
                ForeColor = this.palette.Muted,
                BackColor = this.palette.Panel,
                Text = "Type to filter · ↑ ↓ to move · Enter jumps · Esc closes"
            };
            Controls.Add(footer);

            searchBox.TextChanged += delegate { RefreshRows(searchBox.Text); };
            searchBox.KeyDown += SearchKeyDown;
            list.KeyDown += SearchKeyDown;
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); e.Handled = true; }
            };
            Shown += delegate { searchBox.Focus(); };
            RefreshRows("");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { titleFont.Dispose(); metaFont.Dispose(); }
            base.Dispose(disposing);
        }

        void RefreshRows(string query)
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
                rows.Sort(delegate(Row a, Row b)
                {
                    int byScore = FileFinder.Score(q, b.Entry.Title).CompareTo(FileFinder.Score(q, a.Entry.Title));
                    return byScore != 0 ? byScore : a.Index.CompareTo(b.Index);
                });
            }
            list.BeginUpdate();
            list.Items.Clear();
            foreach (Row row in rows) list.Items.Add(row);
            list.EndUpdate();
            if (list.Items.Count > 0) list.SelectedIndex = 0;
        }

        void SearchKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                e.Handled = true; e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Down)
            {
                if (list.Items.Count > 0) list.SelectedIndex = Math.Min(list.Items.Count - 1, list.SelectedIndex + 1);
                e.Handled = true; e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Up)
            {
                if (list.Items.Count > 0) list.SelectedIndex = Math.Max(0, list.SelectedIndex - 1);
                e.Handled = true; e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Enter)
            {
                AcceptSelection();
                e.Handled = true; e.SuppressKeyPress = true;
            }
        }

        void AcceptSelection()
        {
            Row row = list.SelectedItem as Row;
            if (row == null && rows.Count > 0) row = rows[0];
            if (row == null) return;
            SelectedEntryIndex = row.Index;
            DialogResult = DialogResult.OK;
            Close();
        }

        void DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= rows.Count) return;
            Row row = rows[e.Index];
            TocEntry entry = row.Entry;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (var brush = new SolidBrush(selected ? palette.Selected : palette.Editor))
                e.Graphics.FillRectangle(brush, e.Bounds);
            if (selected)
            {
                using (var pen = new Pen(palette.Accent, 2f))
                    e.Graphics.DrawLine(pen, e.Bounds.Left + 1, e.Bounds.Top + 4, e.Bounds.Left + 1, e.Bounds.Bottom - 5);
            }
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
            TextRenderer.DrawText(e.Graphics, "#" + (row.Index + 1), metaFont,
                new Rectangle(e.Bounds.Right - 62, e.Bounds.Y + 9, 50, 14),
                palette.Muted, TextFormatFlags.Right | TextFormatFlags.NoPrefix);
        }
    }
}
