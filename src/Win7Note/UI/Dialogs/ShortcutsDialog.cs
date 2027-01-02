using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Win7Note
{
    // Keyboard shortcuts reference (F1) with live filtering, replacing the old
    // wall-of-text MessageBox. Gestures are drawn in the accent color.
    public sealed class ShortcutsDialog : Form
    {
        sealed class ShortcutEntry
        {
            public string Gesture;
            public string ActionText;
        }

        readonly NotePalette palette;
        readonly ListBox list;
        readonly TextBox filterBox;
        readonly Font gestureFont;
        readonly List<ShortcutEntry> entries = new List<ShortcutEntry>();
        readonly List<ShortcutEntry> visible = new List<ShortcutEntry>();

        public ShortcutsDialog(NotePalette palette)
        {
            this.palette = palette ?? NotePalette.Create(false);
            gestureFont = new Font("Segoe UI", 9f, FontStyle.Bold);
            BuildEntries();

            Text = "Keyboard Shortcuts";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            ShowInTaskbar = false;
            ClientSize = new Size(580, 560);
            MinimumSize = new Size(440, 380);
            BackColor = this.palette.Panel;
            ForeColor = this.palette.Text;
            Font = new Font("Segoe UI", 9f);
            KeyPreview = true;

            var header = new Panel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(18, 12, 18, 4), BackColor = this.palette.Panel };
            var title = new Label { Text = "Keyboard shortcuts", Font = new Font("Georgia", 16f), ForeColor = this.palette.Text, AutoSize = true, Location = new Point(16, 8) };
            var subtitle = new Label { Text = "Filter by action or key. Esc closes.", ForeColor = this.palette.Muted, AutoSize = true, Location = new Point(18, 38) };
            header.Controls.Add(title);
            header.Controls.Add(subtitle);
            Controls.Add(header);

            var filterPanel = new Panel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(16, 4, 16, 8), BackColor = this.palette.Panel };
            filterBox = new TextBox { Dock = DockStyle.Fill };
            var frame = UIHelpers.FrameInput(filterBox, this.palette, new Padding(8, 5, 6, 5));
            filterPanel.Controls.Add(frame);
            Controls.Add(filterPanel);

            list = new ListBox
            {
                Dock = DockStyle.Fill,
                IntegralHeight = false,
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 27,
                BackColor = this.palette.Editor,
                ForeColor = this.palette.Text
            };
            list.DrawItem += DrawItem;
            Controls.Add(list);

            var footer = new Label
            {
                Dock = DockStyle.Bottom, Height = 26, Padding = new Padding(16, 6, 16, 0),
                ForeColor = this.palette.Muted, BackColor = this.palette.Panel,
                Text = "Double-click a [[wiki link]] in the editor to follow or create it."
            };
            Controls.Add(footer);

            filterBox.TextChanged += delegate { RefreshList(filterBox.Text); };
            filterBox.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); e.Handled = true; e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Down && list.Items.Count > 0) { list.Focus(); e.Handled = true; }
            };
            list.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); e.Handled = true; }
            };
            Shown += delegate { filterBox.Focus(); };
            RefreshList("");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) gestureFont.Dispose();
            base.Dispose(disposing);
        }

        void BuildEntries()
        {
            Add("Ctrl+N", "New scratchpad");
            Add("Ctrl+O", "Open note");
            Add("Ctrl+P", "Quick open note by name (create if missing)");
            Add("Ctrl+S", "Save");
            Add("Ctrl+Shift+S", "Save as");
            Add("Ctrl+Shift+A", "Save all");
            Add("Ctrl+Shift+B", "Back up notebooks folder");
            Add("Ctrl+W", "Close tab");
            Add("Ctrl+Tab / Ctrl+Shift+Tab", "Next / previous tab");
            Add("Ctrl+J", "Jump to heading (fuzzy, in this document)");
            Add("Ctrl+Shift+C", "Calendar & routine schedule");
            Add("Ctrl+Shift+P", "Pin / unpin tab");
            Add("Ctrl+Shift+N", "New note in selected folder");
            Add("Ctrl+Z / Ctrl+Y", "Undo / redo");
            Add("Ctrl+X / C / V", "Cut / copy / paste");
            Add("Ctrl+A", "Select all");
            Add("Ctrl+F", "Find");
            Add("Ctrl+H", "Replace");
            Add("F3 / Shift+F3", "Next / previous match");
            Add("Ctrl+G", "Global search (sidebar)");
            Add("F7", "Spell check");
            Add("F9", "Document view (rendered) / back to editing");
            Add("Ctrl+T", "Tags editor");
            Add("Ctrl+B", "Toggle sidebar");
            Add("Ctrl+Shift+F", "Focus mode (hide sidebar)");
            Add("Ctrl+Shift+Z", "Zen mode (fullscreen)");
            Add("Ctrl+Shift+H", "Privacy blur");
            Add("H / Esc", "Leave privacy blur (H works when editor is unfocused)");
            Add("Ctrl++, Ctrl+-", "Increase / decrease font size");
            Add("Ctrl+0", "Reset font size");
            Add("Ctrl+," , "Settings");
            Add("F5", "Refresh notebooks");
            Add("F1", "This shortcuts reference");
            Add("Esc", "Close find panel / dialogs");
            Add("Ctrl+Alt+S", "New desktop sticky note");
            Add("Ctrl+Alt+C", "Copy chapter for Webnovel (Inkstone)");
            Add("Ctrl+Alt+P", "Copy chapter for Patreon (early access)");
            Add("Ctrl+Shift+I", "Insert image at cursor (or paste / drag-drop images)");
        }

        void Add(string gesture, string action)
        {
            entries.Add(new ShortcutEntry { Gesture = gesture, ActionText = action });
        }

        void RefreshList(string filter)
        {
            visible.Clear();
            string f = (filter ?? "").Trim();
            foreach (ShortcutEntry entry in entries)
            {
                if (f.Length == 0
                    || entry.ActionText.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0
                    || entry.Gesture.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0)
                    visible.Add(entry);
            }
            list.BeginUpdate();
            list.Items.Clear();
            foreach (ShortcutEntry entry in visible) list.Items.Add(entry);
            list.EndUpdate();
            if (list.Items.Count > 0) list.SelectedIndex = 0;
        }

        void DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= visible.Count) return;
            ShortcutEntry entry = visible[e.Index];
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (var brush = new SolidBrush(selected ? palette.Selected : palette.Editor))
                e.Graphics.FillRectangle(brush, e.Bounds);
            TextRenderer.DrawText(e.Graphics, entry.Gesture, gestureFont,
                new Rectangle(e.Bounds.X + 14, e.Bounds.Y, 190, e.Bounds.Height),
                palette.Accent, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(e.Graphics, entry.ActionText, Font,
                new Rectangle(e.Bounds.X + 214, e.Bounds.Y, e.Bounds.Width - 224, e.Bounds.Height),
                palette.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }
}
