using System;
using System.Drawing;
using System.Windows.Forms;

namespace Win7Note
{
    public sealed class NotePalette
    {
        public bool Dark;
        public Color Window;
        public Color Panel;
        public Color Editor;
        public Color Text;
        public Color Muted;
        public Color Accent;
        public Color Border;
        public Color Hover;
        public Color Selected;

        // One warm neutral ramp (cream paper and warm stone in light; warm ink in dark)
        // with a single amber accent. Nothing else carries hue.
        public static NotePalette Create(bool dark)
        {
            return dark ? new NotePalette
            {
                Dark = true,
                Window = Color.FromArgb(25, 24, 23),
                Panel = Color.FromArgb(33, 31, 28),
                Editor = Color.FromArgb(40, 37, 33),
                Text = Color.FromArgb(236, 231, 220),
                Muted = Color.FromArgb(163, 155, 139),
                Accent = Color.FromArgb(224, 165, 78),
                Border = Color.FromArgb(59, 54, 47),
                Hover = Color.FromArgb(48, 44, 39),
                Selected = Color.FromArgb(66, 56, 42)
            } : new NotePalette
            {
                Dark = false,
                Window = Color.FromArgb(232, 227, 215),
                Panel = Color.FromArgb(242, 238, 228),
                Editor = Color.FromArgb(252, 250, 244),
                Text = Color.FromArgb(43, 39, 35),
                Muted = Color.FromArgb(110, 102, 90),
                Accent = Color.FromArgb(154, 90, 16),
                Border = Color.FromArgb(214, 206, 189),
                Hover = Color.FromArgb(234, 228, 213),
                Selected = Color.FromArgb(237, 225, 198)
            };
        }

        public void StyleControls(Control root)
        {
            root.BackColor = Panel;
            root.ForeColor = Text;
            foreach (Control control in root.Controls)
            {
                if (control is TextBox || control is ListBox)
                {
                    control.BackColor = Editor;
                    control.ForeColor = Text;
                    if (control is TextBox) ((TextBox)control).BorderStyle = BorderStyle.FixedSingle;
                }
                else if (control is Button)
                {
                    var button = (Button)control;
                    button.BackColor = Panel;
                    button.ForeColor = Text;
                    button.FlatStyle = FlatStyle.Flat;
                    button.FlatAppearance.BorderColor = Border;
                    button.FlatAppearance.MouseOverBackColor = Hover;
                    button.FlatAppearance.MouseDownBackColor = Selected;
                }
                else if (control is CheckBox)
                {
                    var check = (CheckBox)control;
                    check.BackColor = Panel;
                    check.ForeColor = Text;
                    check.FlatStyle = FlatStyle.Flat;
                }
                else if (object.Equals(control.Tag, "input-frame") && control is Panel)
                {
                    // A one-pixel themed frame around a borderless TextBox.
                    control.BackColor = Border;
                    control.ForeColor = Text;
                }
                else
                {
                    control.BackColor = Panel;
                    control.ForeColor = control is Label ? Muted : Text;
                }
                if (control.HasChildren) StyleControls(control);
            }
        }
    }

    // WinForms' TabControl lets the native common control paint the strip background
    // (white even on dark themes), so the strip is a plain Panel drawn by hand.
    // The TabControl itself is kept only as invisible tab state.
    public sealed class NoteTabStrip : Panel
    {
        public readonly NoteWindow Owner;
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
                Color fill = selected ? palette.Editor : (hovered ? palette.Hover : palette.Panel);
                using (var brush = new SolidBrush(fill)) g.FillRectangle(brush, bounds);
                if (selected)
                {
                    using (var pen = new Pen(palette.Accent, 2f))
                        g.DrawLine(pen, bounds.Left + 1, bounds.Top + 1, bounds.Right - 2, bounds.Top + 1);
                    using (var pen = new Pen(palette.Border, 1f))
                    {
                        g.DrawLine(pen, bounds.Left, bounds.Top + 2, bounds.Left, bounds.Bottom);
                        g.DrawLine(pen, bounds.Right - 1, bounds.Top + 2, bounds.Right - 1, bounds.Bottom);
                    }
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
                if (!pinned)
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
            if (documents != null)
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
            Cursor = newClose ? Cursors.Hand : Cursors.Default;
            if (newIndex != hoverIndex || newClose != hoverClose)
            {
                hoverIndex = newIndex;
                hoverClose = newClose;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            var documents = Owner.DocumentsList;
            if (documents == null) return;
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

    public sealed class NoteColorTable : ProfessionalColorTable
    {
        readonly NotePalette palette;
        public NoteColorTable(NotePalette palette) { this.palette = palette; }

        public override Color MenuStripGradientBegin { get { return palette.Panel; } }
        public override Color MenuStripGradientEnd { get { return palette.Panel; } }
        public override Color ToolStripDropDownBackground { get { return palette.Panel; } }
        public override Color MenuItemSelected { get { return palette.Hover; } }
        public override Color MenuItemBorder { get { return palette.Border; } }
        public override Color MenuBorder { get { return palette.Border; } }
        public override Color MenuItemSelectedGradientBegin { get { return palette.Hover; } }
        public override Color MenuItemSelectedGradientEnd { get { return palette.Hover; } }
        public override Color MenuItemPressedGradientBegin { get { return palette.Selected; } }
        public override Color MenuItemPressedGradientEnd { get { return palette.Selected; } }
        public override Color ToolStripGradientBegin { get { return palette.Panel; } }
        public override Color ToolStripGradientMiddle { get { return palette.Panel; } }
        public override Color ToolStripGradientEnd { get { return palette.Panel; } }
        public override Color StatusStripGradientBegin { get { return palette.Panel; } }
        public override Color StatusStripGradientEnd { get { return palette.Panel; } }
        public override Color SeparatorDark { get { return palette.Border; } }
        public override Color SeparatorLight { get { return palette.Panel; } }
        public override Color ImageMarginGradientBegin { get { return palette.Panel; } }
        public override Color ImageMarginGradientMiddle { get { return palette.Panel; } }
        public override Color ImageMarginGradientEnd { get { return palette.Panel; } }
    }
}
