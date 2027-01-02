using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace Win7Note
{
    // Palette-aware month grid replacing the native MonthCalendar, which ignores
    // theme colours and renders as a bright white block in dark mode. Draws a
    // quiet card: month heading with previous/next controls, weekday captions,
    // and a fixed six-week grid so the height never jumps between months.
    // Marked days (days with routines) are bold with an accent dot; the selected
    // day is filled with the accent; today gets a soft accent tint. Arrow keys
    // move the selection by day or week, PageUp/PageDown change month.
    public sealed class MonthView : Control
    {
        const int RowCount = 6;
        const int ColumnCount = 7;
        const int HeaderHeight = 34;
        const int WeekdayHeight = 20;

        NotePalette palette;
        DateTime selectedDate = DateTime.Today;
        DateTime displayedMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        readonly HashSet<DateTime> marked = new HashSet<DateTime>();
        DateTime hoverDate = DateTime.MinValue;
        int hoverNav = -1;

        readonly Font headerFont = new Font("Georgia", 11f);
        readonly Font dayFont = new Font("Segoe UI", 9f);
        readonly Font markedFont = new Font("Segoe UI", 9f, FontStyle.Bold);
        readonly Font weekdayFont = new Font("Segoe UI", 8f);

        public event EventHandler SelectedDateChanged;

        public MonthView(NotePalette palette)
        {
            this.palette = palette ?? NotePalette.Create(false);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                | ControlStyles.Selectable, true);
            TabStop = true;
            BackColor = this.palette.Panel;
            ForeColor = this.palette.Text;
            Font = dayFont;
            AccessibleName = "Month calendar";
            Size = new Size(300, 244);
        }

        public DateTime SelectedDate
        {
            get { return selectedDate; }
            set { SetDate(value); }
        }

        public DateTime DisplayedMonth
        {
            get { return displayedMonth; }
        }

        public DateTime[] MarkedDates
        {
            get
            {
                DateTime[] copy = new DateTime[marked.Count];
                marked.CopyTo(copy);
                return copy;
            }
            set
            {
                marked.Clear();
                if (value != null)
                {
                    foreach (DateTime day in value) marked.Add(day.Date);
                }
                Invalidate();
            }
        }

        // Selects a day and brings its month into view; raises SelectedDateChanged
        // only when the selected day actually changed.
        public void SetDate(DateTime date)
        {
            DateTime day = date.Date;
            bool selectionChanged = day != selectedDate;
            DateTime month = new DateTime(day.Year, day.Month, 1);
            bool viewChanged = month != displayedMonth;
            if (viewChanged)
            {
                displayedMonth = month;
                hoverDate = DateTime.MinValue;
            }
            selectedDate = day;
            if (selectionChanged || viewChanged) Invalidate();
            if (selectionChanged) OnSelectedDateChanged(EventArgs.Empty);
        }

        public void PreviousMonth()
        {
            displayedMonth = displayedMonth.AddMonths(-1);
            hoverDate = DateTime.MinValue;
            Invalidate();
        }

        public void NextMonth()
        {
            displayedMonth = displayedMonth.AddMonths(1);
            hoverDate = DateTime.MinValue;
            Invalidate();
        }

        // First day shown in the six-week grid (the culture's first day of week on
        // or before the first of the displayed month).
        internal DateTime GridStart()
        {
            DayOfWeek firstDow = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
            int offset = ((int)displayedMonth.DayOfWeek - (int)firstDow + 7) % 7;
            return displayedMonth.AddDays(-offset);
        }

        internal DateTime CellDate(int column, int row)
        {
            return GridStart().AddDays(row * ColumnCount + column);
        }

        void OnSelectedDateChanged(EventArgs e)
        {
            EventHandler handler = SelectedDateChanged;
            if (handler != null) handler(this, e);
        }

        void ComputeLayout(out Rectangle card, out Rectangle grid, out int colWidth, out int rowHeight)
        {
            card = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            int padX = 10;
            int gridTop = 8 + HeaderHeight + WeekdayHeight;
            int gridBottom = Math.Max(gridTop + RowCount, Height - 8);
            int gridWidth = Math.Max(ColumnCount, Width - padX * 2);
            colWidth = Math.Max(1, gridWidth / ColumnCount);
            rowHeight = Math.Max(1, (gridBottom - gridTop) / RowCount);
            int left = (Width - colWidth * ColumnCount) / 2;
            grid = new Rectangle(left, gridTop, colWidth * ColumnCount, rowHeight * RowCount);
        }

        Rectangle NavRect(int index)
        {
            const int size = 24;
            const int gap = 2;
            int right = Math.Max(0, Width - 10);
            int x = index == 0 ? right - size * 2 - gap : right - size;
            return new Rectangle(x, 8 + (HeaderHeight - size) / 2, size, size);
        }

        Rectangle PrevRect() { return NavRect(0); }
        Rectangle NextRect() { return NavRect(1); }

        DateTime HitDate(Point point)
        {
            Rectangle card, grid;
            int colWidth, rowHeight;
            ComputeLayout(out card, out grid, out colWidth, out rowHeight);
            if (!grid.Contains(point)) return DateTime.MinValue;
            int column = Math.Min(ColumnCount - 1, Math.Max(0, (point.X - grid.X) / colWidth));
            int row = Math.Min(RowCount - 1, Math.Max(0, (point.Y - grid.Y) / rowHeight));
            return CellDate(column, row);
        }

        int HitNav(Point point)
        {
            if (PrevRect().Contains(point)) return 0;
            if (NextRect().Contains(point)) return 1;
            return -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (var background = new SolidBrush(BackColor))
                g.FillRectangle(background, ClientRectangle);

            Rectangle card, grid;
            int colWidth, rowHeight;
            ComputeLayout(out card, out grid, out colWidth, out rowHeight);

            using (GraphicsPath path = RoundedRect(card, 8))
            {
                using (var fill = new SolidBrush(palette.Editor)) g.FillPath(fill, path);
                using (var border = new Pen(Focused ? palette.Accent : palette.Border, 1f)) g.DrawPath(border, path);
            }

            Rectangle prev = PrevRect();
            Rectangle next = NextRect();
            string title = displayedMonth.ToString("MMMM yyyy", CultureInfo.CurrentCulture);
            Rectangle titleRect = new Rectangle(12, 8, Math.Max(10, prev.Left - 16), HeaderHeight);
            TextRenderer.DrawText(g, title, headerFont, titleRect, palette.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

            DrawNav(g, prev, -1, hoverNav == 0);
            DrawNav(g, next, 1, hoverNav == 1);

            DateTimeFormatInfo format = CultureInfo.CurrentCulture.DateTimeFormat;
            int firstDow = (int)format.FirstDayOfWeek;
            string[] shortNames = format.ShortestDayNames;
            for (int column = 0; column < ColumnCount; column++)
            {
                string name = shortNames[(firstDow + column) % ColumnCount];
                Rectangle caption = new Rectangle(grid.X + column * colWidth, 8 + HeaderHeight, colWidth, WeekdayHeight);
                TextRenderer.DrawText(g, name, weekdayFont, caption, palette.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            for (int row = 0; row < RowCount; row++)
            {
                for (int column = 0; column < ColumnCount; column++)
                {
                    DateTime day = CellDate(column, row);
                    Rectangle cell = new Rectangle(grid.X + column * colWidth, grid.Y + row * rowHeight, colWidth, rowHeight);
                    DrawCell(g, cell, day);
                }
            }
        }

        void DrawNav(Graphics g, Rectangle rect, int direction, bool hover)
        {
            if (hover)
            {
                using (GraphicsPath path = RoundedRect(rect, 5))
                using (var fill = new SolidBrush(palette.Hover)) g.FillPath(fill, path);
            }
            using (var pen = new Pen(hover ? palette.Text : palette.Muted, 1.6f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                float cx = rect.X + rect.Width / 2f;
                float cy = rect.Y + rect.Height / 2f;
                float dx = -direction * 2.2f;
                PointF[] points =
                {
                    new PointF(cx + dx, cy - 4f),
                    new PointF(cx - dx, cy),
                    new PointF(cx + dx, cy + 4f)
                };
                g.DrawLines(pen, points);
            }
        }

        void DrawCell(Graphics g, Rectangle cell, DateTime day)
        {
            bool inMonth = day.Month == displayedMonth.Month && day.Year == displayedMonth.Year;
            bool selected = day == selectedDate;
            bool today = day == DateTime.Today;
            bool markedDay = marked.Contains(day);
            bool hover = day == hoverDate;

            int pillWidth = Math.Min(Math.Max(24, cell.Width - 10), 34);
            int pillHeight = Math.Min(Math.Max(20, cell.Height - 8), 24);
            Rectangle pill = new Rectangle(
                cell.X + (cell.Width - pillWidth) / 2,
                cell.Y + 2 + Math.Max(0, (cell.Height - 8 - pillHeight) / 2),
                pillWidth,
                pillHeight);

            if (selected)
            {
                using (GraphicsPath path = RoundedRect(pill, 6))
                using (var fill = new SolidBrush(palette.Accent)) g.FillPath(fill, path);
            }
            else if (today)
            {
                using (GraphicsPath path = RoundedRect(pill, 6))
                using (var fill = new SolidBrush(palette.AccentSoft)) g.FillPath(fill, path);
            }
            else if (hover)
            {
                using (GraphicsPath path = RoundedRect(pill, 6))
                using (var fill = new SolidBrush(palette.Hover)) g.FillPath(fill, path);
            }

            Color textColor;
            if (selected) textColor = palette.AccentForeground;
            else if (!inMonth) textColor = palette.Muted;
            else if (today) textColor = palette.Accent;
            else textColor = palette.Text;

            Rectangle textRect = new Rectangle(cell.X, cell.Y + 2, cell.Width, pillHeight);
            TextRenderer.DrawText(g, day.Day.ToString(CultureInfo.CurrentCulture),
                markedDay ? markedFont : dayFont, textRect, textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

            if (markedDay)
            {
                Color dotColor = selected ? palette.AccentForeground : (inMonth ? palette.Accent : palette.Muted);
                using (var dot = new SolidBrush(dotColor))
                {
                    float dotX = cell.X + cell.Width / 2f;
                    float dotY = cell.Y + cell.Height - 4.5f;
                    g.FillEllipse(dot, dotX - 1.8f, dotY - 1.8f, 3.6f, 3.6f);
                }
            }
        }

        static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            int diameter = radius * 2;
            if (diameter >= bounds.Width || diameter >= bounds.Height)
            {
                path.AddRectangle(bounds);
                return path;
            }
            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int nav = HitNav(e.Location);
            DateTime day = nav >= 0 ? DateTime.MinValue : HitDate(e.Location);
            if (nav != hoverNav || day != hoverDate)
            {
                hoverNav = nav;
                hoverDate = day;
                Cursor = nav >= 0 || day != DateTime.MinValue ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverNav != -1 || hoverDate != DateTime.MinValue)
            {
                hoverNav = -1;
                hoverDate = DateTime.MinValue;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            int nav = HitNav(e.Location);
            if (nav == 0) { PreviousMonth(); return; }
            if (nav == 1) { NextMonth(); return; }
            DateTime day = HitDate(e.Location);
            if (day != DateTime.MinValue) SetDate(day);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Left:
                case Keys.Right:
                case Keys.Up:
                case Keys.Down:
                case Keys.PageUp:
                case Keys.PageDown:
                case Keys.Home:
                case Keys.End:
                    return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            DateTime next;
            switch (e.KeyCode)
            {
                case Keys.Left: next = selectedDate.AddDays(-1); break;
                case Keys.Right: next = selectedDate.AddDays(1); break;
                case Keys.Up: next = selectedDate.AddDays(-7); break;
                case Keys.Down: next = selectedDate.AddDays(7); break;
                case Keys.PageUp: next = selectedDate.AddMonths(-1); break;
                case Keys.PageDown: next = selectedDate.AddMonths(1); break;
                case Keys.Home: next = new DateTime(selectedDate.Year, selectedDate.Month, 1); break;
                case Keys.End: next = new DateTime(selectedDate.Year, selectedDate.Month, DateTime.DaysInMonth(selectedDate.Year, selectedDate.Month)); break;
                default: return;
            }
            SetDate(next);
            e.Handled = true;
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                headerFont.Dispose();
                dayFont.Dispose();
                markedFont.Dispose();
                weekdayFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
