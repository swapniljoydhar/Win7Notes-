using System;
using System.Collections.Generic;

namespace Win7Note
{
    // Pure maths over the daily writing-activity history (net words added per day).
    // A day "counts" toward a streak when it reaches the daily goal; a goal of 0
    // means any day with writing counts. Today's streak stays alive while today
    // is still in progress — it only breaks once yesterday also misses.
    public static class WritingActivity
    {
        public static string Key(DateTime date)
        {
            return date.ToString("yyyy-MM-dd");
        }

        public static int WordsOn(IDictionary<string, int> days, DateTime date)
        {
            if (days == null) return 0;
            int value;
            if (!days.TryGetValue(Key(date), out value)) return 0;
            return Math.Max(0, value);
        }

        public static bool MeetsGoal(IDictionary<string, int> days, DateTime date, int dailyGoal)
        {
            int threshold = Math.Max(1, dailyGoal);
            return WordsOn(days, date) >= threshold;
        }

        public static int Streak(IDictionary<string, int> days, DateTime today, int dailyGoal)
        {
            if (days == null) return 0;
            DateTime cursor = today.Date;
            if (!MeetsGoal(days, cursor, dailyGoal))
            {
                cursor = cursor.AddDays(-1); // today is still in progress; yesterday keeps the streak alive
                if (!MeetsGoal(days, cursor, dailyGoal)) return 0;
            }
            int streak = 0;
            while (MeetsGoal(days, cursor, dailyGoal))
            {
                streak++;
                cursor = cursor.AddDays(-1);
            }
            return streak;
        }

        // Consecutive-day streak over a set of yyyy-MM-dd dates (today may still
        // be in progress, exactly like Streak above).
        public static int StreakFromDates(IEnumerable<string> dates, DateTime today)
        {
            var byDay = new Dictionary<string, int>();
            if (dates != null)
                foreach (string date in dates)
                    if (!string.IsNullOrWhiteSpace(date)) byDay[date.Trim()] = 1;
            return Streak(byDay, today, 1);
        }

        // Oldest-first word counts for the last `count` days including today.
        public static List<int> LastDays(IDictionary<string, int> days, DateTime today, int count)
        {
            var result = new List<int>();
            if (count <= 0) return result;
            DateTime first = today.Date.AddDays(-(count - 1));
            for (int i = 0; i < count; i++) result.Add(WordsOn(days, first.AddDays(i)));
            return result;
        }

        public static int TotalLastDays(IDictionary<string, int> days, DateTime today, int count)
        {
            int total = 0;
            foreach (int value in LastDays(days, today, count)) total += value;
            return total;
        }
    }
}
