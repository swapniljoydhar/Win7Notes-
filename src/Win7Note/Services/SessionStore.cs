using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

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
            var serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            var data = serializer.Deserialize<SessionData>(File.ReadAllText(path));
            if (data == null) return null;
            if (data.Tabs == null) data.Tabs = new List<TabState>();
            if (data.Settings == null) data.Settings = new AppSettings();
            return data;
        }

        public static void Save(string dataDirectory, SessionData data)
        {
            var serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            WriteAtomic(SessionPath(dataDirectory), serializer.Serialize(data));
        }

        // Durable atomic save: write + flush a unique temp file in the same folder, then swap it in.
        // The previous version is kept as .bak so a failed or corrupt write never destroys data.
        public static void WriteAtomic(string path, string content)
        {
            string fullPath = Path.GetFullPath(path);
            string parent = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
            string temp = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            byte[] bytes = new UTF8Encoding(false).GetBytes(content ?? "");
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                Exception last = null;
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    try
                    {
                        if (File.Exists(fullPath)) File.Replace(temp, fullPath, fullPath + ".bak", true);
                        else File.Move(temp, fullPath);
                        last = null;
                        break;
                    }
                    catch (IOException ex) { last = ex; System.Threading.Thread.Sleep(25 * (attempt + 1)); }
                    catch (UnauthorizedAccessException ex) { last = ex; System.Threading.Thread.Sleep(25 * (attempt + 1)); }
                }
                if (last != null) throw last;
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch { }
            }
        }
    }
}
