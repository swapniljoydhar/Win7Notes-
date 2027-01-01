using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Win7Note
{
    public sealed class IcsImportResult
    {
        public int Added;
        public int Updated;
        public int Skipped;
        public readonly List<string> Warnings = new List<string>();

        public string SummaryText()
        {
            var sb = new StringBuilder();
            sb.Append("Added ").Append(Added).Append(Added == 1 ? " routine" : " routines");
            if (Updated > 0) sb.Append(", updated ").Append(Updated).Append(" existing (matched by Google event ID)");
            sb.Append(".");
            if (Skipped > 0) sb.Append("\nSkipped ").Append(Skipped).Append(Skipped == 1 ? " event" : " events").Append(" (cancelled or invalid).");
            foreach (string warning in Warnings)
                sb.Append("\n- ").Append(warning);
            return sb.ToString();
        }
    }

    // Imports iCalendar (.ics) files — e.g. Google Calendar's Settings →
    // Import & export → Export download — into the local routines list.
    // One-off events become dated routines, simple daily/weekly series map
    // onto native routines, and bounded or exotic recurrences are expanded
    // into dated routines (capped). Every imported routine carries the
    // Google event UID in ExternalId, so re-importing the same file updates
    // the existing routines instead of duplicating them. Local-only fields
    // (done ticks, fired alarms, linked note, word goal, sprint, enabled)
    // are preserved on update.
    public static class IcsImporter
    {
        const int MaxOccurrencesPerSeries = 1000;
        const int ExpansionHorizonYears = 10;
        const int DefaultLeadMinutes = 15;

        sealed class ImportContext
        {
            public readonly IcsImportResult Result = new IcsImportResult();
            public readonly HashSet<string> WarnedZones = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public int DefaultedReminders;

            public void Warn(string message)
            {
                if (string.IsNullOrEmpty(message)) return;
                if (Result.Warnings.Count < 20 && !Result.Warnings.Contains(message))
                    Result.Warnings.Add(message);
            }
        }

        sealed class Prop
        {
            public string Name = "";
            public string Value = "";
            public readonly Dictionary<string, string> Params = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        sealed class RawEvent
        {
            public readonly List<Prop> Props = new List<Prop>();
            public readonly List<List<Prop>> Alarms = new List<List<Prop>>();
            public Prop DtStart, DtEnd, RecurrenceId, RRule;
            public readonly List<Prop> ExDates = new List<Prop>();
            public readonly List<Prop> RDates = new List<Prop>();
            public string Uid = "", Summary = "", Description = "", Location = "", Status = "";

            public Prop First(string name)
            {
                foreach (Prop p in Props)
                    if (p.Name == name) return p;
                return null;
            }
        }

        // A parsed DTSTART/DTEND-style value: IsDate (all-day), IsUtc ('Z'),
        // Tzid (named zone) or floating local wall time.
        sealed class SpecDate
        {
            public bool IsDate, IsUtc;
            public string Tzid;
            public DateTime Wall; // digits as written (Unspecified)
        }

        struct ByDayToken
        {
            public int Ordinal; // 0 = every such weekday, >0 nth, <0 nth from end
            public DayOfWeek Day;
        }

        sealed class RRule
        {
            public string Freq = "";
            public int Interval = 1;
            public int? Count;
            public SpecDate Until;
            public readonly List<int> ByMonth = new List<int>();
            public readonly List<int> ByMonthDay = new List<int>();
            public readonly List<ByDayToken> ByDay = new List<ByDayToken>();
            public bool HasUnsupported;
        }

        public static IcsImportResult ImportInto(IList<RoutineItem> target, IEnumerable<string> icsTexts)
        {
            var ctx = new ImportContext();
            if (target == null) return ctx.Result;

            var events = new List<RawEvent>();
            if (icsTexts != null)
                foreach (string text in icsTexts)
                    events.AddRange(ParseEvents(text ?? "", ctx));

            var byExternal = new Dictionary<string, RoutineItem>(StringComparer.Ordinal);
            foreach (RoutineItem item in target)
                if (item != null && !string.IsNullOrEmpty(item.ExternalId) && !byExternal.ContainsKey(item.ExternalId))
                    byExternal[item.ExternalId] = item;

            // First pass: index masters, recurrence exceptions and cancellations.
            var mastersByUid = new Dictionary<string, RawEvent>(StringComparer.Ordinal);
            var exceptionsByUid = new Dictionary<string, List<RawEvent>>(StringComparer.Ordinal);
            var cancelledUids = new HashSet<string>(StringComparer.Ordinal);
            foreach (RawEvent ev in events)
            {
                string uid = EffectiveUid(ev);
                if (ev.RecurrenceId != null)
                {
                    List<RawEvent> list;
                    if (!exceptionsByUid.TryGetValue(uid, out list)) { list = new List<RawEvent>(); exceptionsByUid[uid] = list; }
                    list.Add(ev);
                }
                else if (!mastersByUid.ContainsKey(uid))
                {
                    mastersByUid[uid] = ev;
                }
                if (string.Equals(ev.Status, "CANCELLED", StringComparison.OrdinalIgnoreCase) && ev.RecurrenceId == null)
                    cancelledUids.Add(uid);
            }

            // Second pass: emit routines.
            foreach (RawEvent ev in events)
            {
                string uid = EffectiveUid(ev);
                if (string.Equals(ev.Status, "CANCELLED", StringComparison.OrdinalIgnoreCase))
                {
                    ctx.Result.Skipped++;
                    continue;
                }
                if (ev.RecurrenceId != null)
                {
                    if (cancelledUids.Contains(uid)) continue; // series was cancelled wholesale
                    SpecDate spec = ParseSpec(ev.DtStart, ctx);
                    if (spec == null) { ctx.Result.Skipped++; continue; }
                    SpecDate masterSpec = null;
                    RawEvent master;
                    if (mastersByUid.TryGetValue(uid, out master)) masterSpec = ParseSpec(master.DtStart, ctx);
                    string key = RecurrenceKey(ev.RecurrenceId, masterSpec ?? spec, ctx);
                    RoutineItem item = MakeOnceRoutine(ev, spec, spec.Wall, uid + "|R" + key, LeadFor(ev, ctx), ctx);
                    ApplyRoutine(item, target, byExternal, ctx);
                    continue;
                }

                if (cancelledUids.Contains(uid)) continue;

                SpecDate start = ParseSpec(ev.DtStart, ctx);
                if (start == null)
                {
                    ctx.Result.Skipped++;
                    ctx.Warn("Skipped an event with a missing/invalid start: \"" + TrimForWarning(ev.Summary) + "\".");
                    continue;
                }

                // Occurrences removed by EXDATE or overridden by an exception.
                var excludeKeys = new HashSet<string>(StringComparer.Ordinal);
                foreach (Prop ex in ev.ExDates)
                    foreach (SpecDate exSpec in ParseSpecList(ex, ctx))
                        excludeKeys.Add(Key(SpecToSeriesWall(exSpec, start, ctx)));
                List<RawEvent> exceptions;
                if (exceptionsByUid.TryGetValue(uid, out exceptions))
                    foreach (RawEvent exc in exceptions)
                        if (exc.RecurrenceId != null)
                            excludeKeys.Add(RecurrenceKey(exc.RecurrenceId, start, ctx));

                RRule rule = ev.RRule == null ? null : ParseRRule(ev.RRule.Value, ctx, ev);
                bool native = rule != null && CanMapNatively(rule, excludeKeys.Count > 0 || ev.RDates.Count > 0);
                if (rule == null)
                {
                    ApplyRoutine(MakeOnceRoutine(ev, start, start.Wall, uid, LeadFor(ev, ctx), ctx), target, byExternal, ctx);
                }
                else if (native)
                {
                    ApplyRoutine(MakeNativeRoutine(ev, start, rule, uid, LeadFor(ev, ctx), ctx), target, byExternal, ctx);
                }
                else
                {
                    ExpandSeries(ev, start, rule, excludeKeys, uid, target, byExternal, ctx);
                }
            }

            if (ctx.DefaultedReminders > 0)
                ctx.Warn(ctx.DefaultedReminders + (ctx.DefaultedReminders == 1 ? " event" : " events") +
                    " had no alarm in the .ics file and got a " + DefaultLeadMinutes + "-minute reminder instead — change anytime by editing the routine.");
            return ctx.Result;
        }

        // ---- emitting routines -------------------------------------------------

        static void ApplyRoutine(RoutineItem item, IList<RoutineItem> target, Dictionary<string, RoutineItem> byExternal, ImportContext ctx)
        {
            if (item == null) return;
            RoutineItem existing;
            if (!string.IsNullOrEmpty(item.ExternalId) && byExternal.TryGetValue(item.ExternalId, out existing))
            {
                existing.Title = item.Title;
                existing.Notes = item.Notes;
                existing.Kind = item.Kind;
                existing.Date = item.Date;
                existing.DaysMask = item.DaysMask;
                existing.Minutes = item.Minutes;
                existing.ReminderLeadMinutes = item.ReminderLeadMinutes;
                ctx.Result.Updated++;
            }
            else
            {
                target.Add(item);
                if (!string.IsNullOrEmpty(item.ExternalId)) byExternal[item.ExternalId] = item;
                ctx.Result.Added++;
            }
        }

        static RoutineItem MakeOnceRoutine(RawEvent ev, SpecDate startSpec, DateTime occurrenceWall, string externalId, int leadMinutes, ImportContext ctx)
        {
            DateTime local = WallToLocal(startSpec, occurrenceWall, ctx);
            var item = BaseRoutine(ev, externalId, leadMinutes);
            item.Kind = "once";
            item.Date = local.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            item.Minutes = startSpec.IsDate ? -1 : local.Hour * 60 + local.Minute;
            item.Notes = BuildNotes(ev, startSpec, occurrenceWall, ctx);
            return item;
        }

        static RoutineItem MakeNativeRoutine(RawEvent ev, SpecDate startSpec, RRule rule, string uid, int leadMinutes, ImportContext ctx)
        {
            var item = BaseRoutine(ev, uid, leadMinutes);
            DateTime localStart = WallToLocal(startSpec, startSpec.Wall, ctx);
            item.Minutes = startSpec.IsDate ? -1 : localStart.Hour * 60 + localStart.Minute;
            item.Notes = BuildNotes(ev, startSpec, startSpec.Wall, ctx);
            if (rule.Freq == "DAILY")
            {
                item.Kind = "daily";
            }
            else // WEEKLY
            {
                item.Kind = "weekly";
                var days = new List<DayOfWeek>();
                if (rule.ByDay.Count == 0)
                {
                    days.Add(localStart.DayOfWeek);
                }
                else
                {
                    // BYDAY is in source-wall weekdays; sample each one in the
                    // DTSTART week and convert to the local weekday it lands on.
                    DateTime weekStart = MondayOfWeek(startSpec.Wall.Date);
                    foreach (ByDayToken token in rule.ByDay)
                    {
                        DateTime sample = weekStart.AddDays(MondayOffset(token.Day)).Add(startSpec.Wall.TimeOfDay);
                        DayOfWeek localDay = WallToLocal(startSpec, sample, ctx).DayOfWeek;
                        if (!days.Contains(localDay)) days.Add(localDay);
                    }
                }
                int mask = 0;
                foreach (DayOfWeek day in days) mask |= 1 << (int)day;
                item.DaysMask = mask;
            }
            return item;
        }

        static RoutineItem BaseRoutine(RawEvent ev, string externalId, int leadMinutes)
        {
            var item = new RoutineItem();
            item.ExternalId = externalId ?? "";
            item.Title = CleanTitle(ev.Summary);
            item.ReminderLeadMinutes = leadMinutes;
            item.Enabled = true;
            item.UseInkstoneTime = false;
            return item;
        }

        static string BuildNotes(RawEvent ev, SpecDate startSpec, DateTime occurrenceWall, ImportContext ctx)
        {
            var sb = new StringBuilder();
            int durationDays = EventDurationDays(ev, startSpec, ctx);
            if (durationDays >= 2)
            {
                DateTime first = WallToLocal(startSpec, occurrenceWall, ctx).Date;
                DateTime last = first.AddDays(durationDays - 1);
                sb.Append("Google Calendar multi-day event: ").Append(first.ToString("MMM d, yyyy")).Append(" – ").Append(last.ToString("MMM d, yyyy")).Append("\n");
            }
            if (!string.IsNullOrWhiteSpace(ev.Location))
            {
                if (sb.Length > 0) sb.Append("\n");
                sb.Append("Location: ").Append(ev.Location.Trim()).Append("\n");
            }
            string description = (ev.Description ?? "").Trim();
            if (description.Length > 0)
            {
                if (sb.Length > 0) sb.Append("\n");
                sb.Append(description);
            }
            string notes = sb.ToString().Trim();
            if (notes.Length > 8000) notes = notes.Substring(0, 8000);
            return notes;
        }

        static int EventDurationDays(RawEvent ev, SpecDate startSpec, ImportContext ctx)
        {
            try
            {
                SpecDate end = ParseSpec(ev.DtEnd, ctx);
                if (end == null) return 1;
                DateTime endSeries = SpecToSeriesWall(end, startSpec, ctx);
                int days = (int)(endSeries.Date - startSpec.Wall.Date).TotalDays;
                return days < 1 ? 1 : days;
            }
            catch { return 1; }
        }

        static int LeadFor(RawEvent ev, ImportContext ctx)
        {
            foreach (List<Prop> alarm in ev.Alarms)
            {
                int? lead = ParseTriggerLead(alarm);
                if (lead.HasValue) return SnapLead(lead.Value);
            }
            ctx.DefaultedReminders++;
            return DefaultLeadMinutes;
        }

        static readonly Regex DurationPattern = new Regex(@"^(-)?P(?:(\d+)W)?(?:(\d+)D)?(?:T(?:(\d+)H)?(?:(\d+)M)?(?:(\d+)S)?)?$", RegexOptions.Compiled);

        static int? ParseTriggerLead(List<Prop> alarm)
        {
            Prop trigger = null;
            foreach (Prop p in alarm)
                if (p.Name == "TRIGGER") { trigger = p; break; }
            if (trigger == null) return null;
            string related;
            if (trigger.Params.TryGetValue("RELATED", out related) && string.Equals(related, "END", StringComparison.OrdinalIgnoreCase))
                return 0; // fires at the end in the source; closest local meaning is at start
            Match m = DurationPattern.Match((trigger.Value ?? "").Trim());
            if (!m.Success) return null;
            int minutes = 0;
            minutes += GroupInt(m, 2) * 10080;
            minutes += GroupInt(m, 3) * 1440;
            minutes += GroupInt(m, 4) * 60;
            minutes += GroupInt(m, 5);
            if (GroupInt(m, 6) >= 30) minutes += 1;
            if (m.Groups[1].Success) return Math.Max(0, Math.Min(10080, minutes));
            return 0; // positive trigger = after start; ring at start
        }

        static int GroupInt(Match m, int group)
        {
            int v;
            return m.Groups[group].Success && int.TryParse(m.Groups[group].Value, out v) ? v : 0;
        }

        static int SnapLead(int minutes)
        {
            if (minutes < 0) return -1;
            int[] options = RoutineSchedule.LeadOptions;
            int best = 0;
            int bestDiff = int.MaxValue;
            foreach (int option in options)
            {
                if (option < 0) continue;
                int diff = Math.Abs(option - minutes);
                if (diff < bestDiff) { bestDiff = diff; best = option; }
            }
            return best;
        }

        // ---- recurrence expansion ----------------------------------------------

        sealed class OccurrenceCollector
        {
            public readonly List<DateTime> Collected = new List<DateTime>();
            public int Generated;
            public bool Truncated;

            readonly HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            readonly HashSet<string> excluded;
            readonly int? count;
            readonly DateTime untilWall;
            readonly bool hasUntil;
            readonly DateTime horizonWall;

            public OccurrenceCollector(HashSet<string> excluded, int? count, SpecDate until, DateTime untilWall, DateTime horizonWall)
            {
                this.excluded = excluded ?? new HashSet<string>();
                this.count = count;
                hasUntil = until != null;
                this.untilWall = untilWall;
                this.horizonWall = horizonWall;
            }

            // Returns false when generation should stop.
            public bool Consider(DateTime candidate)
            {
                if (hasUntil && candidate > untilWall) return false;
                if (candidate > horizonWall) { Truncated = true; return false; }
                Generated++;
                string key = Key(candidate);
                if (!excluded.Contains(key) && seen.Add(key)) Collected.Add(candidate);
                if (count.HasValue && Generated >= count.Value) return false;
                if (Generated >= MaxOccurrencesPerSeries) { Truncated = true; return false; }
                return true;
            }
        }

        static void ExpandSeries(RawEvent ev, SpecDate start, RRule rule, HashSet<string> excludeKeys, string uid,
            IList<RoutineItem> target, Dictionary<string, RoutineItem> byExternal, ImportContext ctx)
        {
            DateTime startWall = start.Wall;
            DateTime untilWall = DateTime.MaxValue;
            if (rule.Until != null)
            {
                untilWall = SpecToSeriesWall(rule.Until, start, ctx);
                if (rule.Until.IsDate) untilWall = untilWall.Date.AddDays(1).AddTicks(-1);
            }
            DateTime nowWall = NowInSeriesWall(start, ctx);
            DateTime horizon = nowWall.AddYears(ExpansionHorizonYears);
            if (startWall > horizon) horizon = startWall.AddYears(ExpansionHorizonYears);

            var collector = new OccurrenceCollector(excludeKeys, rule.Count, rule.Until, untilWall, horizon);
            // DTSTART is always the first occurrence of the series.
            bool go = collector.Consider(startWall);
            if (go)
            {
                foreach (DateTime candidate in EnumerateCandidates(startWall, rule))
                {
                    if (candidate <= startWall) continue;
                    if (!collector.Consider(candidate)) break;
                }
            }

            var walls = new List<DateTime>(collector.Collected);
            foreach (Prop rdate in ev.RDates)
                foreach (SpecDate rd in ParseSpecList(rdate, ctx))
                {
                    DateTime wall = SpecToSeriesWall(rd, start, ctx);
                    if (!excludeKeys.Contains(Key(wall)) && !walls.Contains(wall)) walls.Add(wall);
                }
            walls.Sort();

            if (collector.Truncated)
                ctx.Warn("Recurring event \"" + TrimForWarning(ev.Summary) + "\" was imported occurrence-by-occurrence up to a cap — later occurrences were not imported (re-export and re-import later to extend).");

            int lead = LeadFor(ev, ctx); // once per source event, shared by every occurrence
            foreach (DateTime wall in walls)
            {
                string externalId = uid + "|" + Key(wall);
                ApplyRoutine(MakeOnceRoutine(ev, start, wall, externalId, lead, ctx), target, byExternal, ctx);
            }
        }

        static IEnumerable<DateTime> EnumerateCandidates(DateTime startWall, RRule rule)
        {
            if (rule.Freq == "DAILY") { foreach (DateTime c in DailyCandidates(startWall, rule)) yield return c; }
            else if (rule.Freq == "WEEKLY") { foreach (DateTime c in WeeklyCandidates(startWall, rule)) yield return c; }
            else if (rule.Freq == "MONTHLY") { foreach (DateTime c in MonthlyCandidates(startWall, rule)) yield return c; }
            else if (rule.Freq == "YEARLY") { foreach (DateTime c in YearlyCandidates(startWall, rule)) yield return c; }
        }

        static IEnumerable<DateTime> DailyCandidates(DateTime startWall, RRule rule)
        {
            DateTime day = startWall.Date;
            for (int i = 0; i < 200000; i++)
            {
                if (PassesDayFilters(day, rule)) yield return day.Add(startWall.TimeOfDay);
                if (day.Year >= 9000) yield break;
                DateTime next;
                if (!TryAddDays(day, rule.Interval, out next)) yield break;
                day = next;
            }
        }

        static IEnumerable<DateTime> WeeklyCandidates(DateTime startWall, RRule rule)
        {
            var days = new List<int>();
            if (rule.ByDay.Count == 0) days.Add(MondayOffset(startWall.DayOfWeek));
            else foreach (ByDayToken token in rule.ByDay)
            {
                int off = MondayOffset(token.Day);
                if (!days.Contains(off)) days.Add(off);
            }
            days.Sort();
            DateTime weekStart = MondayOfWeek(startWall.Date);
            for (int w = 0; w < 30000; w++)
            {
                DateTime baseWeek;
                if (!TryAddDays(weekStart, w * 7 * rule.Interval, out baseWeek)) yield break;
                if (baseWeek.Year >= 9000) yield break;
                foreach (int offset in days)
                {
                    DateTime date = baseWeek.AddDays(offset);
                    if (!PassesDayFilters(date, rule)) continue;
                    DateTime candidate = date.Add(startWall.TimeOfDay);
                    if (candidate >= startWall) yield return candidate;
                }
            }
        }

        static IEnumerable<DateTime> MonthlyCandidates(DateTime startWall, RRule rule)
        {
            for (int i = 0; i < 12000; i++)
            {
                int y, m;
                AddMonths(startWall.Year, startWall.Month, i * rule.Interval, out y, out m);
                if (y > 9000) yield break;
                if (rule.ByMonth.Count > 0 && !rule.ByMonth.Contains(m)) continue;
                foreach (int dayNum in MonthCandidateDays(y, m, startWall, rule))
                {
                    DateTime candidate = new DateTime(y, m, dayNum).Add(startWall.TimeOfDay);
                    if (candidate >= startWall) yield return candidate;
                }
            }
        }

        static IEnumerable<DateTime> YearlyCandidates(DateTime startWall, RRule rule)
        {
            var months = new List<int>(rule.ByMonth);
            if (months.Count == 0) months.Add(startWall.Month);
            months.Sort();
            for (int i = 0; i < 5000; i++)
            {
                int y = startWall.Year + i * rule.Interval;
                if (y > 9000) yield break;
                foreach (int m in months)
                {
                    if (m < 1 || m > 12) continue;
                    foreach (int dayNum in MonthCandidateDays(y, m, startWall, rule))
                    {
                        DateTime candidate = new DateTime(y, m, dayNum).Add(startWall.TimeOfDay);
                        if (candidate >= startWall) yield return candidate;
                    }
                }
            }
        }

        static IEnumerable<int> MonthCandidateDays(int year, int month, DateTime startWall, RRule rule)
        {
            var days = new SortedSet<int>();
            int daysInMonth = DateTime.DaysInMonth(year, month);
            if (rule.ByMonthDay.Count > 0)
            {
                foreach (int md in rule.ByMonthDay)
                {
                    int d = md > 0 ? md : daysInMonth + md + 1;
                    if (d >= 1 && d <= daysInMonth) days.Add(d);
                }
            }
            if (rule.ByDay.Count > 0)
            {
                foreach (ByDayToken token in rule.ByDay)
                {
                    var matches = new List<int>();
                    for (int d = 1; d <= daysInMonth; d++)
                        if (new DateTime(year, month, d).DayOfWeek == token.Day) matches.Add(d);
                    if (token.Ordinal == 0) foreach (int d in matches) days.Add(d);
                    else if (token.Ordinal > 0 && token.Ordinal <= matches.Count) days.Add(matches[token.Ordinal - 1]);
                    else if (token.Ordinal < 0 && -token.Ordinal <= matches.Count) days.Add(matches[matches.Count + token.Ordinal]);
                }
            }
            if (rule.ByMonthDay.Count == 0 && rule.ByDay.Count == 0)
            {
                if (startWall.Day <= daysInMonth) days.Add(startWall.Day);
            }
            foreach (int d in days) yield return d;
        }

        static bool PassesDayFilters(DateTime date, RRule rule)
        {
            if (rule.ByMonth.Count > 0 && !rule.ByMonth.Contains(date.Month)) return false;
            if (rule.ByMonthDay.Count > 0)
            {
                int daysInMonth = DateTime.DaysInMonth(date.Year, date.Month);
                bool ok = false;
                foreach (int md in rule.ByMonthDay)
                {
                    int want = md > 0 ? md : daysInMonth + md + 1;
                    if (date.Day == want) { ok = true; break; }
                }
                if (!ok) return false;
            }
            if (rule.ByDay.Count > 0 && rule.Freq == "DAILY")
            {
                bool ok = false;
                foreach (ByDayToken token in rule.ByDay)
                    if (token.Day == date.DayOfWeek) { ok = true; break; }
                if (!ok) return false;
            }
            return true;
        }

        static bool TryAddDays(DateTime from, int days, out DateTime result)
        {
            try { result = from.AddDays(days); return true; }
            catch { result = from; return false; }
        }

        static void AddMonths(int year, int month, int offset, out int y, out int m)
        {
            int total = (year * 12 + (month - 1)) + offset;
            y = total / 12;
            m = total % 12 + 1;
        }

        static int MondayOffset(DayOfWeek day)
        {
            return ((int)day + 6) % 7; // Monday = 0 .. Sunday = 6
        }

        static DateTime MondayOfWeek(DateTime date)
        {
            return date.Date.AddDays(-MondayOffset(date.DayOfWeek));
        }

        static bool CanMapNatively(RRule rule, bool hasExclusionsOrRDates)
        {
            if (rule.Interval != 1) return false;
            if (rule.Count.HasValue || rule.Until != null) return false;
            if (rule.HasUnsupported) return false;
            if (hasExclusionsOrRDates) return false;
            if (rule.Freq == "DAILY")
                return rule.ByMonth.Count == 0 && rule.ByMonthDay.Count == 0 && rule.ByDay.Count == 0;
            if (rule.Freq == "WEEKLY")
            {
                if (rule.ByMonth.Count > 0 || rule.ByMonthDay.Count > 0) return false;
                foreach (ByDayToken token in rule.ByDay)
                    if (token.Ordinal != 0) return false;
                return true;
            }
            return false;
        }

        // ---- RRULE / spec parsing ----------------------------------------------

        static RRule ParseRRule(string value, ImportContext ctx, RawEvent ev)
        {
            var rule = new RRule();
            foreach (string part in (value ?? "").Split(';'))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                string key = part.Substring(0, eq).Trim().ToUpperInvariant();
                string val = part.Substring(eq + 1).Trim();
                if (key == "FREQ") rule.Freq = val.ToUpperInvariant();
                else if (key == "INTERVAL") { int n; if (int.TryParse(val, out n) && n > 0) rule.Interval = n; }
                else if (key == "COUNT") { int n; if (int.TryParse(val, out n) && n > 0) rule.Count = n; }
                else if (key == "UNTIL") rule.Until = ParseUntil(val);
                else if (key == "BYMONTH") rule.ByMonth.AddRange(ParseIntList(val));
                else if (key == "BYMONTHDAY") rule.ByMonthDay.AddRange(ParseIntList(val));
                else if (key == "BYDAY")
                {
                    foreach (string tok in val.Split(','))
                    {
                        ByDayToken parsed;
                        if (TryParseByDay(tok, out parsed)) rule.ByDay.Add(parsed);
                    }
                }
                else if (key.StartsWith("BY")) rule.HasUnsupported = true;
            }
            if (rule.Freq.Length == 0) rule.HasUnsupported = true;
            if (rule.HasUnsupported)
                ctx.Warn("Recurring event \"" + TrimForWarning(ev.Summary) + "\" uses recurrence options Win7Note can't reproduce exactly; it was imported occurrence-by-occurrence where possible.");
            return rule;
        }

        static List<int> ParseIntList(string val)
        {
            var list = new List<int>();
            foreach (string tok in (val ?? "").Split(','))
            {
                int n;
                if (int.TryParse(tok.Trim(), out n)) list.Add(n);
            }
            return list;
        }

        static bool TryParseByDay(string token, out ByDayToken result)
        {
            result = new ByDayToken();
            string t = (token ?? "").Trim().ToUpperInvariant();
            if (t.Length < 2) return false;
            string code = t.Substring(t.Length - 2);
            int ordinal = 0;
            if (t.Length > 2)
            {
                if (!int.TryParse(t.Substring(0, t.Length - 2), out ordinal)) return false;
            }
            DayOfWeek day;
            switch (code)
            {
                case "SU": day = DayOfWeek.Sunday; break;
                case "MO": day = DayOfWeek.Monday; break;
                case "TU": day = DayOfWeek.Tuesday; break;
                case "WE": day = DayOfWeek.Wednesday; break;
                case "TH": day = DayOfWeek.Thursday; break;
                case "FR": day = DayOfWeek.Friday; break;
                case "SA": day = DayOfWeek.Saturday; break;
                default: return false;
            }
            result = new ByDayToken { Ordinal = ordinal, Day = day };
            return true;
        }

        static SpecDate ParseUntil(string value)
        {
            string v = (value ?? "").Trim();
            var spec = new SpecDate();
            if (Regex.IsMatch(v, @"^\d{8}$"))
            {
                DateTime d;
                if (!DateTime.TryParseExact(v, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return null;
                spec.IsDate = true;
                spec.Wall = d.Date;
                return spec;
            }
            bool utc = v.EndsWith("Z", StringComparison.OrdinalIgnoreCase);
            string digits = utc ? v.Substring(0, v.Length - 1) : v;
            DateTime parsed;
            if (!TryParseWallDigits(digits, out parsed)) return null;
            spec.IsUtc = utc;
            spec.Wall = parsed;
            return spec;
        }

        static bool TryParseWallDigits(string digits, out DateTime result)
        {
            string[] formats = { "yyyyMMddTHHmmss", "yyyyMMddTHHmm" };
            return DateTime.TryParseExact(digits, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out result);
        }

        static SpecDate ParseSpec(Prop prop, ImportContext ctx)
        {
            if (prop == null) return null;
            string v = (prop.Value ?? "").Trim();
            string valueType;
            prop.Params.TryGetValue("VALUE", out valueType);
            var spec = new SpecDate();
            if (string.Equals(valueType, "DATE", StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(v, @"^\d{8}$"))
            {
                DateTime d;
                if (!DateTime.TryParseExact(v, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return null;
                spec.IsDate = true;
                spec.Wall = d.Date;
                return spec;
            }
            bool utc = v.EndsWith("Z", StringComparison.OrdinalIgnoreCase);
            string digits = utc ? v.Substring(0, v.Length - 1) : v;
            DateTime wall;
            if (!TryParseWallDigits(digits, out wall)) return null;
            spec.IsUtc = utc;
            spec.Wall = wall;
            string tzid;
            if (prop.Params.TryGetValue("TZID", out tzid) && !string.IsNullOrEmpty(tzid)) spec.Tzid = tzid.Trim();
            return spec;
        }

        static List<SpecDate> ParseSpecList(Prop prop, ImportContext ctx)
        {
            var list = new List<SpecDate>();
            if (prop == null) return list;
            foreach (string part in (prop.Value ?? "").Split(','))
            {
                var clone = new Prop { Name = prop.Name, Value = part.Trim() };
                foreach (KeyValuePair<string, string> kv in prop.Params) clone.Params[kv.Key] = kv.Value;
                SpecDate parsed = ParseSpec(clone, ctx);
                if (parsed != null) list.Add(parsed);
            }
            return list;
        }

        // ---- timezone conversion ------------------------------------------------

        static readonly Dictionary<string, string> IanaToWindows = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Asia/Dhaka", "Bangladesh Standard Time" },
            { "Asia/Kolkata", "India Standard Time" },
            { "Asia/Calcutta", "India Standard Time" },
            { "Asia/Singapore", "Singapore Standard Time" },
            { "Asia/Shanghai", "China Standard Time" },
            { "Asia/Hong_Kong", "China Standard Time" },
            { "Asia/Taipei", "Taipei Standard Time" },
            { "Asia/Tokyo", "Tokyo Standard Time" },
            { "Asia/Seoul", "Korea Standard Time" },
            { "Asia/Bangkok", "SE Asia Standard Time" },
            { "Asia/Jakarta", "SE Asia Standard Time" },
            { "Asia/Kuala_Lumpur", "Singapore Standard Time" },
            { "Asia/Manila", "Singapore Standard Time" },
            { "Asia/Karachi", "Pakistan Standard Time" },
            { "Asia/Dubai", "Arabian Standard Time" },
            { "Asia/Riyadh", "Arab Standard Time" },
            { "Asia/Jerusalem", "Israel Standard Time" },
            { "Asia/Tehran", "Iran Standard Time" },
            { "Asia/Kathmandu", "Nepal Standard Time" },
            { "Asia/Almaty", "Central Asia Standard Time" },
            { "Asia/Tashkent", "West Asia Standard Time" },
            { "Australia/Sydney", "AUS Eastern Standard Time" },
            { "Australia/Melbourne", "AUS Eastern Standard Time" },
            { "Europe/London", "GMT Standard Time" },
            { "Europe/Dublin", "GMT Standard Time" },
            { "Europe/Paris", "W. Europe Standard Time" },
            { "Europe/Berlin", "W. Europe Standard Time" },
            { "Europe/Madrid", "Romance Standard Time" },
            { "Europe/Rome", "W. Europe Standard Time" },
            { "Europe/Moscow", "Russian Standard Time" },
            { "Europe/Istanbul", "Turkey Standard Time" },
            { "America/New_York", "Eastern Standard Time" },
            { "America/Toronto", "Eastern Standard Time" },
            { "America/Chicago", "Central Standard Time" },
            { "America/Denver", "Mountain Standard Time" },
            { "America/Phoenix", "US Mountain Standard Time" },
            { "America/Los_Angeles", "Pacific Standard Time" },
            { "America/Vancouver", "Pacific Standard Time" },
            { "America/Sao_Paulo", "E. South America Standard Time" },
            { "America/Mexico_City", "Central Standard Time (Mexico)" },
            { "Pacific/Auckland", "New Zealand Standard Time" },
            { "UTC", "UTC" },
            { "Etc/UTC", "UTC" },
        };

        static readonly Dictionary<string, TimeZoneInfo> ZoneCache = new Dictionary<string, TimeZoneInfo>(StringComparer.OrdinalIgnoreCase);

        static TimeZoneInfo ResolveZone(string tzid)
        {
            if (string.IsNullOrEmpty(tzid)) return null;
            TimeZoneInfo cached;
            if (ZoneCache.TryGetValue(tzid, out cached)) return cached;
            TimeZoneInfo zone = null;
            string mapped;
            string[] candidates = IanaToWindows.TryGetValue(tzid, out mapped) ? new[] { mapped, tzid } : new[] { tzid };
            foreach (string candidate in candidates)
            {
                try { zone = TimeZoneInfo.FindSystemTimeZoneById(candidate); break; }
                catch { }
            }
            ZoneCache[tzid] = zone;
            return zone;
        }

        static void WarnUnknownZoneOnce(ImportContext ctx, string tzid)
        {
            if (ctx.WarnedZones.Add(tzid ?? ""))
                ctx.Warn("Unknown time zone \"" + tzid + "\" — its events were imported as local wall-clock times.");
        }

        static DateTime WallToLocal(SpecDate spec, DateTime sourceWall, ImportContext ctx)
        {
            if (spec.IsDate) return sourceWall.Date;
            if (spec.IsUtc)
            {
                var utc = DateTime.SpecifyKind(sourceWall, DateTimeKind.Utc);
                return DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZoneInfo.Local), DateTimeKind.Unspecified);
            }
            if (spec.Tzid != null)
            {
                TimeZoneInfo zone = ResolveZone(spec.Tzid);
                if (zone == null) { WarnUnknownZoneOnce(ctx, spec.Tzid); return sourceWall; }
                try
                {
                    return DateTime.SpecifyKind(
                        TimeZoneInfo.ConvertTime(DateTime.SpecifyKind(sourceWall, DateTimeKind.Unspecified), zone, TimeZoneInfo.Local),
                        DateTimeKind.Unspecified);
                }
                catch { WarnUnknownZoneOnce(ctx, spec.Tzid); return sourceWall; }
            }
            return sourceWall;
        }

        static DateTime SpecToSeriesWall(SpecDate spec, SpecDate series, ImportContext ctx)
        {
            if (spec == null) return DateTime.MinValue;
            if (series.IsDate || spec.IsDate) return spec.Wall.Date;
            try
            {
                if (series.IsUtc && spec.IsUtc) return spec.Wall;
                if (series.IsUtc && spec.Tzid != null)
                {
                    TimeZoneInfo zone = ResolveZone(spec.Tzid);
                    if (zone != null)
                        return DateTime.SpecifyKind(TimeZoneInfo.ConvertTime(DateTime.SpecifyKind(spec.Wall, DateTimeKind.Unspecified), zone, TimeZoneInfo.Utc), DateTimeKind.Unspecified);
                    WarnUnknownZoneOnce(ctx, spec.Tzid);
                    return spec.Wall;
                }
                if (!series.IsUtc && series.Tzid != null && spec.IsUtc)
                {
                    TimeZoneInfo zone = ResolveZone(series.Tzid);
                    if (zone != null)
                        return DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(spec.Wall, DateTimeKind.Utc), zone), DateTimeKind.Unspecified);
                    WarnUnknownZoneOnce(ctx, series.Tzid);
                    return spec.Wall;
                }
                if (series.Tzid != null && spec.Tzid != null)
                {
                    if (string.Equals(series.Tzid, spec.Tzid, StringComparison.OrdinalIgnoreCase)) return spec.Wall;
                    TimeZoneInfo from = ResolveZone(spec.Tzid);
                    TimeZoneInfo to = ResolveZone(series.Tzid);
                    if (from != null && to != null)
                        return DateTime.SpecifyKind(TimeZoneInfo.ConvertTime(DateTime.SpecifyKind(spec.Wall, DateTimeKind.Unspecified), from, to), DateTimeKind.Unspecified);
                    return spec.Wall;
                }
            }
            catch { return spec.Wall; }
            return spec.Wall;
        }

        static DateTime NowInSeriesWall(SpecDate series, ImportContext ctx)
        {
            DateTime nowLocal = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);
            if (series.IsDate) return nowLocal.Date;
            try
            {
                if (series.IsUtc)
                    return DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeToUtc(nowLocal, TimeZoneInfo.Local), DateTimeKind.Unspecified);
                if (series.Tzid != null)
                {
                    TimeZoneInfo zone = ResolveZone(series.Tzid);
                    if (zone != null)
                        return DateTime.SpecifyKind(TimeZoneInfo.ConvertTime(nowLocal, TimeZoneInfo.Local, zone), DateTimeKind.Unspecified);
                    WarnUnknownZoneOnce(ctx, series.Tzid);
                }
            }
            catch { }
            return nowLocal;
        }

        // ---- text helpers --------------------------------------------------------

        static string Key(DateTime wall)
        {
            return wall.ToString("yyyyMMddTHHmmss", CultureInfo.InvariantCulture);
        }

        static string RecurrenceKey(Prop recurrenceId, SpecDate series, ImportContext ctx)
        {
            SpecDate spec = ParseSpec(recurrenceId, ctx);
            if (spec == null) return (recurrenceId.Value ?? "").Trim();
            return Key(SpecToSeriesWall(spec, series, ctx));
        }

        static string EffectiveUid(RawEvent ev)
        {
            if (!string.IsNullOrEmpty(ev.Uid)) return ev.Uid.Trim();
            string seed = (ev.Summary ?? "") + "|" + (ev.DtStart == null ? "" : ev.DtStart.Value);
            return "nouid-" + StableHash(seed);
        }

        static string StableHash(string s)
        {
            uint h = 2166136261u;
            foreach (char c in s ?? "")
            {
                h ^= c;
                h *= 16777619u;
            }
            return h.ToString("x8", CultureInfo.InvariantCulture);
        }

        static string CleanTitle(string summary)
        {
            string title = UnescapeText(summary ?? "").Trim();
            title = Regex.Replace(title, @"\s+", " ");
            if (title.Length == 0) title = "(Untitled event)";
            if (title.Length > 200) title = title.Substring(0, 200);
            return title;
        }

        static string TrimForWarning(string summary)
        {
            string clean = CleanTitle(summary);
            return clean.Length > 60 ? clean.Substring(0, 57) + "..." : clean;
        }

        static string UnescapeText(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\\' && i + 1 < text.Length)
                {
                    char next = text[i + 1];
                    if (next == 'n' || next == 'N') { sb.Append('\n'); i++; continue; }
                    if (next == ',' || next == ';' || next == '\\') { sb.Append(next); i++; continue; }
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        // ---- .ics component parsing ----------------------------------------------

        static List<RawEvent> ParseEvents(string text, ImportContext ctx)
        {
            var events = new List<RawEvent>();
            List<string> lines = UnfoldLines(text);
            var stack = new List<string>();
            RawEvent current = null;
            List<Prop> currentAlarm = null;
            int eventDepth = -1;
            bool sawTodo = false;

            foreach (string line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                Prop prop = ParseLine(line);
                if (prop == null) continue;

                if (prop.Name == "BEGIN")
                {
                    string comp = (prop.Value ?? "").Trim().ToUpperInvariant();
                    stack.Add(comp);
                    if (comp == "VEVENT" && current == null)
                    {
                        current = new RawEvent();
                        eventDepth = stack.Count - 1;
                    }
                    else if (comp == "VALARM" && current != null && currentAlarm == null)
                    {
                        currentAlarm = new List<Prop>();
                    }
                    else if (comp == "VTODO")
                    {
                        sawTodo = true;
                    }
                    continue;
                }
                if (prop.Name == "END")
                {
                    string comp = (prop.Value ?? "").Trim().ToUpperInvariant();
                    if (comp == "VALARM" && current != null && currentAlarm != null)
                    {
                        current.Alarms.Add(currentAlarm);
                        currentAlarm = null;
                    }
                    if (comp == "VEVENT" && current != null && stack.Count - 1 == eventDepth)
                    {
                        FinishEvent(current);
                        events.Add(current);
                        current = null;
                        eventDepth = -1;
                        currentAlarm = null;
                    }
                    if (stack.Count > 0) stack.RemoveAt(stack.Count - 1);
                    continue;
                }

                if (currentAlarm != null) currentAlarm.Add(prop);
                else if (current != null && stack.Count - 1 == eventDepth) current.Props.Add(prop);
            }
            if (sawTodo)
                ctx.Warn("The file also contained to-dos, which were not imported — only calendar events come across.");
            return events;
        }

        static void FinishEvent(RawEvent ev)
        {
            Prop uid = ev.First("UID");
            ev.Uid = uid == null ? "" : (uid.Value ?? "").Trim();
            Prop summary = ev.First("SUMMARY");
            ev.Summary = summary == null ? "" : UnescapeText((summary.Value ?? "").Trim());
            Prop desc = ev.First("DESCRIPTION");
            ev.Description = desc == null ? "" : UnescapeText(desc.Value ?? "").Trim();
            Prop loc = ev.First("LOCATION");
            ev.Location = loc == null ? "" : UnescapeText((loc.Value ?? "").Trim());
            Prop status = ev.First("STATUS");
            ev.Status = status == null ? "" : (status.Value ?? "").Trim().ToUpperInvariant();
            ev.DtStart = ev.First("DTSTART");
            ev.DtEnd = ev.First("DTEND");
            ev.RecurrenceId = ev.First("RECURRENCE-ID");
            ev.RRule = ev.First("RRULE");
            foreach (Prop p in ev.Props)
            {
                if (p.Name == "EXDATE") ev.ExDates.Add(p);
                else if (p.Name == "RDATE") ev.RDates.Add(p);
            }
        }

        static List<string> UnfoldLines(string text)
        {
            var result = new List<string>();
            string normalized = (text ?? "").Replace("\r\n", "\n").Replace("\r", "\n");
            foreach (string raw in normalized.Split('\n'))
            {
                if (raw.Length > 0 && (raw[0] == ' ' || raw[0] == '\t') && result.Count > 0)
                    result[result.Count - 1] += raw.Substring(1);
                else
                    result.Add(raw);
            }
            return result;
        }

        static Prop ParseLine(string line)
        {
            int colon = -1;
            bool inQuote = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '"') inQuote = !inQuote;
                else if (c == ':' && !inQuote) { colon = i; break; }
            }
            if (colon < 0) return null;
            string left = line.Substring(0, colon);
            var prop = new Prop { Value = line.Substring(colon + 1) };
            string[] parts = left.Split(';');
            prop.Name = (parts.Length > 0 ? parts[0].Trim() : "").ToUpperInvariant();
            for (int i = 1; i < parts.Length; i++)
            {
                int eq = parts[i].IndexOf('=');
                if (eq > 0)
                {
                    string key = parts[i].Substring(0, eq).Trim().ToUpperInvariant();
                    string val = parts[i].Substring(eq + 1).Trim().Trim('"');
                    prop.Params[key] = val;
                }
            }
            return prop;
        }
    }
}
