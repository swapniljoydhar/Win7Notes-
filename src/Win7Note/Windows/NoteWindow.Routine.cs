using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace Win7Note
{
    // Calendar/routine engine: loads the routines file, polls for due alarms on a
    // timer, rings them (popup + tray balloon + optional sound), and tracks the
    // next session for the status bar.
    public sealed partial class NoteWindow
    {
        readonly List<RoutineItem> routines = new List<RoutineItem>();
        readonly Dictionary<string, DateTime> snoozedAlarms = new Dictionary<string, DateTime>();
        Timer routineTimer;
        ReminderDialog activeReminder;
        string nextStatusCacheText = "";
        readonly TtlCache nextStatusCache = new TtlCache(30);

        void InitRoutines()
        {
            try { routines.Clear(); routines.AddRange(RoutineStore.Load(dataDirectory)); } catch { }
            routineTimer = new Timer { Interval = 15000 };
            routineTimer.Tick += delegate { CheckRoutineAlarms(); };
            routineTimer.Start();
            RefreshWriterZoneAgenda();
        }

        bool routineSaveFailed;

        void PersistRoutines()
        {
            try
            {
                RoutineStore.Save(dataDirectory, routines);
                routineSaveFailed = false;
            }
            catch (Exception ex)
            {
                // Never fail silently: routines are the user's schedule — a save
                // that cannot land must be visible, or the calendar lies after
                // restart. Warn once per failure episode, not on every change.
                if (!routineSaveFailed)
                {
                    routineSaveFailed = true;
                    ShowStatusMessage("Could not save routines: " + ex.Message + " — changes will be lost when Win7Note closes.");
                }
            }
            nextStatusCache.Invalidate();
            RefreshWriterZoneAgenda();
        }

        void OpenCalendar()
        {
            if (!Visible) ShowMainWindow();
            RoutineItem sessionToStart = null;
            DateTime sessionOccurrence = DateTime.MinValue;
            using (var dialog = new CalendarDialog(routines, palette, PersistRoutines, PathSafety.NormalizeRoot(settings.NotesFolder)))
            {
                dialog.ShowDialog(this);
                sessionToStart = dialog.SessionToStart;
                sessionOccurrence = dialog.SessionOccurrence;
            }
            RefreshWriterZoneAgenda();
            nextStatusCache.Invalidate();
            UpdateStatus();
            if (sessionToStart != null)
                StartRoutineSession(sessionToStart, sessionOccurrence, sessionToStart.GoalWords > 0 || sessionToStart.SprintMinutes > 0);
        }

        void CheckRoutineAlarms()
        {
            if (settings == null || !settings.RemindersEnabled) return;
            if (activeReminder != null) return;
            DateTime now = DateTime.Now;
            foreach (RoutineItem item in routines)
            {
                string key = RoutineSchedule.DueAlarmKey(item, now);
                if (key == null) continue;
                DateTime until;
                if (snoozedAlarms.TryGetValue(key, out until) && until > now) continue;
                FireAlarm(item, key, now);
                break;
            }
        }

        void FireAlarm(RoutineItem item, string key, DateTime now)
        {
            DateTime occurrence = RoutineSchedule.OccurrenceForKey(item, key);
            if (item.FiredKeys == null) item.FiredKeys = new List<string>();
            if (!item.FiredKeys.Contains(key)) item.FiredKeys.Add(key);
            while (item.FiredKeys.Count > 500) item.FiredKeys.RemoveAt(0);
            PersistRoutines();

            if (trayIcon != null)
            {
                try { trayIcon.ShowBalloonTip(5000, "Win7Note reminder", item.Title, ToolTipIcon.Info); } catch { }
            }

            var dialog = new ReminderDialog(item, occurrence == DateTime.MinValue ? now : occurrence, settings.ReminderSound, palette);
            activeReminder = dialog;
            dialog.FormClosed += delegate(object sender, FormClosedEventArgs e)
            {
                string action = dialog.ResultAction;
                activeReminder = null;
                if (action == "done" && occurrence != DateTime.MinValue)
                {
                    item.MarkDone(occurrence, true);
                    PersistRoutines();
                }
                else if (action == "start" && occurrence != DateTime.MinValue)
                {
                    StartRoutineSession(item, occurrence, true);
                }
                else if (action == "snooze")
                {
                    snoozedAlarms[key] = DateTime.Now.AddMinutes(5);
                }
                dialog.Dispose();
                nextStatusCache.Invalidate();
                UpdateStatus();
                CheckRoutineAlarms();
            };
            dialog.Show(this);
        }

        // Cached (30 s) "next session" readout for the status bar.
        string UpdateNextRoutineStatus(bool force)
        {
            if (!force && nextStatusCache.IsFresh)
                return nextStatusCacheText;
            DateTime now = DateTime.Now;
            string text = "";
            if (settings != null && settings.RemindersEnabled)
            {
                DateTime? when;
                RoutineItem nextItem = RoutineSchedule.NextItem(routines, now, out when);
                if (nextItem != null && when.HasValue)
                    text = "Next: " + nextItem.Title + " · " + RoutineSchedule.FormatWhen(when.Value, now);
            }
            nextStatusCacheText = text;
            nextStatusCache.Store();
            return text;
        }

        void JumpToHeadingPalette()
        {
            if (tocEntries == null || tocEntries.Count == 0)
            {
                ShowStatusMessage("No headings in this document yet — add # Title lines (or Chapter lines) first.");
                return;
            }
            using (var dialog = new JumpToHeadingDialog(tocEntries, palette))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                int index = dialog.SelectedEntryIndex;
                if (index < 0 || index >= tocEntries.Count) return;
                JumpToHeading(index);
                if (documentViewOn) ScrollDocToEntry(index, false);
            }
        }
    }
}
