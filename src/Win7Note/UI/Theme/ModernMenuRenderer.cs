using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Win7Note
{
    // Flat, Win11-style menu rendering: no gradients, no pressed borders — just a
    // softly rounded hover fill (and a slightly deeper one while pressed) drawn
    // over the palette's panel colour. Pairs with NoteColorTable, which already
    // flattens every gradient the stock renderer would paint.
    public sealed class ModernMenuRenderer : ToolStripProfessionalRenderer
    {
        readonly NotePalette palette;

        // Fonts are deliberately not shared from here: strip/control disposal may
        // dispose an assigned Font, so one static instance handed to every menu
        // would be disposed under the others. Callers create one Font per strip
        // lifetime and dispose it themselves (NoteWindow.ThemedMenuFont for the
        // long-lived strips, a fresh Font per sticky context menu).

        ModernMenuRenderer(NotePalette value) : base(new NoteColorTable(value))
        {
            palette = value;
        }

        public static ToolStripProfessionalRenderer Create(NotePalette palette)
        {
            return new ModernMenuRenderer(palette);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var item = e.Item as ToolStripMenuItem;
            if (item == null)
            {
                base.OnRenderMenuItemBackground(e);
                return;
            }
            Color fill = item.Pressed ? palette.Selected : (item.Selected ? palette.Hover : Color.Empty);
            if (fill == Color.Empty) return; // panel shows through
            Rectangle bounds = item.Bounds;
            var rect = new Rectangle(bounds.X + 3, bounds.Y + 1,
                Math.Max(1, bounds.Width - 6), Math.Max(1, bounds.Height - 2));
            using (var path = Rounded(rect, 4f))
            using (var brush = new SolidBrush(fill))
                e.Graphics.FillPath(brush, path);
        }

        // Toolbar buttons keep the stock background, flattened via NoteColorTable's
        // Button*Highlight entries (the net472 renderer has no button-background
        // event-args type to override cleanly).

        static GraphicsPath Rounded(Rectangle bounds, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2;
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
