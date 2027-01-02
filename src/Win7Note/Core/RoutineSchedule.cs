using System;
using System.Collections.Generic;
using System.IO;

namespace Win7Note
{
    // Pure scheduling maths behind the calendar/alarms: which dates a routine
    // occurs on, when its alarm fires, and what is due right now.
    public static class RoutineSchedule
    {
        public const int AllDayMinutes = 9 * 60;
        public static readonly int[] LeadOptions = { -1, 0, 5, 10, 15, 30, 60, 120, 1440 };
        static readonly string[] DayNames = { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };

        public static string DayName(DayOfWeek day)
        {
            return DayNames[(int)day];
        }

        public static int MaskFor(DayOfWeek day)
        {
            return 1 << (int)day;
        }

        public static string LeadLabel(int leadMinutes)
        {
            if (leadMinutes < 0) return "No reminder";
            if (leadMinutes == 0) return "At start time";
            if (leadMinutes < 60) return leadMinutes + " min before";
            if (leadMinutes < 1440) return (leadMinutes / 60) + (leadMinutes == 60 ? " hour before" : " hours before");
            return "1 day before";
        }

        public static DateTime? OnceDate(RoutineItem item)
        {
            if (item == null || item.Kind != "once" || string.IsNullOrEmpty(item.Date)) return null;
            DateTime parsed;
            if (!DateTime.TryParseExact(item.Date, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out parsed)) return null;
            return parsed.Date;
        }

        static DateTime StartOf(RoutineItem item, DateTime date)
        {
            // Clamp to a sane time-of-day: a corrupt/hand-edited item must not be
            // able to push AddMinutes past DateTime.MaxValue and throw.
            int minutes = Math.Max(0, Math.Min(1439, item.IsAllDay ? AllDayMinutes : item.Minutes));
            DateTime day = date.Date;
            return day > DateTime.MaxValue.AddMinutes(-minutes) ? DateTime.MaxValue : day.AddMinutes(minutes);
        }

        static bool RawOccurs(RoutineItem item, DateTime date)
        {
            if (item == null) return false;
            if (item.Kind == "once")
            {
                DateTime? once = OnceDate(item);
                return once.HasValue && once.Value == date.Date;
            }
            if (item.Kind == "daily") return true;
            if (item.Kind == "weekly") return (item.DaysMask & MaskFor(date.DayOfWeek)) != 0;
            return false;
        }

        // Converts a wall-clock occurrence to the local DateTime it happens at.
        // Inkstone-time routines store their start as a GMT+8 wall clock, so
        // 12:00 there rings at the matching local time here.
        public static DateTime ToLocalOccurrence(RoutineItem item, DateTime occurrenceWall)
        {
            if (item == null || !item.UseInkstoneTime) return occurrenceWall;
            return InkstoneToLocal(occurrenceWall);
        }

        public static DateTime InkstoneToLocal(DateTime inkstoneWall)
        {
            DateTime utc = DateTime.SpecifyKind(inkstoneWall, DateTimeKind.Unspecified).AddHours(-8);
            DateTime local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZoneInfo.Local);
            return DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        }

        public static string OccurrenceTimeLabel(RoutineItem item, DateTime localOccurrence)
        {
            if (item == null || item.IsAllDay) return "All day";
            return localOccurrence.ToString("HH:mm");
        }

        public static bool OccursOn(RoutineItem item, DateTime date)
        {
            if (item == null || !item.Enabled) return false;
            return OccurrencesBetween(item, date, date).Count > 0;
        }

        // Enabled-agnostic occurrence test used for calendar bolding of disabled items.
        public static bool OccursOnIgnoringEnabled(RoutineItem item, DateTime date)
        {
            if (item == null) return false;
            bool wasEnabled = item.Enabled;
            item.Enabled = true;
            bool result = OccursOn(item, date);
            item.Enabled = wasEnabled;
            return result;
        }

        public static List<DateTime> OccurrencesBetween(RoutineItem item, DateTime fromDate, DateTime toDate)
        {
            var result = new List<DateTime>();
            if (item == null) return result;
            // Clamp absurd ranges (corrupt items, far-future queries): materialize
            // at most ~10 years of days, and never walk past DateTime bounds.
            DateTime from = fromDate.Date;
            DateTime to = toDate.Date;
            if (to < from) return result;
            DateTime maxTo = from > DateTime.MaxValue.AddDays(-3661) ? DateTime.MaxValue.Date : from.AddDays(3660);
            if (to > maxTo) to = maxTo;
            if (!item.UseInkstoneTime)
            {
                DateTime day = from;
                while (true)
                {
                    if (RawOccurs(item, day)) result.Add(StartOf(item, day));
                    if (day >= to) break;
                    day = day.AddDays(1);
                }
                return result;
            }
            // Inkstone-time: walk GMT+8 dates around the local range and keep
            // the occurrences whose converted local time falls inside it.
            DateTime inkDay = from > DateTime.MinValue.AddDays(2) ? from.AddDays(-2) : from;
            DateTime inkLast = to < DateTime.MaxValue.AddDays(-2) ? to.AddDays(2) : to;
            if (inkLast < inkDay) inkLast = inkDay;
            while (true)
            {
                if (RawOccurs(item, inkDay))
                {
                    DateTime local = ToLocalOccurrence(item, StartOf(item, inkDay));
                    if (local.Date >= from && local.Date <= to) result.Add(local);
                }
                if (inkDay >= inkLast) break;
                inkDay = inkDay.AddDays(1);
            }
            result.Sort();
            return result;
        }

