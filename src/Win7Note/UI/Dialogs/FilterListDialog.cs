using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Win7Note
{
    // Shared skeleton for the two search-and-pick dialogs (Ctrl+P quick open,
    // Ctrl+J jump-to-heading): themed header, framed search box, owner-drawn
    // results list and a muted hint footer, with identical keyboard behaviour
    // (Esc closes, arrows move, Enter accepts, double-click accepts).
    // Subclasses supply the item model, the filtering, the row painting and
    // the accept outcome — everything else lives here exactly once.
    public abstract class FilterListDialog : Form
    {
        protected readonly NotePalette palette;
        protected readonly TextBox searchBox;
        protected readonly ListBox list;
        protected readonly Font titleFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        protected readonly Font metaFont = new Font("Segoe UI", 8.5f);
        protected readonly List<object> rows = new List<object>();

        protected FilterListDialog(NotePalette palette, string windowTitle, string headerText,
            string footerText, Size clientSize, Size minimumSize, int itemHeight)
        {
            this.palette = palette ?? NotePalette.Create(false);

            Text = windowTitle;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            ShowInTaskbar = false;
            ClientSize = clientSize;
            MinimumSize = minimumSize;
            BackColor = this.palette.Panel;
            ForeColor = this.palette.Text;
            Font = new Font("Segoe UI", 9f);
            KeyPreview = true;

            var header = new Panel { Dock = DockStyle.Top, Height = 54, Padding = new Padding(12, 12, 12, 8), BackColor = this.palette.Panel };
            header.Controls.Add(new Label { Text = headerText, Font = new Font("Georgia", 16f), ForeColor = this.palette.Text, AutoSize = true, Location = new Point(14, 2) });

            var searchPanel = new Panel { Dock = DockStyle.Top, Height = 42, Padding = new Padding(12, 4, 12, 8), BackColor = this.palette.Panel };
            searchBox = new TextBox { Dock = DockStyle.Fill };
            Control searchFrame = UIHelpers.FrameInput(searchBox, this.palette, new Padding(8, 6, 6, 6));
            searchFrame.Dock = DockStyle.Fill;
            searchPanel.Controls.Add(searchFrame);

            list = new ListBox
            {
                Dock = DockStyle.Fill,
                IntegralHeight = false,
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = itemHeight,
                BackColor = this.palette.Editor,
                ForeColor = this.palette.Text
            };
            list.DrawItem += DrawItem;
            list.MouseDoubleClick += delegate { AcceptSelection(); };

            var footer = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 28,
                Padding = new Padding(12, 7, 12, 0),
                ForeColor = this.palette.Muted,
                BackColor = this.palette.Panel,
                Text = footerText
            };
            // Fill first, then the edge panels (last added sits outermost/top).
            Controls.Add(list);
            Controls.Add(footer);
            Controls.Add(searchPanel);
            Controls.Add(header);

            searchBox.TextChanged += delegate { RefreshRows(searchBox.Text); };
            searchBox.KeyDown += SearchKeyDown;
            list.KeyDown += SearchKeyDown;
            KeyDown += SearchKeyDown;
            Shown += delegate { searchBox.Focus(); };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { titleFont.Dispose(); metaFont.Dispose(); }
            base.Dispose(disposing);
        }

        // Subclasses rebuild `rows` from the query, then call ResetList().
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UIHelpers.ApplyTitleBarTheme(this, palette);
            UIHelpers.ApplyScrollbarTheme(this, palette);
        }

        protected abstract void RefreshRows(string query);

        // Subclasses read the chosen row and publish their result, then
        // DialogResult = OK; Close();
        protected abstract void AcceptSelection();

        // Paint one row; the selection chrome (fill + accent bar) is already done.
        protected abstract void DrawRow(DrawItemEventArgs e, object row, bool selected);

        protected void ResetList()
        {
            list.BeginUpdate();
            list.Items.Clear();
            foreach (object row in rows) list.Items.Add(row);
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

        void DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= rows.Count) return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (var brush = new SolidBrush(selected ? palette.Selected : palette.Editor))
                e.Graphics.FillRectangle(brush, e.Bounds);
            if (selected)
            {
                using (var pen = new Pen(palette.Accent, 2f))
                    e.Graphics.DrawLine(pen, e.Bounds.Left + 1, e.Bounds.Top + 4, e.Bounds.Left + 1, e.Bounds.Bottom - 5);
            }
            DrawRow(e, rows[e.Index], selected);
        }
    }
}