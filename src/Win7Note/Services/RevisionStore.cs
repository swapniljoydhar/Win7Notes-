using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace Win7Note
{
    public static class RevisionStore
    {
        public const string FileName = "revision-checklist.json";
        public const string ByFileFileName = "revision-checklists.json";

        public static string PathFor(string dataDirectory)
        {
            return Path.Combine(dataDirectory, FileName);
        }

        public static string PathForByFile(string dataDirectory)
        {
            return Path.Combine(dataDirectory, ByFileFileName);
        }

        // Stable key for a manuscript file; "" means the legacy global (scratchpad) checklist.
        public static string KeyFor(string filePath)
        {
            if (string.IsNullOrEmpty(filePath)) return "";
            return PathSafety.NormalizeRoot(filePath);
        }

        public static RevisionChecklist Load(string dataDirectory)
        {
            string path = PathFor(dataDirectory);
            RevisionChecklist loaded = TryRead(path);
            if (loaded == null) loaded = TryRead(path + ".bak");
            if (loaded == null || loaded.Passes == null || loaded.Passes.Count == 0) return RevisionChecklist.CreateDefault();
            loaded.Passes.RemoveAll(delegate(RevisionPass pass) { return pass == null; });
            if (loaded.Passes.Count == 0) return RevisionChecklist.CreateDefault();
            return loaded;
        }

        public static void Save(string dataDirectory, RevisionChecklist checklist)
        {
            Directory.CreateDirectory(dataDirectory);
            var serializer = new JavaScriptSerializer();
            SessionStore.WriteAtomic(PathFor(dataDirectory), serializer.Serialize(checklist));
        }

        // Per-manuscript checklist: each note file gets its own five-pass progress
        // (revision-checklists.json), seeded from the legacy global checklist the
        // first time a file is opened so existing progress is not lost.
        public static RevisionChecklist LoadFor(string dataDirectory, string key)
        {
            if (string.IsNullOrEmpty(key)) return Load(dataDirectory);
            Dictionary<string, RevisionChecklist> byFile = LoadByFile(dataDirectory);
            RevisionChecklist found;
            if (byFile.TryGetValue(key, out found) && found != null && found.Passes != null && found.Passes.Count > 0)
            {
                found.Passes.RemoveAll(delegate(RevisionPass pass) { return pass == null; });
                if (found.Passes.Count > 0) return found;
            }
            return Load(dataDirectory);
        }

        public static void SaveFor(string dataDirectory, string key, RevisionChecklist checklist)
        {
            if (string.IsNullOrEmpty(key))
            {
                Save(dataDirectory, checklist);
                return;
            }
            Directory.CreateDirectory(dataDirectory);
            Dictionary<string, RevisionChecklist> byFile = LoadByFile(dataDirectory);
            byFile[key] = checklist;
            while (byFile.Count > 1000)
            {
                string first = null;
                foreach (string existing in byFile.Keys) { first = existing; break; }
                if (first == null) break;
                byFile.Remove(first);
            }
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            SessionStore.WriteAtomic(PathForByFile(dataDirectory), serializer.Serialize(byFile));
        }

        static Dictionary<string, RevisionChecklist> LoadByFile(string dataDirectory)
        {
            string path = PathForByFile(dataDirectory);
            Dictionary<string, RevisionChecklist> loaded = TryReadByFile(path);
            if (loaded == null) loaded = TryReadByFile(path + ".bak");
            if (loaded == null) return new Dictionary<string, RevisionChecklist>(StringComparer.OrdinalIgnoreCase);
            return new Dictionary<string, RevisionChecklist>(loaded, StringComparer.OrdinalIgnoreCase);
        }

        static RevisionChecklist TryRead(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                return serializer.Deserialize<RevisionChecklist>(File.ReadAllText(path));
            }
            catch { return null; }
        }

        static Dictionary<string, RevisionChecklist> TryReadByFile(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                return serializer.Deserialize<Dictionary<string, RevisionChecklist>>(File.ReadAllText(path));
            }
            catch { return null; }
        }
    }
}
