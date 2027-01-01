using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Win7Note
{
    // Writer's calendar: month view with scheduled days bolded, an agenda for the
    // selected day, tick-off checkboxes, and quick presets. Edits persist immediately.
    public sealed class CalendarDialog : Form
    {
        sealed class AgendaRow
        {
            public RoutineItem Item;
            public DateTime Occurrence;
            public bool Done;
        }

        readonly List<RoutineItem> items;
        readonly NotePalette palette;
        readonly Action persist;
        readonly string notesRoot;
        readonly MonthCalendar calendar;
        readonly ListBox agenda;
        readonly Label dateLabel;
        readonly Label nextLabel;
        readonly Font titleFont;
        readonly Font timeFont;
        readonly Font smallFont;
        readonly List<AgendaRow> rows = new List<AgendaRow>();

        // Set when the user double-clicks a routine that can be started; the caller starts its session.
        public RoutineItem SessionToStart { get; private set; }
        public DateTime SessionOccurrence { get; private set; }

        public CalendarDialog(List<RoutineItem> items, NotePalette palette, Action persist, string notesRoot)
        {
            this.items = items ?? new List<RoutineItem>();
            this.palette = palette ?? NotePalette.Create(false);
            this.persist = persist ?? delegate { };
            this.notesRoot = notesRoot ?? "";
            titleFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            timeFont = new Font("Segoe UI", 9f, FontStyle.Bold);
            smallFont = new Font("Segoe UI", 8f);

            Text = "Calendar & Routine";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            ShowInTaskbar = false;
            ClientSize = new Size(920, 600);
            MinimumSize = new Size(720, 460);
            BackColor = this.palette.Panel;
            ForeColor = this.palette.Text;
            Font = new Font("Segoe UI", 9f);

            var header = new Panel { Dock = DockStyle.Top, Height = 62, Padding = new Padding(18, 10, 18, 4), BackColor = this.palette.Panel };
            header.Controls.Add(new Label { Text = "Calendar & routine", Font = new Font("Georgia", 16f), ForeColor = this.palette.Text, AutoSize = true, Location = new Point(16, 6) });
            header.Controls.Add(new Label { Text = "Your writing appointments. Bold days have a routine — alarms ring from the tray even when the window is hidden.", ForeColor = this.palette.Muted, AutoSize = true, Location = new Point(18, 36) });
            Controls.Add(header);

            var body = new SplitContainer { Dock = DockStyle.Fill, SplitterWidth = 6, FixedPanel = FixedPanel.Panel1, BackColor = this.palette.Panel };
            body.Panel1MinSize = 300;
            body.Panel2MinSize = 340;
            Controls.Add(body);

            // --- Left: month calendar + actions + presets ---
            calendar = new MonthCalendar
            {
                Dock = DockStyle.Top,
                MaxSelectionCount = 1,
                ShowTodayCircle = true,
                BackColor = this.palette.Editor,
                ForeColor = this.palette.Text,
                TitleBackColor = this.palette.Panel,
                TitleForeColor = this.palette.Text,
                TrailingForeColor = this.palette.Muted
            };
            calendar.DateChanged += delegate { RefreshAgenda(); };
            body.Panel1.Controls.Add(calendar);

            var leftButtons = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, Padding = new Padding(8, 6, 8, 0), BackColor = this.palette.Panel, WrapContents = false };
            var todayButton = MakeButton("Today", false);
            todayButton.Click += delegate { calendar.SelectionStart = DateTime.Today; calendar.SetDate(DateTime.Today); RefreshAgenda(); };
            var newButton = MakeButton("New routine", true);
            newButton.Click += delegate { EditRoutine(null); };
            var importButton = MakeButton("Import .ics…", false);
            importButton.Click += delegate { ImportIcsFiles(); };
            leftButtons.Controls.Add(todayButton);
            leftButtons.Controls.Add(newButton);
            leftButtons.Controls.Add(importButton);
            body.Panel1.Controls.Add(leftButtons);

            var presetLabel = new Label { Text = "Writer presets:", ForeColor = this.palette.Muted, AutoSize = true, Location = new Point(10, 0) };
            var presetPanel = new Panel { Dock = DockStyle.Top, Height = 186, Padding = new Padding(8, 4, 8, 6), BackColor = this.palette.Panel };
            presetPanel.Controls.Add(presetLabel);
            var presetRow = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(0, 22, 0, 0), WrapContents = true, BackColor = this.palette.Panel };
            var morning = MakeButton("Morning pages", false);
            morning.Click += delegate { AddPreset("Morning pages — 10 minutes of anything", "daily", 0, 8 * 60, 10, 750, 10, false); };
            var evening = MakeButton("Evening drafting", false);
            evening.Click += delegate { AddPreset("Evening drafting session", "daily", 0, 19 * 60, 15, 1000, 25, false); };
            var weekly = MakeButton("Weekly review (Sun)", false);
            weekly.Click += delegate { AddPreset("Weekly chapter review", "weekly", RoutineSchedule.MaskFor(DayOfWeek.Sunday), 17 * 60, 60, 0, 0, false); };
            var release = MakeButton("Release chapter", false);
            release.Click += delegate { AddPreset("Release chapter", "daily", 0, 12 * 60, 10, 0, 0, true); };
            var ahead = MakeButton("Write ahead (advance)", false);
            ahead.Click += delegate { AddPreset("Write ahead — advance chapters", "daily", 0, 17 * 60, 15, 2000, 45, false); };
            var patreonEarly = MakeButton("Patreon early chapter", false);
            patreonEarly.Click += delegate { AddPreset("Patreon early-access chapter", "daily", 0, 18 * 60, 10, 0, 0, false); };
            presetRow.Controls.Add(morning);
            presetRow.Controls.Add(evening);
            presetRow.Controls.Add(weekly);
            presetRow.Controls.Add(release);
            presetRow.Controls.Add(ahead);
            presetRow.Controls.Add(patreonEarly);
            presetPanel.Controls.Add(presetRow);
            body.Panel1.Controls.Add(presetPanel);

            // --- Right: agenda ---
            var rightHeader = new Panel { Dock = DockStyle.Top, Height = 66, Padding = new Padding(14, 8, 14, 4), BackColor = this.palette.Panel };
            dateLabel = new Label { Font = new Font("Georgia", 14f), ForeColor = this.palette.Text, AutoSize = true, Location = new Point(14, 6) };
            nextLabel = new Label { ForeColor = this.palette.Muted, AutoSize = true, Location = new Point(15, 36) };
            rightHeader.Controls.Add(dateLabel);
            rightHeader.Controls.Add(nextLabel);
            body.Panel2.Controls.Add(rightHeader);

            agenda = new ListBox
            {
                Dock = DockStyle.Fill,
                IntegralHeight = false,
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 38,
                BackColor = this.palette.Editor,
                ForeColor = this.palette.Text
            };
            agenda.DrawItem += DrawAgendaItem;
            agenda.MouseDown += AgendaMouseDown;
            agenda.MouseDoubleClick += delegate
            {
                AgendaRow row = agenda.SelectedItem as AgendaRow;
                if (row != null && RoutineSchedule.CanStartSession(row.Item))
                {
                    SessionToStart = row.Item;
                    SessionOccurrence = row.Occurrence;
                    DialogResult = DialogResult.OK;
                    Close();
                }
                else EditSelected();
            };
            body.Panel2.Controls.Add(agenda);

            var agendaButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, Padding = new Padding(10, 8, 10, 0), FlowDirection = FlowDirection.RightToLeft, WrapContents = false, BackColor = this.palette.Panel };
            var editButton = MakeButton("Edit…", false);
            editButton.Click += delegate { EditSelected(); };
            var deleteButton = MakeButton("Delete", false);
            deleteButton.Click += delegate { DeleteSelected(); };
            agendaButtons.Controls.Add(editButton);
            agendaButtons.Controls.Add(deleteButton);
            body.Panel2.Controls.Add(agendaButtons);

            Shown += delegate
            {
                try { body.SplitterDistance = Math.Max(body.Panel1MinSize, Math.Min(340, ClientSize.Width - body.Panel2MinSize)); } catch { }
                RefreshBoldDates();
                RefreshAgenda();
            };
            RefreshBoldDates();
            RefreshAgenda();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { titleFont.Dispose(); timeFont.Dispose(); smallFont.Dispose(); }
            base.Dispose(disposing);
        }

        DateTime SelectedDate { get { return calendar.SelectionStart.Date; } }

        void RefreshBoldDates()
        {
            var dates = new List<DateTime>();
            DateTime start = calendar.SelectionStart.Date.AddDays(-45);
            for (int i = 0; i < 110; i++)
            {
                DateTime day = start.AddDays(i);
                foreach (RoutineItem item in items)
                {
                    if (RoutineSchedule.OccursOnIgnoringEnabled(item, day)) { dates.Add(day); break; }
                }
            }
            calendar.BoldedDates = dates.ToArray();
        }

        void RefreshAgenda()
        {
            DateTime day = SelectedDate;
            dateLabel.Text = day.ToString("dddd, MMMM d, yyyy");
            DateTime? nextWhen;
            RoutineItem nextItem = RoutineSchedule.NextItem(items, day, out nextWhen);
            nextLabel.Text = nextItem == null
                ? "No routines scheduled."
                : "Next up: " + nextItem.Title + "  ·  " + RoutineSchedule.FormatWhen(nextWhen.Value, DateTime.Now);

            rows.Clear();
            foreach (RoutineItem item in items)
            {
                if (!RoutineSchedule.OccursOnIgnoringEnabled(item, day)) continue;
                List<DateTime> occ = RoutineSchedule.OccurrencesBetween(item, day, day);
                if (occ.Count == 0) continue;
                rows.Add(new AgendaRow { Item = item, Occurrence = occ[0], Done = item.IsDone(day) });
            }
            rows.Sort(delegate(AgendaRow a, AgendaRow b)
            {
                int byTime = a.Occurrence.CompareTo(b.Occurrence);
                return byTime != 0 ? byTime : string.Compare(a.Item.Title, b.Item.Title, StringComparison.OrdinalIgnoreCase);
            });

            agenda.BeginUpdate();
            agenda.Items.Clear();
            foreach (AgendaRow row in rows) agenda.Items.Add(row);
            if (rows.Count == 0) agenda.Items.Add("(nothing scheduled — add a routine on the left)");
            agenda.EndUpdate();
            agenda.Invalidate();
        }

        void AddPreset(string title, string kind, int daysMask, int minutes, int lead, int goalWords, int sprintMinutes, bool useInkstoneTime)
        {
            var item = new RoutineItem
            {
                Title = title,
                Kind = kind,
                DaysMask = daysMask,
                Minutes = minutes,
                ReminderLeadMinutes = lead,
                Enabled = true,
                GoalWords = goalWords,
                SprintMinutes = sprintMinutes,
                UseInkstoneTime = useInkstoneTime,
                Date = SelectedDate.ToString("yyyy-MM-dd")
            };
            items.Add(item);
            persist();
            RefreshBoldDates();
            RefreshAgenda();
        }

        void EditRoutine(RoutineItem existing)
        {
            using (var dialog = new RoutineEditDialog(existing, SelectedDate, notesRoot, palette))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Result == null) return;
                if (existing == null) items.Add(dialog.Result);
                else
                {
                    int index = items.IndexOf(existing);
                    if (index >= 0) items[index] = dialog.Result;
                    else items.Add(dialog.Result);
                }
                persist();
                RefreshBoldDates();
                RefreshAgenda();
            }
        }

        void EditSelected()
        {
            AgendaRow row = agenda.SelectedItem as AgendaRow;
            if (row != null) EditRoutine(row.Item);
        }

        void DeleteSelected()
        {
            AgendaRow row = agenda.SelectedItem as AgendaRow;
            if (row == null) return;
            DialogResult answer = MessageBox.Show(this, "Delete the routine \"" + row.Item.Title + "\"? Its alarms will stop.", "Delete routine", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;
            items.Remove(row.Item);
            persist();
            RefreshBoldDates();
            RefreshAgenda();
        }

        void AgendaMouseDown(object sender, MouseEventArgs e)
        {
            int index = agenda.IndexFromPoint(e.Location);
            if (index < 0 || index >= rows.Count) return;
            agenda.SelectedIndex = index;
            if (e.Button == MouseButtons.Left && e.X < 34)
            {
                AgendaRow row = rows[index];
                row.Item.MarkDone(row.Occurrence, !row.Done);
                persist();
                RefreshAgenda();
                int keep = Math.Min(index, rows.Count - 1);
                if (keep >= 0) agenda.SelectedIndex = keep;
            }
        }

        void DrawAgendaItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (var brush = new SolidBrush(selected ? palette.Selected : palette.Editor))
                e.Graphics.FillRectangle(brush, e.Bounds);
            if (e.Index >= rows.Count)
            {
                TextRenderer.DrawText(e.Graphics, "(nothing scheduled — add a routine on the left)", smallFont,
                    new Rectangle(e.Bounds.X + 14, e.Bounds.Y, e.Bounds.Width - 20, e.Bounds.Height),
                    palette.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                return;
            }
            AgendaRow row = rows[e.Index];
            RoutineItem item = row.Item;
            Rectangle check = new Rectangle(e.Bounds.X + 8, e.Bounds.Y + (e.Bounds.Height - 16) / 2, 16, 16);
            using (var pen = new Pen(row.Done ? palette.Accent : palette.Border, 1.4f))
            {
                e.Graphics.DrawRectangle(pen, check);
                if (row.Done)
                {
                    e.Graphics.DrawLine(pen, check.Left + 3, check.Top + 8, check.Left + 7, check.Bottom - 3);
                    e.Graphics.DrawLine(pen, check.Left + 7, check.Top + 8, check.Right - 3, check.Top + 3);
                }
            }
            Color titleColor = row.Done ? palette.Muted : (item.Enabled ? palette.Text : palette.Muted);
            string time = RoutineSchedule.OccurrenceTimeLabel(item, row.Occurrence);
            TextRenderer.DrawText(e.Graphics, time, timeFont,
                new Rectangle(e.Bounds.X + 32, e.Bounds.Y + 3, 64, 16),
                item.Enabled ? palette.Accent : palette.Muted, TextFormatFlags.Left | TextFormatFlags.NoPrefix);
            string title = item.Title + (item.Enabled ? "" : "  (off)");
            TextRenderer.DrawText(e.Graphics, title, titleFont,
                new Rectangle(e.Bounds.X + 100, e.Bounds.Y + 3, e.Bounds.Width - 110, 16),
                titleColor, TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            if (!string.IsNullOrWhiteSpace(item.Notes))
            {
                TextRenderer.DrawText(e.Graphics, item.Notes, smallFont,
                    new Rectangle(e.Bounds.X + 100, e.Bounds.Y + 20, e.Bounds.Width - 110, 14),
                    palette.Muted, TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
            else if (item.HasReminder || !string.IsNullOrWhiteSpace(item.LinkedFile) || item.GoalWords > 0 || item.SprintMinutes > 0)
            {
                string second = RoutineSchedule.DetailLabel(item, true);
                TextRenderer.DrawText(e.Graphics, second, smallFont,
                    new Rectangle(e.Bounds.X + 100, e.Bounds.Y + 20, e.Bounds.Width - 110, 14),
                    palette.Muted, TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }

        // Imports iCalendar (.ics) files — e.g. Google Calendar → Settings →
        // Import & export → Export (unzip first, then pick the .ics files).
        // Events merge into the local routines by Google event ID, so
        // importing the same export again updates rather than duplicates.
        void ImportIcsFiles()
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = "Import calendar (.ics) — Google Calendar: Settings → Import & export → Export";
                dialog.Filter = "iCalendar files (*.ics;*.ical;*.ifb)|*.ics;*.ical;*.ifb|All files (*.*)|*.*";
                dialog.Multiselect = true;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;

                var texts = new List<string>();
                var errors = new List<string>();
                foreach (string path in dialog.FileNames)
                {
                    try { texts.Add(File.ReadAllText(path)); }
                    catch (Exception ex) { errors.Add(Path.GetFileName(path) + ": " + ex.Message); }
                }
                if (texts.Count == 0)
                {
                    MessageBox.Show(this, "No calendar files could be read." + (errors.Count > 0 ? "\n\n" + string.Join("\n", errors.ToArray()) : ""), "Import calendar", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                IcsImportResult result;
                try { result = IcsImporter.ImportInto(items, texts); }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Import failed.\n\n" + ex.Message, "Import calendar", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                persist();
                RefreshBoldDates();
                RefreshAgenda();

                string summary = result.SummaryText();
                if (errors.Count > 0) summary += "\n\nCould not read: " + string.Join("; ", errors.ToArray());
                MessageBox.Show(this, summary, "Calendar imported", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        Button MakeButton(string text, bool primary)
        {
            var button = new Button { Text = text, FlatStyle = FlatStyle.Flat, Height = 30, AutoSize = true, Padding = new Padding(9, 0, 9, 0) };
            button.FlatAppearance.BorderColor = palette.Border;
            button.FlatAppearance.MouseOverBackColor = palette.Hover;
            button.FlatAppearance.MouseDownBackColor = palette.Selected;
            if (primary)
            {
                button.BackColor = palette.Accent;
                button.ForeColor = palette.Dark ? Color.FromArgb(25, 24, 23) : Color.FromArgb(252, 250, 244);
                button.FlatAppearance.BorderColor = palette.Accent;
            }
            else
            {
                button.BackColor = palette.Panel;
                button.ForeColor = palette.Text;
            }
            return button;
        }
    }
}
