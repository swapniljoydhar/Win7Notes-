using System;
using System.Drawing;
using System.Windows.Forms;

namespace Win7Note
{
    // Flat two-tone progress bar that follows the palette. The stock
    // ProgressBar ignores ForeColor and paints a bright system trough, which
    // reads as a white stripe in dark mode; this keeps the Writer's Zone bars
    // on the same accent/border language as the rest of the app.
    public sealed class ZoneBar : Control
    {
        NotePalette palette;
        int maximum = 100;
        int value;

        public ZoneBar(NotePalette palette)
        {
            this.palette = palette ?? NotePalette.Create(false);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            TabStop = false;
        }

        public int Maximum
        {
            get { return maximum; }
            set
            {
                maximum = Math.Max(1, value);
                if (this.value > maximum) this.value = maximum;
                Invalidate();
            }
        }

        public int Value
        {
            get { return value; }
            set
            {
                int next = Math.Max(0, Math.Min(maximum, value));
                if (this.value == next) return;
                this.value = next;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(palette.Editor);
            var track = new Rectangle(0, 0, Math.Max(1, Width), Math.Max(1, Height));
            using (var brush = new SolidBrush(palette.Border))
                g.FillRectangle(brush, track);
            if (value <= 0 || maximum <= 0) return;
            int fill = (int)Math.Round(track.Width * (double)value / maximum);
            if (fill <= 0) return;
            using (var brush = new SolidBrush(palette.Accent))
                g.FillRectangle(brush, new Rectangle(0, 0, Math.Min(track.Width, fill), track.Height));
        }
    }
}
