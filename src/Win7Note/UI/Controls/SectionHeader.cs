using System;
using System.Drawing;
using System.Windows.Forms;

namespace Win7Note
{
    // Sidebar section header: small muted uppercase label with a hairline rule filling
    // the remaining width. Painted by hand so it follows the palette in both themes.
    public sealed class SectionHeader : Control, IPaletteTarget
    {
        NotePalette palette;

        public SectionHeader(NotePalette palette)
        {
            this.palette = palette;
            Height = 28;
            TabStop = false;
            Font = new Font("Segoe UI", 8f, FontStyle.Bold);
        }

        public void ApplyPalette(NotePalette value)
        {
            palette = value;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            NotePalette p = palette ?? NotePalette.Create(false);
            Graphics g = e.Graphics;
            using (var brush = new SolidBrush(p.Panel)) g.FillRectangle(brush, ClientRectangle);
            string text = (Text ?? "").ToUpperInvariant();
            if (text.Length > 0)
            {
                Size textSize = TextRenderer.MeasureText(g, text, Font);
                TextRenderer.DrawText(g, text, Font,
                    new Rectangle(12, (Height - textSize.Height) / 2, textSize.Width, textSize.Height),
                    p.Muted, TextFormatFlags.Left | TextFormatFlags.NoPrefix);
                using (var pen = new Pen(p.Border, 1f))
                    g.DrawLine(pen, 12 + textSize.Width + 10, Height / 2, Width - 10, Height / 2);
            }
            else
            {
                using (var pen = new Pen(p.Border, 1f))
                    g.DrawLine(pen, 12, Height / 2, Width - 10, Height / 2);
            }
        }
    }
}
