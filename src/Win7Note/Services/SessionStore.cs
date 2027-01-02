using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Win7Note
{
    public static class SessionStore
    {
        public static string SessionPath(string dataDirectory)
        {
            return Path.Combine(dataDirectory, "notepad-session.json");
        }

        public static SessionData Load(string dataDirectory)
        {
            string path = SessionPath(dataDirectory);
            try
            {
                if (File.Exists(path)) return ReadSession(path);
            }
            catch
            {
                try { File.Copy(path, path + ".corrupt", true); } catch { }
            }
            // Atomic saves keep a last-known-good .bak; recover from it before abandoning the session.
            try
            {
                string backup = path + ".bak";
                if (File.Exists(backup)) return ReadSession(backup);
            }
            catch { }
            return null;
        }

        static SessionData ReadSession(string path)
        {
            var data = JsonFileStore.CreateSerializer().Deserialize<SessionData>(File.ReadAllText(path));
            if (data == null) return null;
            if (data.Tabs == null) data.Tabs = new List<TabState>();
            if (data.Settings == null) data.Settings = new AppSettings();
            return data;
        }

        public static void Save(string dataDirectory, SessionData data)
        {
            JsonFileStore.SaveAtomic(SessionPath(dataDirectory), data);
        }

        // Legacy alias — the durable-write primitive now lives in AtomicFile (Core).
        // Kept so existing callers and tests keep working; new code calls AtomicFile.Write.
        public static void WriteAtomic(string path, string content)
        {
            AtomicFile.Write(path, content);
        }
    }
}