        public static DateTime? NextOccurrence(RoutineItem item, DateTime from)
        {
            if (item == null) return null;
            if (item.UseInkstoneTime)
            {
                if (item.Kind == "once")
                {
                    DateTime? once = OnceDate(item);
                    if (!once.HasValue) return null;
                    DateTime localOnce = ToLocalOccurrence(item, StartOf(item, once.Value));
                    return localOnce >= from ? localOnce : (DateTime?)null;
                }
                DateTime best = DateTime.MaxValue;
                bool found = false;
                DateTime inkStart = from.Date.AddDays(-2);
                for (int i = 0; i < 374; i++)
                {
                    DateTime day = inkStart.AddDays(i);
                    if (!RawOccurs(item, day)) continue;
                    DateTime local = ToLocalOccurrence(item, StartOf(item, day));
                    if (local >= from && local < best)
                    {
                        best = local;
                        found = true;
                    }
                }
                return found ? best : (DateTime?)null;
            }
            if (item.Kind == "once")
            {
                DateTime? once = OnceDate(item);
                if (!once.HasValue) return null;
                DateTime start = StartOf(item, once.Value);
                return start >= from ? start : (DateTime?)null;
            }
            // Daily/weekly routines always recur within a week; scan a year for safety.
            for (int i = 0; i < 370; i++)
            {
                DateTime day = from.Date.AddDays(i);
                if (!OccursOn(item, day)) continue;
                DateTime start = StartOf(item, day);
                if (start >= from) return start;
            }
            return null;
        }

        public static DateTime? NextOccurrence(IEnumerable<RoutineItem> items, DateTime from)
        {
            DateTime? best = null;
            if (items == null) return null;
            foreach (RoutineItem item in items)
            {
                if (item == null || !item.Enabled) continue;
                DateTime? next = NextOccurrence(item, from);
                if (next.HasValue && (!best.HasValue || next.Value < best.Value)) best = next;
            }
            return best;
        }

        public static RoutineItem NextItem(IEnumerable<RoutineItem> items, DateTime from, out DateTime? when)
        {
            when = null;
            RoutineItem bestItem = null;
            if (items == null) return null;
            foreach (RoutineItem item in items)
            {
                if (item == null || !item.Enabled) continue;
                DateTime? next = NextOccurrence(item, from);
                if (next.HasValue && (!when.HasValue || next.Value < when.Value))
                {
                    when = next;
                    bestItem = item;
                }
            }
            return bestItem;
        }

        public static DateTime? FireTime(RoutineItem item, DateTime occurrenceStart)
        {
            if (item == null || !item.HasReminder) return null;
            return occurrenceStart.AddMinutes(-item.ReminderLeadMinutes);
        }

        public static string AlarmKey(RoutineItem item, DateTime occurrenceStart)
        {
            return (item.Id ?? "") + "|" + occurrenceStart.ToString("yyyyMMddHHmm") + "|" + item.ReminderLeadMinutes;
        }

        // Returns the alarm key when an occurrence's reminder has come due at 'now'
        // (fire time reached, 15-minute grace after the start, not done, not yet fired).
        public static string DueAlarmKey(RoutineItem item, DateTime now)
        {
            if (item == null || !item.Enabled || !item.HasReminder) return null;
            foreach (DateTime start in OccurrencesBetween(item, now.Date.AddDays(-2), now.Date.AddDays(2)))
            {
                DateTime? fire = FireTime(item, start);
                if (!fire.HasValue) continue;
                if (now < fire.Value) continue;
                if (now > start.AddMinutes(15)) continue;
                if (item.IsDone(start.Date)) continue;
                string key = AlarmKey(item, start);
                if (item.FiredKeys != null && item.FiredKeys.Contains(key)) continue;
                return key;
            }
            return null;
        }

        public static DateTime OccurrenceForKey(RoutineItem item, string key)
        {
            // Keys embed yyyyMMddHHmm of the occurrence start.
            if (item == null || string.IsNullOrEmpty(key)) return DateTime.MinValue;
            string[] parts = key.Split('|');
            if (parts.Length < 2) return DateTime.MinValue;
            DateTime parsed;
            if (!DateTime.TryParseExact(parts[1], "yyyyMMddHHmm", null, System.Globalization.DateTimeStyles.None, out parsed)) return DateTime.MinValue;
            return parsed;
        }

