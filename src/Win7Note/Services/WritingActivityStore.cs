using System;
using System.Collections.Generic;
using System.IO;

namespace Win7Note
{
    // Persists net words written per day (yyyy-MM-dd -> words) next to the session
    // file, with the same .bak fallback + atomic save as the other stores.
    public static class WritingActivityStore
    {
        public const string FileName = "writing-activity.json";
        const int MaxDays = 1000;

        public static string PathFor(string dataDirectory)
        {
            return Path.Combine(dataDirectory, FileName);
        }

        public static Dictionary<string, int> Load(string dataDirectory)
        {
            Dictionary<string, int> loaded = JsonFileStore.LoadWithBackup<Dictionary<string, int>>(PathFor(dataDirectory));
            if (loaded == null) return new Dictionary<string, int>();
            return loaded;
        }

        public static void Save(string dataDirectory, IDictionary<string, int> days)
        {
            var copy = new Dictionary<string, int>();
            if (days != null)
                foreach (KeyValuePair<string, int> pair in days)
                    if (!string.IsNullOrEmpty(pair.Key)) copy[pair.Key] = pair.Value;
            // Keep the newest MaxDays entries so the file stays small forever.
            if (copy.Count > MaxDays)
            {
                var keys = new List<string>(copy.Keys);
                keys.Sort(StringComparer.Ordinal);
                for (int i = 0; i < keys.Count - MaxDays; i++) copy.Remove(keys[i]);
            }
            JsonFileStore.SaveAtomic(PathFor(dataDirectory), copy);
        }
    }
}
