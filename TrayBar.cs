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
        public Action MenuRequested;
        public Action HideBarClicked;
        public Action ThemeToggleClicked;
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
            Size = new Size(S(356), S(44));
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;

            grip = new BarGrip(palette) { Bounds = new Rectangle(S(8), 0, S(16), S(44)), Cursor = Cursors.SizeAll };
            grip.MouseDown += BarMouseDown;
            tips.SetToolTip(grip, "Drag to move");

            caption = new BarCaption(palette) { Bounds = new Rectangle(S(26), 0, S(150), S(44)), Cursor = Cursors.Hand };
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
            menuButton = MakeButton(BarIcon.Menu, "Menu (right-click the bar works too)", delegate { if (MenuRequested != null) MenuRequested(); });
            closeButton = MakeButton(BarIcon.Close, "Send bar to the system tray", delegate { if (HideBarClicked != null) HideBarClicked(); });

            BarIconButton[] buttons = { newButton, pinButton, themeButton, menuButton, closeButton };
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].Bounds = new Rectangle(S(180) + i * S(34), buttonY, buttonSize, buttonSize);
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

            using (GraphicsPath region = RoundedPath(new Rectangle(0, 0, Width, Height), S(10)))
                Region = new Region(region);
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
            Rectangle bounds = new Rectangle(0, 0, ClientSize.Width, ClientSize.Height + 1);
            using (var brush = new LinearGradientBrush(bounds, Lighten(palette.Panel, 12), palette.Panel, LinearGradientMode.Vertical))
                e.Graphics.FillRectangle(brush, ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (palette == null) { base.OnPaint(e); return; }
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = RoundedPath(new Rectangle(0, 0, Width - 1, Height - 1), S(10)))
            using (var pen = new Pen(palette.Border, 1f))
                g.DrawPath(pen, path);
            // Inner top highlight: single hairline.
            using (var pen = new Pen(Color.FromArgb(60, 255, 255, 255), 1f))
                g.DrawLine(pen, S(11), 1, Width - S(12), 1);
        }

        static Color Lighten(Color c, int amount)
        {
            int r = Math.Min(255, c.R + amount);
            int g = Math.Min(255, c.G + amount);
            int b = Math.Min(255, c.B + amount);
            return Color.FromArgb(r, g, b);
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

        public void SetState(string title, bool dirty)
        {
            if (caption == null) return;
            caption.SetState(title, dirty);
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

    internal enum BarIcon { Plus, Pin, Theme, Menu, Close }

    // Drawn in a 32x32 logical box and scaled to the actual control, so one 1.5px stroke set
    // stays crisp at every DPI. No Unicode glyphs stand in for icons.
    internal sealed class BarIconButton : Control, IPaletteTarget
    {
        readonly BarIcon icon;
        NotePalette palette;
        bool hover;
        bool pressed;
        public bool Active;

        public BarIconButton(BarIcon icon, NotePalette palette)
        {
            this.icon = icon;
            this.palette = palette;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            TabStop = false;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = icon.ToString();
        }

        public void ApplyPalette(NotePalette value)
        {
            palette = value;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (palette == null) { base.OnPaint(e); return; }
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float s = Width / 32f;
            g.ScaleTransform(s, s);
            Color ink = palette.Dark ? Color.FromArgb(236, 231, 220) : Color.FromArgb(60, 48, 20);
            Color inkMuted = palette.Dark ? Color.FromArgb(163, 155, 139) : Color.FromArgb(128, 104, 48);
            Color hoverFill = palette.Dark ? Color.FromArgb(60, 55, 45) : Color.FromArgb(250, 230, 140);
            Color pressFill = palette.Dark ? Color.FromArgb(75, 68, 55) : Color.FromArgb(244, 214, 106);
            if (hover || pressed)
            {
                using (GraphicsPath path = FloatingBar.RoundedPath(new Rectangle(0, 0, 31, 31), 6))
                using (var brush = new SolidBrush(pressed ? pressFill : hoverFill))
                    g.FillPath(brush, path);
            }
            using (var pen = new Pen(ink, 1.5f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                switch (icon)
                {
                    case BarIcon.Plus:
                        g.DrawLine(pen, 16, 9, 16, 23);
                        g.DrawLine(pen, 9, 16, 23, 16);
                        break;
                    case BarIcon.Pin:
                        g.DrawLine(pen, 12, 8, 20, 8);
                        g.DrawLine(pen, 13.5f, 8, 14, 17);
                        g.DrawLine(pen, 18.5f, 8, 18, 17);
                        g.DrawLine(pen, 12, 17, 20, 17);
                        g.DrawLine(pen, 16, 17, 16, 24);
                        if (Active)
                        {
                            using (var brush = new SolidBrush(ink))
                                g.FillPolygon(brush, new[] { new PointF(13, 8.5f), new PointF(19, 8.5f), new PointF(18.4f, 16), new PointF(13.6f, 16) });
                        }
                        break;
                    case BarIcon.Theme:
                        using (var brush = new SolidBrush(ink))
                        using (GraphicsPath half = new GraphicsPath())
                        {
                            half.AddArc(8, 8, 16, 16, 90, 180);
                            half.CloseFigure();
                            g.FillPath(brush, half);
                        }
                        g.DrawEllipse(pen, 8, 8, 16, 16);
                        break;
                    case BarIcon.Menu:
                        g.DrawLine(pen, 9, 10, 23, 10);
                        g.DrawLine(pen, 9, 16, 23, 16);
                        g.DrawLine(pen, 9, 22, 23, 22);
                        break;
                    case BarIcon.Close:
                        g.DrawLine(pen, 10, 10, 22, 22);
                        g.DrawLine(pen, 22, 10, 10, 22);
                        break;
                }
            }
        }
    }

    internal sealed class BarGrip : Control, IPaletteTarget
    {
        NotePalette palette;
        public BarGrip(NotePalette palette)
        {
            this.palette = palette;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            TabStop = false;
        }

        public void ApplyPalette(NotePalette value)
        {
            palette = value;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (palette == null) { base.OnPaint(e); return; }
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color inkMuted = palette.Dark ? Color.FromArgb(163, 155, 139) : Color.FromArgb(128, 104, 48);
            using (var brush = new SolidBrush(Color.FromArgb(150, inkMuted)))
            {
                for (int row = 0; row < 3; row++)
                    for (int col = 0; col < 2; col++)
                        g.FillEllipse(brush, 3 + col * 5, Height / 2 - 8 + row * 6, 2.4f, 2.4f);
            }
        }
    }

    internal sealed class BarCaption : Control, IPaletteTarget
    {
        NotePalette palette;
        string title = "Win7Note";
        bool dirty;

        public BarCaption(NotePalette palette)
        {
            this.palette = palette;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            TabStop = false;
        }

        public void ApplyPalette(NotePalette value)
        {
            palette = value;
            Invalidate();
        }

        public void SetState(string value, bool isDirty)
        {
            string normalized = string.IsNullOrWhiteSpace(value) ? "Win7Note" : value;
            if (normalized == title && isDirty == dirty) return;
            title = normalized;
            dirty = isDirty;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (palette == null) { base.OnPaint(e); return; }
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color ink = palette.Dark ? Color.FromArgb(236, 231, 220) : Color.FromArgb(60, 48, 20);
            Rectangle textBounds = new Rectangle(4, 0, Width - 18, Height);
            TextRenderer.DrawText(g, title, Font, textBounds, ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (dirty)
            {
                using (var brush = new SolidBrush(Color.FromArgb(178, 102, 12)))
                    g.FillEllipse(brush, Width - 12, Height / 2 - 3, 6, 6);
            }
        }
    }

    // Persists the exe in HKCU ...\CurrentVersion\Run so the app boots silently into the tray.
    public static class StartupRegistrar
    {
        const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
        const string ValueName = "Win7Note";

        public static string CommandFor(string exePath)
        {
            return CommandFor(exePath, null);
        }

        public static string CommandFor(string exePath, string dataDirectory)
        {
            string command = "\"" + exePath + "\" --tray";
            if (!string.IsNullOrWhiteSpace(dataDirectory)) command += " --data-dir \"" + dataDirectory + "\"";
            return command;
        }

        public static bool IsEnabled()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, false))
                    return key != null && key.GetValue(ValueName) != null;
            }
            catch { return false; }
        }

        public static void Enable(string exePath)
        {
            Enable(exePath, null);
        }

        public static void Enable(string exePath, string dataDirectory)
        {
            using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
                key.SetValue(ValueName, CommandFor(exePath, dataDirectory));
        }

        public static bool Disable()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true))
                    if (key != null && key.GetValue(ValueName) != null) key.DeleteValue(ValueName);
                return true;
            }
            catch { return false; }
        }
    }
}