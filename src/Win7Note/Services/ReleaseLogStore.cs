using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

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
            string path = PathFor(dataDirectory);
            Dictionary<string, string> loaded = TryRead(path);
            if (loaded == null) loaded = TryRead(path + ".bak");
            if (loaded == null) return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            return new Dictionary<string, string>(loaded, StringComparer.OrdinalIgnoreCase);
        }

        public static void Save(string dataDirectory, IDictionary<string, string> log)
        {
            Directory.CreateDirectory(dataDirectory);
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
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            SessionStore.WriteAtomic(PathFor(dataDirectory), serializer.Serialize(copy));
        }

        static Dictionary<string, string> TryRead(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                return serializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path));
            }
            catch { return null; }
        }
    }
}
