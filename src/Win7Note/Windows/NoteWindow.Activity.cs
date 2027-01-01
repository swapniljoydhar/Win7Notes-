using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Win7Note
{
    // Writing rhythm + routine sessions:
    // - every net word added/removed in any tab is credited to today's activity
    //   history (baselines are seeded when a tab is first created, so merely
    //   opening a long chapter never counts as "writing" it);
    // - starting a routine session opens (or creates) its linked note, applies
    //   the routine's sprint length, and tracks its word goal in this note.
    public sealed partial class NoteWindow
    {
        Dictionary<string, int> writingDays = new Dictionary<string, int>();
        readonly Dictionary<string, int> activityBaselines = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        bool writingActivityDirty;

        string routineSessionId;
        DateTime routineSessionDate;
        string routineSessionTitle;
        int routineSessionGoalWords;
        int routineSessionStartWords;
        NoteDocument routineSessionDocument;
        bool routineSessionCelebrated;

        void InitWritingActivity()
        {
            try { writingDays = WritingActivityStore.Load(dataDirectory); }
            catch { writingDays = new Dictionary<string, int>(); }
        }

        static string ActivityKey(NoteDocument doc)
        {
            if (doc == null) return "";
            if (!string.IsNullOrEmpty(doc.Id)) return "id:" + doc.Id;
            if (!string.IsNullOrEmpty(doc.FilePath)) return "path:" + PathSafety.NormalizeRoot(doc.FilePath);
            return "title:" + (doc.ScratchTitle ?? "");
        }

        void SeedActivityBaseline(NoteDocument doc)
        {
            if (doc == null) return;
            try { activityBaselines[ActivityKey(doc)] = doc.WordCount; }
            catch { }
        }

        void TrackWritingActivity()
        {
            TrackWritingActivity(current);
        }

        void TrackWritingActivity(NoteDocument doc)
        {
            if (doc == null) return;
            try
            {
                string key = ActivityKey(doc);
                int words = doc.WordCount;
                int baseline;
                if (!activityBaselines.TryGetValue(key, out baseline))
                {
                    activityBaselines[key] = words; // safety net: AddDocument normally seeds this
                    return;
                }
                activityBaselines[key] = words;
                int delta = words - baseline;
                if (delta == 0) return;
                string day = WritingActivity.Key(DateTime.Today);
                int existing;
                writingDays.TryGetValue(day, out existing);
                writingDays[day] = existing + delta;
                writingActivityDirty = true;
                sessionDirty = true;
                RefreshWriterZoneActivity();
                if (routineSessionGoalWords > 0) RefreshWriterZoneSprint();
            }
            catch { }
        }

        void SaveWritingActivityIfDirty()
        {
            if (!writingActivityDirty) return;
            try
            {
                WritingActivityStore.Save(dataDirectory, writingDays);
                writingActivityDirty = false;
            }
            catch { }
        }

        void RefreshWriterZoneActivity()
        {
            if (zoneActivityText == null || settings == null) return;
            try
            {
                int goal = settings.DailyWordGoal;
                int today = WritingActivity.WordsOn(writingDays, DateTime.Today);
                string text = today.ToString("N0") + " words written today";
                if (goal > 0) text += "  ·  " + today.ToString("N0") + " / " + goal.ToString("N0");
                zoneActivityText.Text = text;
                if (zoneActivityBar != null)
                {
                    zoneActivityBar.Maximum = Math.Max(1, goal);
                    zoneActivityBar.Value = goal > 0 ? Math.Min(zoneActivityBar.Maximum, today) : 0;
                    zoneActivityBar.Visible = goal > 0;
                }
                int streak = WritingActivity.Streak(writingDays, DateTime.Today, goal);
                int week = WritingActivity.TotalLastDays(writingDays, DateTime.Today, 7);
                if (zoneActivityDetail != null)
                {
                    zoneActivityDetail.Text = "Streak: " + streak + (streak == 1 ? " day" : " days") +
                        "  ·  Last 7 days: " + week.ToString("N0") + " words" +
                        (goal > 0 ? "" : "  ·  set a daily goal to grow the streak");
                }
                if (zoneActivityBars != null) zoneActivityBars.Invalidate();
            }
            catch { }
        }

        void DrawActivityBars(object sender, PaintEventArgs e)
        {
            Panel panel = sender as Panel;
            if (panel == null || palette == null) return;
            try
            {
                var values = WritingActivity.LastDays(writingDays, DateTime.Today, 7);
                int goal = settings == null ? 0 : settings.DailyWordGoal;
                int max = Math.Max(1, goal);
                foreach (int value in values) if (value > max) max = value;
                int width = Math.Max(7, panel.Width);
                int height = Math.Max(10, panel.Height);
                int slot = width / 7;
                int barWidth = Math.Max(6, slot - 10);
                int baselineY = height - 3;
                using (var baselinePen = new Pen(palette.Border, 1f))
                    e.Graphics.DrawLine(baselinePen, 2, baselineY, width - 2, baselineY);
                for (int i = 0; i < values.Count; i++)
                {
                    int value = values[i];
                    int barHeight = value <= 0 ? 2 : Math.Max(2, (int)Math.Round((height - 8) * value / (double)max));
                    int x = i * slot + (slot - barWidth) / 2;
                    int y = baselineY - barHeight;
                    using (var brush = new SolidBrush(i == values.Count - 1 ? palette.Accent : palette.Muted))
                        e.Graphics.FillRectangle(brush, x, y, barWidth, barHeight);
                }
            }
            catch { }
        }

        void PromptDailyWordGoal()
        {
            string input = InputPromptDialog.Ask(this, "Daily word goal",
                "Words to write each day to keep your streak alive (enter 0 and any writing day counts):",
                (settings == null ? 500 : settings.DailyWordGoal).ToString(), palette);
            if (input == null) return;
            string cleaned = input.Trim().Replace(",", "").Replace(" ", "");
            int value;
            if (!int.TryParse(cleaned, out value) || value < 0 || value > 100000)
            {
                MessageBox.Show(this, "Enter a whole number between 0 and 100,000.", "Daily word goal", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            settings.DailyWordGoal = value;
            sessionDirty = true;
            RefreshWriterZoneActivity();
            ShowStatusMessage(value > 0
                ? "Daily goal set to " + value.ToString("N0") + " words."
                : "Daily goal off — any writing day counts toward the streak.");
        }

        // Starts (or resumes tracking) a routine's writing session in the current
        // note. Re-starting the same routine/day keeps the original baseline so
        // progress is never lost by re-clicking.
        void BeginRoutineSession(RoutineItem item, DateTime occurrence)
        {
            if (item == null) return;
            DateTime day = occurrence.Date;
            if (item.Id == routineSessionId && day == routineSessionDate && routineSessionDocument == current)
                return;
            routineSessionId = item.Id ?? "";
            routineSessionDate = day;
            routineSessionTitle = item.Title ?? "";
            routineSessionGoalWords = Math.Max(0, item.GoalWords);
            routineSessionStartWords = current == null ? 0 : current.WordCount;
            routineSessionDocument = current;
            routineSessionCelebrated = false;
        }

        int RoutineSessionDelta()
        {
            if (routineSessionDocument == null || current != routineSessionDocument) return 0;
            return Math.Max(0, current.WordCount - routineSessionStartWords);
        }

        // Opens/creates the routine's linked note, applies its sprint length and
        // word goal, and optionally starts the sprint. Returns false when the
        // routine has no session plan (no linked note, goal or sprint override).
        bool StartRoutineSession(RoutineItem item, DateTime occurrence, bool startSprint)
        {
            if (item == null || !RoutineSchedule.CanStartSession(item)) return false;
            try
            {
                if (!Visible) ShowMainWindow();

                if (!string.IsNullOrWhiteSpace(item.LinkedFile))
                {
                    string root = settings == null ? "" : PathSafety.NormalizeRoot(settings.NotesFolder);
                    string path = RoutineSchedule.ResolveLinkedPath(root, item.LinkedFile);
                    if (!string.IsNullOrEmpty(path))
                    {
                        string full = PathSafety.NormalizeRoot(path);
                        if (File.Exists(full))
                        {
                            OpenFile(full);
                        }
                        else if (item.EnsureLinkedNote)
                        {
                            if (root.Length > 0 && PathSafety.IsWithin(root, full, false))
                            {
                                string directory = Path.GetDirectoryName(full);
                                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                                if (!File.Exists(full))
                                    SessionStore.WriteAtomic(full, RoutineSchedule.LinkedNoteStarter(item, full, occurrence));
                                RefreshTree();
                                OpenFile(full);
                                ShowStatusMessage("Created linked note " + Path.GetFileName(full) + " from routine \"" + (item.Title ?? "") + "\".");
                            }
                            else
                            {
                                MessageBox.Show(this, "This routine's linked note (" + item.LinkedFile + ") is outside your notebooks folder, so Win7Note won't create it automatically. Re-pick the note from inside the notebooks folder in the routine editor, or create the file yourself.",
                                    "Linked note", MessageBoxButtons.OK, MessageBoxIcon.Information);
                                return true;
                            }
                        }
                        else
                        {
                            OpenFile(full); // shows the usual error for a missing file
                        }
                        if (current == null || string.IsNullOrEmpty(current.FilePath) ||
                            !string.Equals(PathSafety.NormalizeRoot(current.FilePath), full, StringComparison.OrdinalIgnoreCase))
                            return true; // linked note could not be opened; don't start the session in the wrong note
                    }
                }

                if (item.SprintMinutes > 0 && !sprintRunning && sprintRemaining <= 0)
                    SetSprintMinutes(item.SprintMinutes);
                BeginRoutineSession(item, occurrence);
                if (startSprint && !sprintRunning) ToggleSprint();
                RefreshWriterZoneSprint();
                RefreshWriterZoneAgenda();
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not start the writing session.\n\n" + ex.Message, "Routine session", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return true;
            }
        }
    }
}
