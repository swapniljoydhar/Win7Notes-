using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Win7Note
{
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
}
