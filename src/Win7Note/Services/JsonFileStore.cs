using System;
using System.IO;
using System.Web.Script.Serialization;

namespace Win7Note
{
    // The one place that knows how JSON state files are read and written.
    // Every store (session, routines, stickies, activity, releases, revisions)
    // goes through here, so the serializer settings, .bak fallback and atomic
    // save behaviour can never drift between files again.
    internal static class JsonFileStore
    {
        // Store files are our own state, but a corrupt or planted file must not
        // be able to OOM startup (unbounded read) or stack-overflow the parser
        // (100k-deep [[[[… nesting is not a catchable exception in .NET).
        internal const long MaxStoreBytes = 128L * 1024 * 1024;
        internal const int MaxJsonDepth = 100;

        internal static bool HasExcessiveDepth(string json, int maxDepth)
        {
            if (string.IsNullOrEmpty(json)) return false;
            int depth = 0;
            bool inString = false;
            bool escaped = false;
            foreach (char c in json)
            {
                if (inString)
                {
                    if (escaped) escaped = false;
                    else if (c == '\\') escaped = true;
                    else if (c == '"') inString = false;
                    continue;
                }
                if (c == '"') inString = true;
                else if (c == '{' || c == '[')
                {
                    depth++;
                    if (depth > maxDepth) return true;
                }
                else if (c == '}' || c == ']') { if (depth > 0) depth--; }
            }
            return false;
        }

        public static JavaScriptSerializer CreateSerializer()
        {
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        }

        // Reads path, falling back to path + ".bak"; null when neither parses.
        public static T LoadWithBackup<T>(string path) where T : class
        {
            T value = TryRead<T>(path);
            if (value == null) value = TryRead<T>(path + ".bak");
            return value;
        }

        public static T TryRead<T>(string path) where T : class
        {
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists || info.Length > MaxStoreBytes) return null;
                string text = File.ReadAllText(path);
                if (HasExcessiveDepth(text, MaxJsonDepth)) return null;
                return CreateSerializer().Deserialize<T>(text);
            }
            catch { return null; }
        }

        public static void SaveAtomic(string path, object value)
        {
            // The generic JSON layer depends on the neutral write primitive,
            // never on a specific store (this used to call SessionStore.WriteAtomic).
            AtomicFile.Write(path, CreateSerializer().Serialize(value));
        }
    }
}
