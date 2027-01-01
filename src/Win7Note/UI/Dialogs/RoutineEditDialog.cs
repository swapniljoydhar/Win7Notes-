using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Win7Note
{
    // Add/edit one routine entry for the calendar: kind (once/daily/weekly),
    // date or weekdays, time of day, and how early the alarm rings.
    public sealed class RoutineEditDialog : Form
    {
        readonly NotePalette palette;
        readonly RoutineItem source;
        readonly TextBox titleBox;
        readonly TextBox notesBox;
        readonly RadioButton onceRadio;
        readonly RadioButton dailyRadio;
        readonly RadioButton weeklyRadio;
        readonly DateTimePicker datePicker;
        readonly Dictionary<DayOfWeek, CheckBox> dayBoxes = new Dictionary<DayOfWeek, CheckBox>();
        readonly Panel weekdaysPanel;
        readonly CheckBox allDayBox;
        readonly DateTimePicker timePicker;
        readonly ComboBox leadBox;
        readonly CheckBox enabledBox;
        readonly TextBox linkedBox;
        readonly CheckBox ensureBox;
        readonly CheckBox inkstoneBox;
        readonly Label timeLabel;
        readonly NumericUpDown goalBox;
        readonly NumericUpDown sprintBox;
        readonly string notesRoot;

        public RoutineItem Result { get; private set; }

        public RoutineEditDialog(RoutineItem existing, DateTime seedDate, string notesRoot, NotePalette palette)
        {
            this.palette = palette ?? NotePalette.Create(false);
            this.notesRoot = notesRoot ?? "";
            source = existing ?? new RoutineItem();

            Text = existing == null ? "New routine" : "Edit routine";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(520, 662);
            BackColor = this.palette.Panel;
            ForeColor = this.palette.Text;
            Font = new Font("Segoe UI", 9f);

            var header = new Panel { Dock = DockStyle.Top, Height = 58, Padding = new Padding(18, 10, 18, 4), BackColor = this.palette.Panel };
            header.Controls.Add(new Label { Text = Text, Font = new Font("Georgia", 16f), ForeColor = this.palette.Text, AutoSize = true, Location = new Point(16, 6) });
            header.Controls.Add(new Label { Text = "A writing appointment with yourself — Win7Note will remind you.", ForeColor = this.palette.Muted, AutoSize = true, Location = new Point(18, 34) });
            Controls.Add(header);

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(18, 6, 18, 6), BackColor = this.palette.Panel };
            Controls.Add(body);

            var titleLabel = new Label { Text = "Title", ForeColor = this.palette.Text, AutoSize = true, Location = new Point(0, 2) };
            body.Controls.Add(titleLabel);
            titleBox = new TextBox { Text = source.Title ?? "", Dock = DockStyle.Fill };
            body.Controls.Add(UIHelpers.FrameInput(titleBox, this.palette, new Padding(8, 6, 6, 6)));
            body.Controls[body.Controls.Count - 1].Location = new Point(0, 22);
            body.Controls[body.Controls.Count - 1].Size = new Size(484, 30);

            int y = 66;
            body.Controls.Add(new Label { Text = "Repeats", ForeColor = this.palette.Text, AutoSize = true, Location = new Point(0, y) });
            onceRadio = MakeRadio("Once on", 0, y + 22);
            dailyRadio = MakeRadio("Every day", 110, y + 22);
            weeklyRadio = MakeRadio("Weekly on", 230, y + 22);
            body.Controls.Add(onceRadio);
            body.Controls.Add(dailyRadio);
            body.Controls.Add(weeklyRadio);
            string kind = source.Kind ?? "weekly";
            onceRadio.Checked = kind == "once";
            dailyRadio.Checked = kind == "daily";
            weeklyRadio.Checked = kind != "once" && kind != "daily";

            datePicker = new DateTimePicker
            {
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "ddd, MMM d, yyyy",
                Location = new Point(330, y + 19),
                Width = 154,
                Value = RoutineSchedule.OnceDate(source) ?? seedDate.Date,
                BackColor = this.palette.Editor,
                ForeColor = this.palette.Text
            };
            body.Controls.Add(datePicker);

            weekdaysPanel = new FlowLayoutPanel
            {
                Location = new Point(0, y + 52),
                Width = 484,
                Height = 26,
                WrapContents = false,
                BackColor = this.palette.Panel
            };
            DayOfWeek[] order = { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday };
            foreach (DayOfWeek day in order)
            {
                var box = new CheckBox
                {
                    Text = RoutineSchedule.DayName(day).Substring(0, 3),
                    AutoSize = true,
                    ForeColor = this.palette.Text,
                    BackColor = this.palette.Panel,
                    Margin = new Padding(0, 3, 10, 0),
                    Checked = (source.DaysMask & RoutineSchedule.MaskFor(day)) != 0
                };
                dayBoxes[day] = box;
                weekdaysPanel.Controls.Add(box);
            }
            body.Controls.Add(weekdaysPanel);

            y += 92;
            timeLabel = new Label { Text = source.UseInkstoneTime ? "Start time (Inkstone GMT+8)" : "Start time", ForeColor = this.palette.Text, AutoSize = true, Location = new Point(0, y) };
            body.Controls.Add(timeLabel);
            allDayBox = new CheckBox
            {
                Text = "All day (alarm at 09:00 minus the reminder)",
                Checked = source.IsAllDay,
                AutoSize = true,
                ForeColor = this.palette.Text,
                BackColor = this.palette.Panel,
                Location = new Point(96, y - 1)
            };
            body.Controls.Add(allDayBox);
            timePicker = new DateTimePicker
            {
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "HH:mm",
                ShowUpDown = true,
                Location = new Point(0, y + 22),
                Width = 110,
                Value = DateTime.Today.AddMinutes(source.IsAllDay ? 9 * 60 : Math.Max(0, source.Minutes)),
                BackColor = this.palette.Editor,
                ForeColor = this.palette.Text
            };
            body.Controls.Add(timePicker);

            body.Controls.Add(new Label { Text = "Remind me", ForeColor = this.palette.Text, AutoSize = true, Location = new Point(150, y) });
            leadBox = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(150, y + 22),
                Width = 190,
                BackColor = this.palette.Editor,
                ForeColor = this.palette.Text,
                FlatStyle = FlatStyle.Flat
            };
            int leadIndex = 0;
            for (int i = 0; i < RoutineSchedule.LeadOptions.Length; i++)
            {
                leadBox.Items.Add(RoutineSchedule.LeadLabel(RoutineSchedule.LeadOptions[i]));
                if (RoutineSchedule.LeadOptions[i] == source.ReminderLeadMinutes) leadIndex = i;
            }
            leadBox.SelectedIndex = leadIndex;
            body.Controls.Add(leadBox);

            y += 66;
            body.Controls.Add(new Label { Text = "Notes (optional)", ForeColor = this.palette.Text, AutoSize = true, Location = new Point(0, y) });
            notesBox = new TextBox
            {
                Text = source.Notes ?? "",
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Dock = DockStyle.Fill
            };
            var notesFrame = UIHelpers.FrameInput(notesBox, this.palette, new Padding(8, 6, 6, 6));
            notesFrame.Location = new Point(0, y + 22);
            notesFrame.Size = new Size(484, 64);
            body.Controls.Add(notesFrame);

            enabledBox = new CheckBox
            {
                Text = "Enabled (show in calendar and ring alarms)",
                Checked = source.Enabled,
                AutoSize = true,
                ForeColor = this.palette.Text,
                BackColor = this.palette.Panel,
                Location = new Point(0, y + 96)
            };
            body.Controls.Add(enabledBox);

            int linkedY = y + 124;
            body.Controls.Add(new Label { Text = "Linked note (opens from the calendar, optional)", ForeColor = this.palette.Text, AutoSize = true, Location = new Point(0, linkedY) });
            linkedBox = new TextBox { Text = source.LinkedFile ?? "", Dock = DockStyle.Fill };
            var linkedFrame = UIHelpers.FrameInput(linkedBox, this.palette, new Padding(8, 6, 6, 6));
            linkedFrame.Location = new Point(0, linkedY + 22);
            linkedFrame.Size = new Size(376, 30);
            body.Controls.Add(linkedFrame);
            var pickButton = MakeButton("Pick note…", this.palette, false);
            pickButton.Size = new Size(100, 30);
            pickButton.Location = new Point(384, linkedY + 22);
            pickButton.Click += delegate { PickLinkedNote(); };
            body.Controls.Add(pickButton);

            ensureBox = new CheckBox
            {
                Text = "Create the linked note if it doesn't exist yet (starter page included)",
                Checked = source.EnsureLinkedNote,
                AutoSize = true,
                ForeColor = this.palette.Text,
                BackColor = this.palette.Panel,
                Location = new Point(0, linkedY + 56)
            };
            body.Controls.Add(ensureBox);

            int sessionY = linkedY + 86;
            body.Controls.Add(new Label { Text = "Session goal", ForeColor = this.palette.Text, AutoSize = true, Location = new Point(0, sessionY) });
            goalBox = new NumericUpDown
            {
                Minimum = 0,
                Maximum = 1000000,
                Increment = 100,
                ThousandsSeparator = true,
                Width = 100,
                Location = new Point(150, sessionY - 3),
                BackColor = this.palette.Editor,
                ForeColor = this.palette.Text,
                Value = Math.Max(0, Math.Min(1000000, source.GoalWords))
            };
            body.Controls.Add(goalBox);
            body.Controls.Add(new Label { Text = "words in this note (0 = none)", ForeColor = this.palette.Muted, AutoSize = true, Location = new Point(258, sessionY) });

            body.Controls.Add(new Label { Text = "Sprint", ForeColor = this.palette.Text, AutoSize = true, Location = new Point(0, sessionY + 34) });
            sprintBox = new NumericUpDown
            {
                Minimum = 0,
                Maximum = 60,
                Width = 100,
                Location = new Point(150, sessionY + 31),
                BackColor = this.palette.Editor,
                ForeColor = this.palette.Text,
                Value = Math.Max(0, Math.Min(60, source.SprintMinutes))
            };
            body.Controls.Add(sprintBox);
            body.Controls.Add(new Label { Text = "minutes for this routine (0 = my sprint setting)", ForeColor = this.palette.Muted, AutoSize = true, Location = new Point(258, sessionY + 34) });

            inkstoneBox = new CheckBox
            {
                Text = "Start time is Inkstone time (GMT+8) — alarm rings at the matching local time",
                Checked = source.UseInkstoneTime,
                AutoSize = true,
                ForeColor = this.palette.Text,
                BackColor = this.palette.Panel,
                Location = new Point(0, sessionY + 64)
            };
            inkstoneBox.CheckedChanged += delegate { timeLabel.Text = inkstoneBox.Checked ? "Start time (Inkstone GMT+8)" : "Start time"; };
            body.Controls.Add(inkstoneBox);

            onceRadio.CheckedChanged += delegate { UpdateKindControls(); };
            dailyRadio.CheckedChanged += delegate { UpdateKindControls(); };
            weeklyRadio.CheckedChanged += delegate { UpdateKindControls(); };
            allDayBox.CheckedChanged += delegate { timePicker.Enabled = !allDayBox.Checked; };
            timePicker.Enabled = !allDayBox.Checked;
            UpdateKindControls();

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 56, BackColor = this.palette.Panel };
            var saveButton = MakeButton("Save routine", this.palette, true);
            saveButton.Size = new Size(126, 30);
            saveButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            saveButton.Location = new Point(ClientSize.Width - 142, 13);
            saveButton.Click += delegate { Save(); };
            var cancelButton = MakeButton("Cancel", this.palette, false);
            cancelButton.Size = new Size(96, 30);
            cancelButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            cancelButton.Location = new Point(ClientSize.Width - 246, 13);
            cancelButton.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            footer.Controls.Add(saveButton);
            footer.Controls.Add(cancelButton);
            Controls.Add(footer);
            AcceptButton = saveButton;
            CancelButton = cancelButton;
            titleBox.Focus();
            titleBox.SelectAll();
        }

        void PickLinkedNote()
        {
            if (string.IsNullOrWhiteSpace(notesRoot))
            {
                MessageBox.Show(this, "Set a notebooks folder first (Settings), then link a note to this routine.", "Linked note", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (var dialog = new QuickOpenDialog(notesRoot, palette))
            {
                if (dialog.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(dialog.SelectedPath))
                    linkedBox.Text = RoutineSchedule.RelativeLinkedPath(notesRoot, dialog.SelectedPath);
            }
        }

        void UpdateKindControls()
        {
            datePicker.Enabled = onceRadio.Checked;
            weekdaysPanel.Enabled = weeklyRadio.Checked;
            foreach (CheckBox box in dayBoxes.Values) box.Enabled = weeklyRadio.Checked;
        }

        void Save()
        {
            string title = (titleBox.Text ?? "").Trim();
            if (title.Length == 0)
            {
                MessageBox.Show(this, "Give the routine a title first — e.g. \"Evening drafting session\".", "New routine", MessageBoxButtons.OK, MessageBoxIcon.Information);
                titleBox.Focus();
                return;
            }
            var item = source.Clone();
            item.Title = title;
            item.Notes = (notesBox.Text ?? "").Trim();
            item.Kind = onceRadio.Checked ? "once" : (dailyRadio.Checked ? "daily" : "weekly");
            item.Date = datePicker.Value.ToString("yyyy-MM-dd");
            int mask = 0;
            foreach (KeyValuePair<DayOfWeek, CheckBox> pair in dayBoxes)
                if (pair.Value.Checked) mask |= RoutineSchedule.MaskFor(pair.Key);
            item.DaysMask = mask;
            item.Minutes = allDayBox.Checked ? -1 : timePicker.Value.Hour * 60 + timePicker.Value.Minute;
            int leadIndex = Math.Max(0, leadBox.SelectedIndex);
            item.ReminderLeadMinutes = RoutineSchedule.LeadOptions[Math.Min(leadIndex, RoutineSchedule.LeadOptions.Length - 1)];
            item.Enabled = enabledBox.Checked;
            item.LinkedFile = RoutineSchedule.RelativeLinkedPath(notesRoot, (linkedBox.Text ?? "").Trim());
            item.EnsureLinkedNote = ensureBox.Checked;
            item.GoalWords = (int)goalBox.Value;
            item.SprintMinutes = (int)sprintBox.Value;
            item.UseInkstoneTime = inkstoneBox.Checked;
            if (item.EnsureLinkedNote && string.IsNullOrWhiteSpace(item.LinkedFile))
            {
                MessageBox.Show(this, "Ticking 'create the linked note' needs a note path — type one (e.g. Chapters\\Chapter 12.md) or use Pick note… next to the linked-note box.", "New routine", MessageBoxButtons.OK, MessageBoxIcon.Information);
                linkedBox.Focus();
                return;
            }
            if (item.Kind == "weekly" && item.DaysMask == 0)
            {
                MessageBox.Show(this, "Pick at least one weekday for a weekly routine.", "New routine", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Result = item;
            DialogResult = DialogResult.OK;
            Close();
        }

        RadioButton MakeRadio(string text, int x, int y)
        {
            return new RadioButton
            {
                Text = text,
                AutoSize = true,
                ForeColor = palette.Text,
                BackColor = palette.Panel,
                Location = new Point(x, y)
            };
        }

        static Button MakeButton(string text, NotePalette p, bool primary)
        {
            var button = new Button { Text = text, FlatStyle = FlatStyle.Flat, Height = 30 };
            button.FlatAppearance.BorderColor = p.Border;
            button.FlatAppearance.MouseOverBackColor = p.Hover;
            button.FlatAppearance.MouseDownBackColor = p.Selected;
            if (primary)
            {
                button.BackColor = p.Accent;
                button.ForeColor = p.Dark ? Color.FromArgb(25, 24, 23) : Color.FromArgb(252, 250, 244);
                button.FlatAppearance.BorderColor = p.Accent;
            }
            else
            {
                button.BackColor = p.Panel;
                button.ForeColor = p.Text;
            }
            return button;
        }
    }
}
