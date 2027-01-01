using System;
using System.Collections.Generic;
using System.IO;

namespace Win7Note
{
    // Release history for serialized work: normalized chapter path -> the
    // yyyy-MM-dd its Posted checklist box was first seen ticked. Persisted next
    // to the session file with the usual .bak fallback + atomic save.
    public static class ReleaseLogStore
    {
        public const string FileName = "release-log.json";
        const int MaxEntries = 10000;

        public static string PathFor(string dataDirectory)
        {
            return Path.Combine(dataDirectory, FileName);
        }

        public static Dictionary<string, string> Load(string dataDirectory)
        {
            Dictionary<string, string> loaded = JsonFileStore.LoadWithBackup<Dictionary<string, string>>(PathFor(dataDirectory));
            if (loaded == null) return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            return new Dictionary<string, string>(loaded, StringComparer.OrdinalIgnoreCase);
        }

        public static void Save(string dataDirectory, IDictionary<string, string> log)
        {
            var copy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (log != null)
                foreach (KeyValuePair<string, string> pair in log)
                    if (!string.IsNullOrEmpty(pair.Key) && !string.IsNullOrEmpty(pair.Value)) copy[pair.Key] = pair.Value;
            if (copy.Count > MaxEntries)
            {
                var keys = new List<string>(copy.Keys);
                keys.Sort(delegate(string a, string b)
                {
                    int byDate = string.Compare(copy[a], copy[b], StringComparison.Ordinal);
                    return byDate != 0 ? byDate : string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
                });
                for (int i = 0; i < keys.Count - MaxEntries; i++) copy.Remove(keys[i]);
            }
            JsonFileStore.SaveAtomic(PathFor(dataDirectory), copy);
        }
    }
}
