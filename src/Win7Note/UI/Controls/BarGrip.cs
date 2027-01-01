using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Win7Note
{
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
}
