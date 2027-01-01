using System;
using System.Drawing;
using System.Media;
using System.Windows.Forms;

namespace Win7Note
{
    // Alarm popup for a due routine. Shown modeless and topmost so it rings even
    // when the main window is hidden in the tray; the caller reads ResultAction
    // from the FormClosed event ("done", "snooze" or "dismiss").
    public sealed class ReminderDialog : Form
    {
        readonly NotePalette palette;
        readonly Timer soundTimer;
        readonly bool soundEnabled;

        public string ResultAction { get; private set; }

        public ReminderDialog(RoutineItem item, DateTime occurrence, bool soundEnabled, NotePalette palette)
        {
            this.palette = palette ?? NotePalette.Create(false);
            this.soundEnabled = soundEnabled;

            Text = "Reminder — Win7Note";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            ClientSize = new Size(512, 224);
            BackColor = this.palette.Panel;
            ForeColor = this.palette.Text;
            Font = new Font("Segoe UI", 9.5f);

            var accent = new Panel { Dock = DockStyle.Left, Width = 6, BackColor = this.palette.Accent };
            Controls.Add(accent);

            var header = new Label
            {
                Text = "It's time to write",
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = this.palette.Accent,
                AutoSize = true,
                Location = new Point(24, 18)
            };
            Controls.Add(header);

            var title = new Label
            {
                Text = item.Title ?? "",
                Font = new Font("Georgia", 16f, FontStyle.Bold),
                ForeColor = this.palette.Text,
                AutoSize = false,
                Location = new Point(24, 40),
                Size = new Size(464, 28)
            };
            Controls.Add(title);

            string when = item.IsAllDay
                ? "All day today"
                : "Scheduled " + occurrence.ToString("dddd, MMMM d") + " at " + occurrence.ToString("HH:mm") + (item.UseInkstoneTime ? " your time (Inkstone GMT+8)" : "");
            var whenLabel = new Label
            {
                Text = when + (item.HasReminder && item.ReminderLeadMinutes > 0 ? "  ·  reminder " + RoutineSchedule.LeadLabel(item.ReminderLeadMinutes).ToLowerInvariant() : ""),
                ForeColor = this.palette.Muted,
                AutoSize = true,
                Location = new Point(25, 74)
            };
            Controls.Add(whenLabel);

            if (!string.IsNullOrWhiteSpace(item.Notes))
            {
                var notes = new Label
                {
                    Text = item.Notes,
                    ForeColor = this.palette.Text,
                    AutoSize = false,
                    Location = new Point(25, 100),
                    Size = new Size(464, 44)
                };
                Controls.Add(notes);
            }

            string detail = RoutineSchedule.DetailLabel(item, false);
            if (!string.IsNullOrWhiteSpace(detail))
            {
                bool hasNotes = !string.IsNullOrWhiteSpace(item.Notes);
                Controls.Add(new Label
                {
                    Text = detail,
                    ForeColor = this.palette.Muted,
                    AutoSize = false,
                    Location = new Point(25, hasNotes ? 148 : 100),
                    Size = new Size(464, 18)
                });
                if (hasNotes) ClientSize = new Size(512, 254);
            }

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = this.palette.Panel };
            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = 484,
                Padding = new Padding(8, 12, 12, 8),
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = this.palette.Panel
            };
            var doneButton = MakeButton("Done — mark complete", true);
            doneButton.Click += delegate { ResultAction = "done"; DialogResult = DialogResult.OK; Close(); };
            var snoozeButton = MakeButton("Snooze 5 min", false);
            snoozeButton.Click += delegate { ResultAction = "snooze"; DialogResult = DialogResult.OK; Close(); };
            var dismissButton = MakeButton("Dismiss", false);
            dismissButton.Click += delegate { ResultAction = "dismiss"; DialogResult = DialogResult.OK; Close(); };
            var startButton = MakeButton("Start writing", false);
            startButton.Click += delegate { ResultAction = "start"; DialogResult = DialogResult.OK; Close(); };
            buttons.Controls.Add(doneButton);
            buttons.Controls.Add(snoozeButton);
            buttons.Controls.Add(dismissButton);
            buttons.Controls.Add(startButton);
            footer.Controls.Add(buttons);
            Controls.Add(footer);
            AcceptButton = doneButton;

            soundTimer = new Timer { Interval = 2600 };
            soundTimer.Tick += delegate { try { SystemSounds.Exclamation.Play(); } catch { } };
            Shown += delegate
            {
                Activate();
                if (soundEnabled)
                {
                    try { SystemSounds.Exclamation.Play(); } catch { }
                    soundTimer.Start();
                }
            };
            FormClosed += delegate { soundTimer.Stop(); soundTimer.Dispose(); };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && soundTimer != null) soundTimer.Dispose();
            base.Dispose(disposing);
        }

        Button MakeButton(string text, bool primary)
        {
            var button = new Button { Text = text, FlatStyle = FlatStyle.Flat, Height = 30, AutoSize = true, Padding = new Padding(10, 0, 10, 0) };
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
