using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Win7Note
{
    // Avro-style floating launcher: a frameless Win 7 sticky note pinned to the desktop.
    // WS_EX_TOOLWINDOW + WS_EX_NOACTIVATE keep focus in whatever app is being typed in;
    // always-on-top is a per-bar toggle. The bar adopts the current theme palette.
    public sealed class FloatingBar : Form
    {
        public Action NewNoteClicked;
        public Action ToggleWindowClicked;
        public Action QuickOpenClicked;
        public Action MenuRequested;
        public Action HideBarClicked;
        public Action ThemeToggleClicked;
        public Action StickyClicked;
        public Action TopMostToggleClicked;
        public Action PositionCommitted;

        const int WS_EX_TOOLWINDOW = 0x00000080;
        const int WS_EX_NOACTIVATE = 0x08000000;
        const int WM_NCLBUTTONDOWN = 0xA1;
        const int HT_CAPTION = 0x2;

        readonly ToolTip tips = new ToolTip();
        readonly Timer positionSave;
        readonly float scale = 1f;
        BarCaption caption;
        BarIconButton newButton;
        BarIconButton pinButton;
        BarIconButton themeButton;
        BarIconButton menuButton;
        BarIconButton searchButton;
        BarIconButton stickyButton;
        BarIconButton closeButton;
        BarGrip grip;
        NotePalette palette;
        bool topMost = true;

        [DllImport("user32.dll")]
        static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hWnd, int message, IntPtr wParam, IntPtr lParam);

        int S(int value) { return (int)Math.Round(value * scale); }

        public FloatingBar()
        {
            Text = "Win7Note quick bar";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            using (Graphics probe = CreateGraphics()) scale = Math.Max(1f, probe.DpiX / 96f);
            Size = new Size(S(390), S(44));
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;

            grip = new BarGrip(palette) { Bounds = new Rectangle(S(8), 0, S(16), S(44)), Cursor = Cursors.SizeAll };
            grip.MouseDown += BarMouseDown;
            tips.SetToolTip(grip, "Drag to move");

            caption = new BarCaption(palette) { Bounds = new Rectangle(S(26), 0, S(116), S(44)), Cursor = Cursors.Hand };
            tips.SetToolTip(caption, "Show or hide the window — drag to move the bar");
            Point stateDown = Point.Empty;
            caption.MouseDown += delegate(object sender, MouseEventArgs e) { stateDown = e.Location; };
            caption.MouseMove += delegate(object sender, MouseEventArgs e)
            {
                if (stateDown.IsEmpty || e.Button != MouseButtons.Left) return;
                if (Math.Abs(e.X - stateDown.X) < 5 && Math.Abs(e.Y - stateDown.Y) < 5) return;
                stateDown = Point.Empty;
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HT_CAPTION, IntPtr.Zero);
                SnapToScreenEdges();
            };
            caption.MouseUp += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left && !stateDown.IsEmpty)
                {
                    stateDown = Point.Empty;
                    if (ToggleWindowClicked != null) ToggleWindowClicked();
                }
                else if (e.Button == MouseButtons.Right && MenuRequested != null) MenuRequested();
            };

            int buttonY = S(6);
            int buttonSize = S(32);
            newButton = MakeButton(BarIcon.Plus, "New note", delegate { if (NewNoteClicked != null) NewNoteClicked(); });
            pinButton = MakeButton(BarIcon.Pin, "Always on top: on (click to unpin)", delegate { if (TopMostToggleClicked != null) TopMostToggleClicked(); });
            themeButton = MakeButton(BarIcon.Theme, "Switch light / dark theme", delegate { if (ThemeToggleClicked != null) ThemeToggleClicked(); });
            searchButton = MakeButton(BarIcon.Search, "Quick open note (Ctrl+P)", delegate { if (QuickOpenClicked != null) QuickOpenClicked(); });
            stickyButton = MakeButton(BarIcon.Sticky, "New sticky note — pin it to your desktop", delegate { if (StickyClicked != null) StickyClicked(); });
            menuButton = MakeButton(BarIcon.Menu, "Menu (right-click the bar works too)", delegate { if (MenuRequested != null) MenuRequested(); });
            closeButton = MakeButton(BarIcon.Close, "Send bar to the system tray", delegate { if (HideBarClicked != null) HideBarClicked(); });

            BarIconButton[] buttons = { newButton, pinButton, themeButton, searchButton, stickyButton, menuButton, closeButton };
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].Bounds = new Rectangle(S(146) + i * S(34), buttonY, buttonSize, buttonSize);
                Controls.Add(buttons[i]);
            }
            Controls.Add(caption);
            Controls.Add(grip);
            MouseDown += BarMouseDown;

            positionSave = new Timer { Interval = 500 };
            positionSave.Tick += delegate
            {
                positionSave.Stop();
                if (PositionCommitted != null) PositionCommitted();
            };
            LocationChanged += delegate
            {
                if (Visible) { positionSave.Stop(); positionSave.Start(); }
            };

            using (GraphicsPath region = RoundedPath(new Rectangle(0, 0, Width, Height), S(12)))
                Region = new Region(region);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                // These field components are not in a components container, so the
                // base form dispose would never release the timer's native handle
                // or the tooltip window — and the bar is created/disposed per toggle.
                if (positionSave != null) positionSave.Dispose();
                tips.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                return parameters;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (palette == null) { base.OnPaintBackground(e); return; }
            // Flat panel fill — the old vertical Aero gradient is gone; the 1px
            // border drawn in OnPaint is the only separation from the desktop.
            using (var brush = new SolidBrush(palette.Panel))
                e.Graphics.FillRectangle(brush, ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (palette == null) { base.OnPaint(e); return; }
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = RoundedPath(new Rectangle(0, 0, Width - 1, Height - 1), S(12)))
            using (var pen = new Pen(palette.Border, 1f))
                g.DrawPath(pen, path);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible && IsHandleCreated && PositionCommitted != null)
            {
                positionSave.Stop();
                PositionCommitted();
            }
        }

        public void ApplyPalette(NotePalette value)
        {
            palette = value;
            BackColor = palette.Panel;
            // Propagate palette to child controls via IPaletteTarget
            foreach (Control c in Controls)
            {
                var target = c as IPaletteTarget;
                if (target != null) target.ApplyPalette(palette);
            }
            Invalidate();
        }

        public void SetTopMost(bool value)
        {
            TopMost = value;
            topMost = value;
            if (pinButton != null)
            {
                pinButton.Active = value;
                tips.SetToolTip(pinButton, value ? "Always on top: on (click to unpin)" : "Always on top: off (click to pin)");
            }
        }

        public void SetState(string title, bool dirty, string words)
        {
            if (caption == null) return;
            caption.SetState(title, dirty, words);
        }

        BarIconButton MakeButton(BarIcon icon, string tooltip, EventHandler action)
        {
            var button = new BarIconButton(icon, palette);
            button.Click += action;
            button.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Right && MenuRequested != null) MenuRequested();
            };
            tips.SetToolTip(button, tooltip);
            return button;
        }

        void BarMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HT_CAPTION, IntPtr.Zero);
                SnapToScreenEdges();
            }
            else if (e.Button == MouseButtons.Right && MenuRequested != null) MenuRequested();
        }

        // Snaps to working-area edges (not over the taskbar) and clamps inside the screen.
        void SnapToScreenEdges()
        {
            Rectangle area = Screen.FromControl(this).WorkingArea;
            int snap = S(32);
            int x = Left;
            int y = Top;
            if (Math.Abs(x - area.Left) <= snap) x = area.Left;
            else if (Math.Abs(area.Right - Right) <= snap) x = area.Right - Width;
            if (Math.Abs(y - area.Top) <= snap) y = area.Top;
            else if (Math.Abs(area.Bottom - Bottom) <= snap) y = area.Bottom - Height;
            x = Math.Max(area.Left, Math.Min(x, area.Right - Width));
            y = Math.Max(area.Top, Math.Min(y, area.Bottom - Height));
            SetBounds(x, y, Width, Height);
            if (PositionCommitted != null) PositionCommitted();
        }

        internal static GraphicsPath RoundedPath(Rectangle bounds, int radius)
        {
            int diameter = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
