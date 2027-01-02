using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Win7Note
{
    // WinForms' TabControl lets the native common control paint the strip background
    // (white even on dark themes), so the strip is a plain Panel drawn by hand.
    // The TabControl itself is kept only as invisible tab state.
    public sealed class NoteTabStrip : Panel
    {
        public readonly NoteWindow Owner;
        readonly ToolTip tips = new ToolTip();
        bool hoverPlus;
        int tooltipIndex = -1;
        public NotePalette Palette;

        int tabWidth = 170;
        int scrollOffset;
        int dragIndex = -1;
        int hoverIndex = -1;
        bool hoverClose;
        Point dragStart;
        public const int StripHeight = 32;

        public static int ComputeTabWidth(int count, int availableWidth)
        {
            if (count <= 0) return 170;
            int fit = availableWidth / count;
            if (fit >= 170) return 170;
            return Math.Max(84, fit);
        }

        public NoteTabStrip(NoteWindow owner)
        {
            Owner = owner;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            Height = StripHeight;
            Dock = DockStyle.Top;
        }

        Rectangle TabBounds(int index)
        {
            return new Rectangle(index * tabWidth - scrollOffset, 3, tabWidth, 29);
        }

        // The whole 20x20 corner is clickable, while the drawn X stays a crisp 9px glyph.
        static Rectangle CloseTabHit(Rectangle tabBounds)
        {
            return new Rectangle(tabBounds.Right - 27, tabBounds.Y + 4, 20, 20);
        }

        static Rectangle CloseTabGlyph(Rectangle tabBounds)
        {
            return new Rectangle(tabBounds.Right - 23, tabBounds.Y + 9, 10, 10);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) tips.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            NotePalette palette = Palette ?? NotePalette.Create(false);
            Graphics g = e.Graphics;
            using (var brush = new SolidBrush(palette.Panel)) g.FillRectangle(brush, ClientRectangle);
            var documents = Owner.DocumentsList;
            if (documents == null) return;
            using (var pen = new Pen(palette.Border, 1f)) g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
            tabWidth = ComputeTabWidth(documents.Count, ClientRectangle.Width);
            int maxScroll = Math.Max(0, documents.Count * tabWidth - ClientRectangle.Width);
            scrollOffset = Math.Max(0, Math.Min(scrollOffset, maxScroll));
            for (int i = 0; i < documents.Count; i++)
            {
                Rectangle bounds = TabBounds(i);
                if (bounds.Right <= 0 || bounds.Left >= Width) continue;
                bool selected = documents[i] == Owner.CurrentDocument;
                bool pinned = Owner.IsDocumentPinned(documents[i]);
                bool hovered = i == hoverIndex;
                // Flat tabs: the active tab merges into the editor surface (covering the
                // strip hairline) under a 2px accent top border; inactive tabs stay
                // transparent until hovered, when a soft rounded fill appears.
                if (selected)
                {
                    using (var brush = new SolidBrush(palette.Editor))
                        g.FillRectangle(brush, new Rectangle(bounds.X, bounds.Y, bounds.Width, Height - bounds.Y));
                    using (var pen = new Pen(palette.Accent, 2f))
                        g.DrawLine(pen, bounds.Left, bounds.Top + 1, bounds.Right - 1, bounds.Top + 1);
                }
                else if (hovered)
                {
                    using (var brush = new SolidBrush(palette.Hover))
                    using (var path = RoundedRectangle(new Rectangle(bounds.Left + 2, bounds.Top + 1, bounds.Width - 4, bounds.Height - 2), 6))
                        g.FillPath(brush, path);
                }
                else
                {
                    using (var pen = new Pen(palette.Border, 1f))
                        g.DrawLine(pen, bounds.Right - 1, bounds.Top + 8, bounds.Right - 1, bounds.Bottom - 2);
                }
                bool hasDot = documents[i].Dirty;
                int textLeft = bounds.X + (hasDot ? 19 : 10);
                if (hasDot)
                {
                    using (var brush = new SolidBrush(selected ? palette.Accent : palette.Muted))
                        g.FillEllipse(brush, bounds.X + 9, bounds.Y + (bounds.Height - 6) / 2, 6, 6);
                }
                TextRenderer.DrawText(g, documents[i].Title, Owner.Font,
                    new Rectangle(textLeft, bounds.Y + 2, bounds.Right - 30 - textLeft, bounds.Height - 4),
                    selected ? palette.Text : palette.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                if (pinned)
                {
                    Rectangle pin = new Rectangle(bounds.Right - 24, bounds.Y + 8, 13, 13);
                    using (var pen = new Pen(palette.Accent, 1.4f))
                    {
                        pen.StartCap = LineCap.Round;
                        pen.EndCap = LineCap.Round;
                        g.DrawLine(pen, pin.Left + 2, pin.Top + 2, pin.Right - 2, pin.Top + 2);
                        g.DrawLine(pen, pin.Left + 4, pin.Top + 2, pin.Left + 5, pin.Top + 8);
                        g.DrawLine(pen, pin.Right - 4, pin.Top + 2, pin.Right - 5, pin.Top + 8);
                        g.DrawLine(pen, pin.Left + 6, pin.Top + 8, pin.Right - 6, pin.Top + 8);
                        g.DrawLine(pen, pin.X + pin.Width / 2, pin.Top + 8, pin.X + pin.Width / 2, pin.Bottom);
                    }
                }
                else
                {
                    bool closeHot = hovered && hoverClose;
                    Rectangle close = CloseTabGlyph(bounds);
                    if (closeHot)
                    {
                        using (var brush = new SolidBrush(palette.Selected))
                        using (var path = RoundedRectangle(CloseTabHit(bounds), 5))
                            g.FillPath(brush, path);
                    }
                    using (var pen = new Pen(closeHot ? palette.Text : palette.Muted, 1.5f))
                    {
                        g.DrawLine(pen, close.Left, close.Top, close.Right, close.Bottom);
                        g.DrawLine(pen, close.Right, close.Top, close.Left, close.Bottom);
                    }
                }
            }
            Rectangle plus = PlusBounds();
            if (plus.Left < Width && plus.Right > 0)
            {
                if (hoverPlus)
                {
                    using (var brush = new SolidBrush(palette.Hover))
                    using (var path = RoundedRectangle(plus, 6))
                        g.FillPath(brush, path);
                }
                using (var pen = new Pen(hoverPlus ? palette.Text : palette.Muted, 1.5f))
                {
                    int cx = plus.X + plus.Width / 2;
                    int cy = plus.Y + plus.Height / 2;
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawLine(pen, cx - 5, cy, cx + 5, cy);
                    g.DrawLine(pen, cx, cy - 5, cx, cy + 5);
                }
            }
        }

        Rectangle PlusBounds()
        {
            var documents = Owner.DocumentsList;
            int count = documents == null ? 0 : documents.Count;
            return new Rectangle(count * tabWidth - scrollOffset + 8, 3, 26, 29);
        }

        static System.Drawing.Drawing2D.GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
        {
            int diameter = radius * 2;
            var path = new System.Drawing.Drawing2D.GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        void UpdateHover(Point location)
        {
            var documents = Owner.DocumentsList;
            int newIndex = -1;
            bool newClose = false;
            bool newPlus = PlusBounds().Contains(location);
            if (documents != null && !newPlus)
            {
                for (int i = 0; i < documents.Count; i++)
                {
                    Rectangle bounds = TabBounds(i);
                    if (!bounds.Contains(location)) continue;
                    newIndex = i;
                    newClose = !Owner.IsDocumentPinned(documents[i]) && CloseTabHit(bounds).Contains(location);
                    break;
                }
            }
            Cursor = (newClose || newPlus) ? Cursors.Hand : Cursors.Default;
            if (newIndex != hoverIndex || newClose != hoverClose || newPlus != hoverPlus)
            {
                hoverIndex = newIndex;
                hoverClose = newClose;
                hoverPlus = newPlus;
                Invalidate();
            }
            if (newIndex != tooltipIndex)
            {
                tooltipIndex = newIndex;
                tips.Hide(this);
                if (newIndex >= 0 && documents != null && newIndex < documents.Count)
                {
                    string title = documents[newIndex].Title;
                    Rectangle bounds = TabBounds(newIndex);
                    if (TextRenderer.MeasureText(title, Owner.Font).Width > bounds.Width - 34)
                    {
                        string tip = title;
                        if (!string.IsNullOrEmpty(documents[newIndex].FilePath)) tip += "\n" + documents[newIndex].FilePath;
                        tips.Show(tip, this, location.X + 14, location.Y + 22, 4000);
                    }
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            var documents = Owner.DocumentsList;
            if (documents == null) return;
            if (e.Button == MouseButtons.Left && PlusBounds().Contains(e.Location))
            {
                tips.Hide(this);
                Owner.NewScratchTab();
                return;
            }
            for (int i = 0; i < documents.Count; i++)
            {
                Rectangle bounds = TabBounds(i);
                if (!bounds.Contains(e.Location)) continue;
                if (e.Button == MouseButtons.Middle || (e.Button == MouseButtons.Left && CloseTabHit(bounds).Contains(e.Location)))
                {
                    if (!Owner.IsDocumentPinned(documents[i]))
                        Owner.CloseDocument(documents[i]);
                }
                else if (e.Button == MouseButtons.Left)
                {
                    dragIndex = i;
                    dragStart = e.Location;
                    Owner.SelectTab(i);
                }
                return;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            UpdateHover(e.Location);
            if (dragIndex < 0 || e.Button != MouseButtons.Left) return;
            if (Math.Abs(e.X - dragStart.X) < 6 && Math.Abs(e.Y - dragStart.Y) < 6) return;
            if (Owner.DocumentsList == null || Owner.DocumentsList.Count == 0) return;
            int target = Math.Max(0, Math.Min(Owner.DocumentsList.Count - 1, (e.X + scrollOffset) / Math.Max(1, tabWidth)));
            if (target != dragIndex)
            {
                Owner.ReorderTab(dragIndex, target);
                dragIndex = target;
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (Owner.DocumentsList == null) return;
            int maxScroll = Math.Max(0, Owner.DocumentsList.Count * tabWidth - ClientRectangle.Width);
            scrollOffset = Math.Max(0, Math.Min(maxScroll, scrollOffset - e.Delta / 2));
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            dragIndex = -1;
            UpdateHover(e.Location);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hoverIndex = -1;
            hoverClose = false;
            hoverPlus = false;
            tooltipIndex = -1;
            tips.Hide(this);
            Cursor = Cursors.Default;
            Invalidate();
            if ((Control.MouseButtons & MouseButtons.Left) == 0) dragIndex = -1;
        }

        public void EnsureSelectedVisible()
        {
            if (Owner.DocumentsList == null) return;
            int index = Owner.DocumentsList.IndexOf(Owner.CurrentDocument);
            if (index < 0) return;
            int left = index * tabWidth;
            if (left < scrollOffset) scrollOffset = left;
            else if (left + tabWidth > scrollOffset + ClientRectangle.Width)
                scrollOffset = left + tabWidth - ClientRectangle.Width;
            int maxScroll = Math.Max(0, Owner.DocumentsList.Count * tabWidth - ClientRectangle.Width);
            scrollOffset = Math.Max(0, Math.Min(scrollOffset, maxScroll));
            Invalidate();
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            var documents = Owner.DocumentsList;
            if (documents == null) return;
            for (int i = 0; i < documents.Count; i++)
                if (TabBounds(i).Contains(e.Location)) return;
            Owner.NewScratchTab();
        }
    }
}
