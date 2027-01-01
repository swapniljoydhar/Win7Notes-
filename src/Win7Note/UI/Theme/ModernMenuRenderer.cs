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

        // Shared so StyleMenuItems does not allocate a Font on every theme change.
        public static readonly Font MenuFont = new Font("Segoe UI", 9.5f);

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
            Rectangle bounds = e.AffectedBounds;
            var rect = new Rectangle(bounds.X + 3, bounds.Y + 1,
                Math.Max(1, bounds.Width - 6), Math.Max(1, bounds.Height - 2));
            using (var path = Rounded(rect, 4f))
            using (var brush = new SolidBrush(fill))
                e.Graphics.FillPath(brush, path);
        }

        protected override void OnRenderButtonBackground(ToolStripButtonRenderEventArgs e)
        {
            if (!e.Button.Selected && !e.Button.Pressed) return; // flat panel shows through
            Color fill = e.Button.Pressed ? palette.Selected : palette.Hover;
            var rect = new Rectangle(e.Button.Bounds.X + 1, e.Button.Bounds.Y + 1,
                Math.Max(1, e.Button.Bounds.Width - 2), Math.Max(1, e.Button.Bounds.Height - 2));
            using (var path = Rounded(rect, 5f))
            using (var brush = new SolidBrush(fill))
                e.Graphics.FillPath(brush, path);
        }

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
