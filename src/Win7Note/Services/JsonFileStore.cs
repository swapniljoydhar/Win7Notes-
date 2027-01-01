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
                if (!File.Exists(path)) return null;
                return CreateSerializer().Deserialize<T>(File.ReadAllText(path));
            }
            catch { return null; }
        }

        public static void SaveAtomic(string path, object value)
        {
            SessionStore.WriteAtomic(path, CreateSerializer().Serialize(value));
        }
    }
}
