using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Win7Note
{
    // A Win7-gadget-style sticky note: frameless, draggable by its title bar,
    // resizable by the corner grip, always-on-top (toggleable), optionally
    // ghosted. It sticks exactly where you leave it — position, size, text
    // and visibility persist across restarts. Unowned top-level window, so it
    // stays on the desktop even when the main window hides to the tray.
    public sealed class StickyNoteForm : Form, IPaletteTarget
    {
        readonly StickyNoteItem item;
        NotePalette palette;
        readonly Action<StickyNoteItem> persist;
        readonly Action<StickyNoteItem> openLinked;
        readonly Func<StickyNoteItem, bool> attachCurrent;
        readonly Action<StickyNoteItem> scheduleReminder;
        readonly Action<StickyNoteItem> deleteSticky;

        readonly Font titleFont = new Font("Segoe UI", 9f, FontStyle.Bold);
        readonly Font bodyFont = new Font("Segoe UI", 10f);
        readonly Font smallFont = new Font("Segoe UI", 8.5f);
        readonly Font glyphFont = new Font("Segoe UI Symbol", 9f);

        readonly Panel titlePanel;
        readonly Label titleLabel;
        readonly Label gripLabel;
        readonly TextBox body;
        readonly Label footerLabel;
        readonly Button pinButton, menuButton, closeButton;
        readonly Timer saveTimer;
        bool dragging, resizing;
        Point dragOffset, resizeCursorStart;
        Size resizeStartSize;

        // Set by the manager when the sticky is being deleted for real;
        // otherwise closing hides it back to the Sticky notes menu.
        public bool AllowClose { get; set; }

        public StickyNoteItem Item { get { return item; } }

        public StickyNoteForm(StickyNoteItem item, NotePalette palette,
            Action<StickyNoteItem> persist, Action<StickyNoteItem> openLinked,
            Func<StickyNoteItem, bool> attachCurrent, Action<StickyNoteItem> scheduleReminder,
            Action<StickyNoteItem> deleteSticky)
        {
            this.item = item ?? new StickyNoteItem();
            this.palette = palette ?? NotePalette.Create(false);
            this.persist = persist ?? delegate { };
            this.openLinked = openLinked ?? delegate { };
            this.attachCurrent = attachCurrent ?? delegate { return false; };
            this.scheduleReminder = scheduleReminder ?? delegate { };
            this.deleteSticky = deleteSticky ?? delegate { };

            Text = "Sticky note";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = this.item.AlwaysOnTop;
            Opacity = Math.Max(0.35, Math.Min(1.0, this.item.Opacity));
            ClientSize = new Size(Math.Max(170, this.item.Width), Math.Max(110, this.item.Height));
            BackColor = this.palette.Editor;
            ForeColor = this.palette.Text;
            Font = new Font("Segoe UI", 9f);

            titlePanel = new Panel
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Location = new Point(0, 0),
                Size = new Size(ClientSize.Width, 28),
                BackColor = this.palette.Panel
            };
            titlePanel.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var pen = new Pen(this.palette.Border, 1f))
                    e.Graphics.DrawLine(pen, 0, 27, titlePanel.Width, 27);
            };
            titlePanel.MouseDown += TitleMouseDown;
            titlePanel.MouseMove += TitleMouseMove;
            titlePanel.MouseUp += TitleMouseUp;
            Controls.Add(titlePanel);

            titleLabel = new Label
            {
                Text = "",
                Font = titleFont,
                ForeColor = this.palette.Text,
                AutoEllipsis = true,
                Location = new Point(8, 5),
                Size = new Size(Math.Max(60, ClientSize.Width - 92), 18)
            };
            titleLabel.MouseDown += TitleMouseDown;
            titleLabel.MouseMove += TitleMouseMove;
            titleLabel.MouseUp += TitleMouseUp;
            titlePanel.Controls.Add(titleLabel);

            pinButton = MakeTitleButton("●", ClientSize.Width - 74);
            pinButton.Click += delegate { ToggleTopMost(); };
            titlePanel.Controls.Add(pinButton);
            menuButton = MakeTitleButton("≡", ClientSize.Width - 50);
            menuButton.Click += delegate
            {
                ContextMenuStrip menu = BuildMenu();
                menu.Show(menuButton, new Point(0, menuButton.Height));
            };
            titlePanel.Controls.Add(menuButton);
            closeButton = MakeTitleButton("✕", ClientSize.Width - 26);
            closeButton.Click += delegate { HideSticky(); };
            titlePanel.Controls.Add(closeButton);
            RefreshPinGlyph();

            body = new TextBox
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                Location = new Point(8, 30),
                Size = new Size(Math.Max(40, ClientSize.Width - 16), Math.Max(40, ClientSize.Height - 50)),
                Multiline = true,
                AcceptsReturn = true,
                AcceptsTab = true,
                WordWrap = true,
                BorderStyle = BorderStyle.None,
                ScrollBars = ScrollBars.Vertical,
                BackColor = this.palette.Editor,
                ForeColor = this.palette.Text,
                Font = bodyFont,
                Text = this.item.Text ?? ""
            };
            body.TextChanged += delegate
            {
                this.item.Text = body.Text;
                this.item.Modified = StickyNoteItem.StampNow();
                UpdateFooter();
                RefreshTitle();
                saveTimer.Stop();
                saveTimer.Start();
            };
            // A text box that receives focus by activation selects everything;
            // typing then wipes the note. Keep the caret at the end instead.
            body.Enter += delegate
            {
                if (body.TextLength > 0 && body.SelectionStart == 0 && body.SelectionLength == body.TextLength)
                    body.Select(body.TextLength, 0);
            };
            Controls.Add(body);

            footerLabel = new Label
            {
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                Location = new Point(8, ClientSize.Height - 20),
                Size = new Size(Math.Max(60, ClientSize.Width - 30), 16),
                Font = smallFont,
                ForeColor = this.palette.Muted,
                AutoEllipsis = true,
                Text = ""
            };
            Controls.Add(footerLabel);

            gripLabel = new Label
            {
                Text = "◢",
                Font = smallFont,
                ForeColor = this.palette.Muted,
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
                Location = new Point(ClientSize.Width - 20, ClientSize.Height - 20),
                Size = new Size(18, 16),
                Cursor = Cursors.SizeNWSE,
                TextAlign = ContentAlignment.BottomRight
            };
            gripLabel.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                resizing = true;
                resizeCursorStart = Cursor.Position;
                resizeStartSize = Size;
            };
            gripLabel.MouseMove += delegate
            {
                if (!resizing) return;
                int w = Math.Max(170, resizeStartSize.Width + (Cursor.Position.X - resizeCursorStart.X));
                int h = Math.Max(110, resizeStartSize.Height + (Cursor.Position.Y - resizeCursorStart.Y));
                Size = new Size(w, h);
            };
            gripLabel.MouseUp += delegate
            {
                if (!resizing) return;
                resizing = false;
                SaveGeometry();
            };
            Controls.Add(gripLabel);

            saveTimer = new Timer { Interval = 800 };
            saveTimer.Tick += delegate { saveTimer.Stop(); persist(this.item); };

            Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var pen = new Pen(this.palette.Border, 1f))
                    e.Graphics.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            };

            ClampToScreen();
            RefreshTitle();
            UpdateFooter();
            Shown += delegate
            {
                if (body.TextLength > 0 && body.SelectionLength > 0)
                {
                    body.SelectionStart = body.TextLength;
                    body.SelectionLength = 0;
                }
            };
        }

        Button MakeTitleButton(string glyph, int x)
        {
            var button = new Button
            {
                Text = glyph,
                FlatStyle = FlatStyle.Flat,
                Font = glyphFont,
                Size = new Size(22, 22),
                Location = new Point(x, 3),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                TabStop = false
            };
            StyleTitleButton(button);
            return button;
        }

        void StyleTitleButton(Button button)
        {
            button.BackColor = palette.Panel;
            button.ForeColor = palette.Text;
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = palette.Hover;
            button.FlatAppearance.MouseDownBackColor = palette.Selected;
        }

        // Recolours every surface in place when the theme changes — the form (and
        // its window identity, focus and drag state) survives a theme switch.
        public void ApplyPalette(NotePalette value)
        {
            if (value == null) return;
            palette = value;
            BackColor = palette.Editor;
            ForeColor = palette.Text;
            titlePanel.BackColor = palette.Panel;
            titlePanel.Invalidate();
            titleLabel.ForeColor = palette.Text;
            StyleTitleButton(pinButton);
            StyleTitleButton(menuButton);
            StyleTitleButton(closeButton);
            RefreshPinGlyph();
            body.BackColor = palette.Editor;
            body.ForeColor = palette.Text;
            footerLabel.ForeColor = palette.Muted;
            gripLabel.ForeColor = palette.Muted;
            UIHelpers.ApplyScrollbarTheme(this, palette);
            Invalidate(true);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UIHelpers.ApplyScrollbarTheme(this, palette);
        }

        void ClampToScreen()
        {
            try
            {
                var area = Screen.FromPoint(new Point(Math.Max(0, item.X), Math.Max(0, item.Y))).WorkingArea;
                int x = item.X < 0 ? area.Left + 12 : Math.Max(area.Left, Math.Min(item.X, area.Right - Width));
                int y = item.Y < 0 ? area.Top + 60 : Math.Max(area.Top, Math.Min(item.Y, area.Bottom - Height));
                Location = new Point(x, y);
            }
            catch { Location = new Point(60, 60); }
        }

        void TitleMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            dragging = true;
            dragOffset = new Point(Cursor.Position.X - Left, Cursor.Position.Y - Top);
        }

        void TitleMouseMove(object sender, MouseEventArgs e)
        {
            if (!dragging) return;
            Location = new Point(Cursor.Position.X - dragOffset.X, Cursor.Position.Y - dragOffset.Y);
        }

        void TitleMouseUp(object sender, MouseEventArgs e)
        {
            if (!dragging) return;
            dragging = false;
            SaveGeometry();
        }

        void SaveGeometry()
        {
            item.X = Left;
            item.Y = Top;
            item.Width = ClientSize.Width;
            item.Height = ClientSize.Height;
            persist(item);
        }

        void ToggleTopMost()
        {
            item.AlwaysOnTop = !item.AlwaysOnTop;
            TopMost = item.AlwaysOnTop;
            RefreshPinGlyph();
            persist(item);
        }

        void RefreshPinGlyph()
        {
            pinButton.Text = item.AlwaysOnTop ? "●" : "○";
            pinButton.ForeColor = item.AlwaysOnTop ? palette.Accent : palette.Muted;
        }

        ContextMenuStrip BuildMenu()
        {
            var menu = new ContextMenuStrip();
            var openItem = new ToolStripMenuItem("Open linked note");
            openItem.Enabled = !string.IsNullOrEmpty(item.LinkedFile);
            openItem.Click += delegate { openLinked(item); };
            menu.Items.Add(openItem);
            var attachItem = new ToolStripMenuItem("Attach current note…");
            attachItem.Click += delegate
            {
                if (attachCurrent(item)) RefreshTitle();
            };
            menu.Items.Add(attachItem);
            menu.Items.Add(new ToolStripSeparator());
            var topItem = new ToolStripMenuItem("Always on top");
            topItem.CheckOnClick = false;
            topItem.Checked = item.AlwaysOnTop;
            topItem.Click += delegate { ToggleTopMost(); };
            menu.Items.Add(topItem);
            var ghostItem = new ToolStripMenuItem("Ghost mode (semi-transparent)");
            ghostItem.Checked = item.Opacity < 0.99;
            ghostItem.Click += delegate
            {
                item.Opacity = item.Opacity < 0.99 ? 1.0 : 0.65;
                Opacity = item.Opacity;
                persist(item);
            };
            menu.Items.Add(ghostItem);
            var scheduleItem = new ToolStripMenuItem("Schedule reminder…");
            scheduleItem.Click += delegate { scheduleReminder(item); };
            menu.Items.Add(scheduleItem);
            menu.Items.Add(new ToolStripSeparator());
            var deleteItem = new ToolStripMenuItem("Delete sticky");
            deleteItem.Click += delegate { deleteSticky(item); };
            menu.Items.Add(deleteItem);
            // The context menu follows the theme too (it used to render with
            // default system colours regardless of the active palette).
            menu.Renderer = ModernMenuRenderer.Create(palette);
            menu.BackColor = palette.Panel;
            menu.ForeColor = palette.Text;
            // Fresh font per menu, disposed with it below: a shared static font
            // could be disposed by this strip and then break every other menu.
            Font menuFont = new Font("Segoe UI", 9.5f);
            menu.Font = menuFont;
            foreach (ToolStripItem menuItem in menu.Items)
            {
                menuItem.BackColor = palette.Panel;
                menuItem.ForeColor = palette.Text;
                menuItem.Padding = new Padding(10, 4, 10, 4);
            }
            menu.Closed += delegate { menu.Dispose(); menuFont.Dispose(); };
            return menu;
        }

        public void RefreshTitle()
        {
            string title;
            if (!string.IsNullOrEmpty(item.LinkedFile))
            {
                string name = item.LinkedFile.Replace('/', Path.DirectorySeparatorChar);
                title = Path.GetFileNameWithoutExtension(name);
                if (string.IsNullOrWhiteSpace(title)) title = "Sticky note";
            }
            else
            {
                string first = item.FirstLine();
                title = first.Length == 0 ? "Sticky note" : first; // the label ellipsizes to the actual width
            }
            titleLabel.Text = title;
            Text = title;
            UpdateFooter();
        }

        void UpdateFooter()
        {
            int words = 0;
            try { words = WordCounter.Count(body.Text ?? ""); } catch { }
            string text = words.ToString("N0") + (words == 1 ? " word" : " words");
            if (!string.IsNullOrEmpty(item.LinkedFile))
            {
                string name = Path.GetFileNameWithoutExtension(item.LinkedFile.Replace('/', Path.DirectorySeparatorChar));
                if (!string.IsNullOrWhiteSpace(name)) text += " · " + name;
            }
            else
            {
                text += " · drag title bar to move";
            }
            footerLabel.Text = text;
        }

        public void FocusBody()
        {
            body.Focus();
            body.SelectionStart = body.TextLength;
            body.SelectionLength = 0;
        }

        void HideSticky()
        {
            item.Visible = false;
            persist(item);
            Hide();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!AllowClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideSticky();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                titleFont.Dispose();
                bodyFont.Dispose();
                smallFont.Dispose();
                glyphFont.Dispose();
                if (saveTimer != null) saveTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
