using System;
using System.Collections.Generic;

namespace Win7Note
{
    // One writer's routine entry: a one-off date, a daily habit or a weekly slot,
    // with a time of day and how early its alarm should ring.
    public sealed class RoutineItem
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Notes { get; set; }
        // "once" (single Date), "daily", or "weekly" (DaysMask).
        public string Kind { get; set; }
        // yyyy-MM-dd; only for Kind == "once".
        public string Date { get; set; }
        // Bitmask over DayOfWeek: Sunday = 1<<0, Monday = 1<<1, ... Saturday = 1<<6.
        public int DaysMask { get; set; }
        // Minutes since midnight, or -1 for all-day (alarms then use 09:00 as the start).
        public int Minutes { get; set; }
        // Minutes before the start to ring; -1 = no reminder, 0 = at the start time.
        public int ReminderLeadMinutes { get; set; }
        public bool Enabled { get; set; }
        // Note this routine opens (full path, or relative to the notebooks folder with '/').
        public string LinkedFile { get; set; }
        // Create the linked note (with a starter page) when a session starts and it is missing.
        public bool EnsureLinkedNote { get; set; }
        // Words to write during this routine's session in its note; 0 = no goal.
        public int GoalWords { get; set; }
        // Sprint length for this routine's sessions; 0 = use the global sprint setting.
        public int SprintMinutes { get; set; }
        // Treat the start time as Inkstone/Webnovel time (fixed GMT+8); alarms
        // then ring at the matching local time.
        public bool UseInkstoneTime { get; set; }
        // yyyy-MM-dd dates on which this routine was marked done.
        public List<string> DoneDates { get; set; }
        // Alarm keys already fired (persisted so a restart does not re-ring the same alarm).
        public List<string> FiredKeys { get; set; }
        // Source event identity for .ics imports (Google Calendar UID, plus
        // "|yyyyMMddTHHmmss" for expanded occurrences and "|R..." for
        // recurrence exceptions). Empty for routines created locally.
        // Re-importing the same .ics updates these instead of duplicating.
        public string ExternalId { get; set; }

        public RoutineItem()
        {
            Id = Guid.NewGuid().ToString("N");
            Title = "";
            Notes = "";
            Kind = "weekly";
            Date = "";
            DaysMask = (1 << 1) | (1 << 2) | (1 << 3) | (1 << 4) | (1 << 5); // Mon-Fri
            Minutes = 9 * 60;
            ReminderLeadMinutes = 15;
            Enabled = true;
            LinkedFile = "";
            EnsureLinkedNote = false;
            GoalWords = 0;
            SprintMinutes = 0;
            UseInkstoneTime = false;
            DoneDates = new List<string>();
            FiredKeys = new List<string>();
            ExternalId = "";
        }

        public bool IsAllDay { get { return Minutes < 0; } }

        public bool HasReminder { get { return ReminderLeadMinutes >= 0; } }

        public bool IsDone(DateTime date)
        {
            return DoneDates != null && DoneDates.Contains(date.ToString("yyyy-MM-dd"));
        }

        public void MarkDone(DateTime date, bool done)
        {
            if (DoneDates == null) DoneDates = new List<string>();
            string key = date.ToString("yyyy-MM-dd");
            if (done)
            {
                if (!DoneDates.Contains(key)) DoneDates.Add(key);
            }
            else DoneDates.Remove(key);
        }

        public RoutineItem Clone()
        {
            return new RoutineItem
            {
                Id = Id,
                Title = Title,
                Notes = Notes,
                Kind = Kind,
                Date = Date,
                DaysMask = DaysMask,
                Minutes = Minutes,
                ReminderLeadMinutes = ReminderLeadMinutes,
                Enabled = Enabled,
                LinkedFile = LinkedFile ?? "",
                EnsureLinkedNote = EnsureLinkedNote,
                GoalWords = GoalWords,
                SprintMinutes = SprintMinutes,
                UseInkstoneTime = UseInkstoneTime,
                DoneDates = DoneDates == null ? new List<string>() : new List<string>(DoneDates),
                FiredKeys = FiredKeys == null ? new List<string>() : new List<string>(FiredKeys),
                ExternalId = ExternalId ?? ""
            };
        }
    }
}
