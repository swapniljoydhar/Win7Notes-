using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Win7Note
{
    // 16x16 glyphs for the notebooks tree: a flat slate-blue folder and neutral
    // document pages, chosen to read on both the light and dark editor surfaces.
    public static class TreeIcons
    {
        public const int FolderClosed = 0;
        public const int FolderOpen = 1;
        public const int MarkdownFile = 2;
        public const int TextFile = 3;

        public static ImageList Create()
        {
            var images = new ImageList { ImageSize = new Size(16, 16), ColorDepth = ColorDepth.Depth32Bit };
            images.Images.Add(DrawFolder(false));
            images.Images.Add(DrawFolder(true));
            images.Images.Add(DrawDocument(Color.FromArgb(0, 95, 184)));
            images.Images.Add(DrawDocument(Color.FromArgb(120, 120, 120)));
            return images;
        }

        static Bitmap DrawFolder(bool open)
        {
            var bmp = new Bitmap(16, 16);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var outline = new Pen(Color.FromArgb(82, 100, 124), 1f);
                var backFill = new SolidBrush(Color.FromArgb(120, 138, 160));
                var frontFill = new SolidBrush(Color.FromArgb(150, 168, 192));
                // Back tab + body.
                using (var path = RoundedRect(new RectangleF(1, 3, 14, 10), 2))
                {
                    g.FillPath(backFill, path);
                    g.DrawPath(outline, path);
                }
                if (open)
                {
                    // Papers peeking out of the opened folder.
                    var paper = new SolidBrush(Color.FromArgb(244, 246, 248));
                    g.FillRectangle(paper, 3.5f, 2.2f, 9, 3.4f);
                    paper.Dispose();
                }
                using (var path = RoundedRect(open
                    ? new RectangleF(1, 6.5f, 14, 6.5f)
                    : new RectangleF(1, 5, 14, 8), 2))
                {
                    g.FillPath(frontFill, path);
                    g.DrawPath(outline, path);
                }
                outline.Dispose(); backFill.Dispose(); frontFill.Dispose();
            }
            return bmp;
        }

        static Bitmap DrawDocument(Color lineColor)
        {
            var bmp = new Bitmap(16, 16);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var page = new RectangleF(3, 1, 10, 14);
                using (var brush = new SolidBrush(Color.FromArgb(242, 242, 242)))
                    g.FillRectangle(brush, page);
                using (var pen = new Pen(Color.FromArgb(118, 118, 118), 1f))
                    g.DrawRectangle(pen, page.X, page.Y, page.Width, page.Height);
                // Folded top-right corner.
                var fold = new[] { new PointF(10, 1), new PointF(13, 4), new PointF(10, 4) };
                using (var brush = new SolidBrush(Color.FromArgb(208, 208, 208)))
                    g.FillPolygon(brush, fold);
                using (var pen = new Pen(Color.FromArgb(118, 118, 118), 1f))
                    g.DrawPolygon(pen, fold);
                // Text lines.
                using (var pen = new Pen(lineColor, 1.1f))
                {
                    g.DrawLine(pen, 5, 7, 11, 7);
                    g.DrawLine(pen, 5, 9.5f, 11, 9.5f);
                    g.DrawLine(pen, 5, 12, 9, 12);
                }
            }
            return bmp;
        }

        static GraphicsPath RoundedRect(RectangleF bounds, float radius)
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