        public static string FormatWhen(DateTime when, DateTime now)
        {
            DateTime day = when.Date;
            string time = item_TimeLabel(when);
            if (day == now.Date) return "today " + time;
            if (day == now.Date.AddDays(1)) return "tomorrow " + time;
            if ((day - now.Date).TotalDays < 7) return DayName(day.DayOfWeek).Substring(0, 3) + " " + time;
            return when.ToString("MMM d") + " " + time;
        }

        static string item_TimeLabel(DateTime when)
        {
            int minutes = when.Hour * 60 + when.Minute;
            return (minutes / 60).ToString("D2") + ":" + (minutes % 60).ToString("D2");
        }

        // Stores a linked note relative to the notebooks folder when possible, so
        // routines keep working if the whole folder is moved to another machine.
        public static string RelativeLinkedPath(string notesRoot, string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath)) return "";
            string root = PathSafety.NormalizeRoot(notesRoot);
            string full = PathSafety.NormalizeRoot(fullPath);
            if (root.Length == 0 || full.Length == 0) return fullPath;
            string prefix = root + System.IO.Path.DirectorySeparatorChar;
            if (full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return full.Substring(prefix.Length).Replace(System.IO.Path.DirectorySeparatorChar, '/');
            return fullPath;
        }

        public static string ResolveLinkedPath(string notesRoot, string linkedFile)
        {
            if (string.IsNullOrEmpty(linkedFile)) return "";
            if (System.IO.Path.IsPathRooted(linkedFile)) return linkedFile;
            string root = PathSafety.NormalizeRoot(notesRoot);
            if (root.Length == 0) return linkedFile;
            return System.IO.Path.Combine(root, linkedFile.Replace('/', System.IO.Path.DirectorySeparatorChar));
        }

        // A routine can be "started" (from its alarm, the calendar or the zone)
        // when it opens a note and/or carries a word goal or sprint override.
        public static bool CanStartSession(RoutineItem item)
        {
            return item != null && (item.GoalWords > 0 || item.SprintMinutes > 0 || !string.IsNullOrWhiteSpace(item.LinkedFile));
        }

        public static int GoalPercent(int goalWords, int wordsWritten)
        {
            if (goalWords <= 0 || wordsWritten <= 0) return 0;
            return Math.Min(100, (int)Math.Round(100.0 * wordsWritten / goalWords));
        }

        // One-line summary of a routine's alarm/goal/sprint/linked note, used in
        // the calendar agenda, the reminder popup and the Writer's Zone.
        public static string DetailLabel(RoutineItem item)
        {
            return DetailLabel(item, true);
        }

        public static string DetailLabel(RoutineItem item, bool includeAlarm)
        {
            if (item == null) return "";
            var parts = new List<string>();
            if (includeAlarm && item.HasReminder) parts.Add("Alarm: " + LeadLabel(item.ReminderLeadMinutes).ToLowerInvariant());
            if (item.UseInkstoneTime) parts.Add(item.IsAllDay ? "Inkstone time (GMT+8)" : "Inkstone time " + TimeLabel(item));
            if (item.GoalWords > 0) parts.Add(item.GoalWords.ToString("N0") + "-word goal");
            if (item.SprintMinutes > 0) parts.Add(item.SprintMinutes + "-min sprint");
            if (!string.IsNullOrWhiteSpace(item.LinkedFile))
            {
                string fileName = Path.GetFileName(item.LinkedFile.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar));
                if (fileName.Length > 0)
                    parts.Add("Opens " + fileName + (item.EnsureLinkedNote ? " (creates if missing)" : ""));
            }
            return string.Join(" · ", parts.ToArray());
        }

        // Starter page for a linked note a routine creates on its first session.
        public static string LinkedNoteStarter(RoutineItem item, string linkedPath, DateTime occurrence)
        {
            string normalized = (linkedPath ?? "").Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            string title = Path.GetFileNameWithoutExtension(normalized);
            if (string.IsNullOrWhiteSpace(title)) title = "Chapter";
            string goalLine = item != null && item.GoalWords > 0 ? "Session goal: " + item.GoalWords.ToString("N0") + " words\n" : "";
            string sprintLine = item != null && item.SprintMinutes > 0 ? "Sprint: " + item.SprintMinutes + "-minute session\n" : "";
            return "# " + title + "\n\n"
                + "Project: [[Story Bible]]\n\n"
                + "Started from routine: " + (item == null ? "" : (item.Title ?? "")) + " — " + occurrence.ToString("dddd, MMMM d, yyyy") + "\n"
                + goalLine + sprintLine
                + "\n## Session notes\n\n";
        }

        public static string TimeLabel(RoutineItem item)
        {
            if (item == null || item.IsAllDay) return "All day";
            int m = item.Minutes;
            return (m / 60).ToString("D2") + ":" + (m % 60).ToString("D2");
        }
    }
}
