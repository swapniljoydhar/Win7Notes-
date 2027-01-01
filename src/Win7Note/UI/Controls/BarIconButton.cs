using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Win7Note
{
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
                    case BarIcon.Search:
                        g.DrawEllipse(pen, 9, 9, 13, 13);
                        g.DrawLine(pen, 19, 19, 24, 24);
                        break;
                    case BarIcon.Sticky:
                        g.DrawRectangle(pen, 10, 8, 12, 15);
                        g.DrawLine(pen, 13.5f, 13, 18.5f, 13);
                        g.DrawLine(pen, 13.5f, 17, 18.5f, 17);
                        g.DrawLine(pen, 18, 23, 22, 19);
                        break;
                    case BarIcon.Close:
                        g.DrawLine(pen, 10, 10, 22, 22);
                        g.DrawLine(pen, 22, 10, 10, 22);
                        break;
                }
            }
        }
    }
}
