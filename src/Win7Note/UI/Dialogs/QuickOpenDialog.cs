using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Win7Note
{
    // Ctrl+P quick open: fuzzy-matches every note under the notebooks folder as you type.
    // Enter opens the selection; typing a new name and pressing Enter creates that note.
    public sealed class QuickOpenDialog : Form
    {
        sealed class QuickItem
        {
            public FileFinderEntry Entry;
            public string CreateTitle;
        }

        readonly string notesRoot;
        readonly NotePalette palette;
        readonly TextBox searchBox;
        readonly ListBox results;
        readonly Font titleFont;
        readonly Font pathFont;
        readonly List<QuickItem> items = new List<QuickItem>();

        public string SelectedPath;
        public string CreateTitle;

        public QuickOpenDialog(string notesRoot, NotePalette palette)
        {
            this.notesRoot = notesRoot;
            this.palette = palette ?? NotePalette.Create(false);
            titleFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            pathFont = new Font("Segoe UI", 8.5f);

            Text = "Quick Open";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            ShowInTaskbar = false;
            ClientSize = new Size(640, 460);
            MinimumSize = new Size(460, 300);
            BackColor = this.palette.Panel;
            ForeColor = this.palette.Text;
            Font = new Font("Segoe UI", 9f);
            KeyPreview = true;

            var header = new Panel { Dock = DockStyle.Top, Height = 54, Padding = new Padding(12, 12, 12, 8), BackColor = this.palette.Panel };
            var title = new Label { Text = "Quick open", Font = new Font("Georgia", 16f), ForeColor = this.palette.Text, AutoSize = true, Location = new Point(14, 2) };
            header.Controls.Add(title);
            Controls.Add(header);

            var searchPanel = new Panel { Dock = DockStyle.Top, Height = 42, Padding = new Padding(12, 4, 12, 8), BackColor = this.palette.Panel };
            searchBox = new TextBox { Dock = DockStyle.Fill };
            searchPanel.Controls.Add(UIHelpers.FrameInput(searchBox, this.palette, new Padding(8, 6, 6, 6)));
            Controls.Add(searchPanel);

            results = new ListBox
            {
                Dock = DockStyle.Fill,
                IntegralHeight = false,
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 38,
                BackColor = this.palette.Editor,
                ForeColor = this.palette.Text
            };
            results.DrawItem += DrawItem;
            results.MouseDoubleClick += delegate { AcceptSelection(); };
            Controls.Add(results);

            var footer = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 28,
                Padding = new Padding(12, 7, 12, 0),
                ForeColor = this.palette.Muted,
                BackColor = this.palette.Panel,
                Text = "Type to filter · ↑ ↓ to move · Enter opens (or creates a new note) · Esc closes"
            };
            Controls.Add(footer);

            searchBox.TextChanged += delegate { RefreshResults(searchBox.Text); };
            searchBox.KeyDown += SearchKeyDown;
            results.KeyDown += SearchKeyDown;
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); e.Handled = true; }
            };
            Shown += delegate { searchBox.Focus(); };
            RefreshResults("");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { titleFont.Dispose(); pathFont.Dispose(); }
            base.Dispose(disposing);
        }

        void RefreshResults(string query)
        {
            items.Clear();
            string trimmed = (query ?? "").Trim();
            foreach (FileFinderEntry entry in FileFinder.Search(notesRoot, trimmed, 60))
                items.Add(new QuickItem { Entry = entry });
            if (trimmed.Length > 0)
            {
                bool exact = false;
                foreach (QuickItem item in items)
                    if (string.Equals(item.Entry.Title, trimmed, StringComparison.OrdinalIgnoreCase)) { exact = true; break; }
                if (!exact) items.Add(new QuickItem { CreateTitle = trimmed });
            }
            results.BeginUpdate();
            results.Items.Clear();
            foreach (QuickItem item in items) results.Items.Add(item);
            results.EndUpdate();
            if (results.Items.Count > 0) results.SelectedIndex = 0;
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
                if (results.Items.Count > 0) results.SelectedIndex = Math.Min(results.Items.Count - 1, results.SelectedIndex + 1);
                e.Handled = true; e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Up)
            {
                if (results.Items.Count > 0) results.SelectedIndex = Math.Max(0, results.SelectedIndex - 1);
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
            QuickItem item = results.SelectedItem as QuickItem;
            if (item == null && items.Count > 0) item = items[0];
            if (item == null) return;
            if (item.Entry != null) SelectedPath = item.Entry.FullPath;
            else CreateTitle = item.CreateTitle;
            DialogResult = DialogResult.OK;
            Close();
        }

        void DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= items.Count) return;
            QuickItem item = items[e.Index];
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (var brush = new SolidBrush(selected ? palette.Selected : palette.Editor))
                e.Graphics.FillRectangle(brush, e.Bounds);
            if (selected)
            {
                using (var pen = new Pen(palette.Accent, 2f))
                    e.Graphics.DrawLine(pen, e.Bounds.Left + 1, e.Bounds.Top + 4, e.Bounds.Left + 1, e.Bounds.Bottom - 5);
            }
            if (item.Entry != null)
            {
                TextRenderer.DrawText(e.Graphics, item.Entry.Title, titleFont,
                    new Rectangle(e.Bounds.X + 12, e.Bounds.Y + 3, e.Bounds.Width - 20, 18),
                    palette.Text, TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(e.Graphics, item.Entry.RelativePath, pathFont,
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
