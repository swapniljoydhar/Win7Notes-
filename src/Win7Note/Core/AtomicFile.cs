using System;
using System.IO;
using System.Text;

namespace Win7Note
{
    // The one durable-write primitive: temp file in the target folder, flush,
    // then swap in — with the previous version kept as .bak so a failed or
    // corrupt write never destroys data. Notes, exports, snapshots, session
    // state and every JSON store go through here.
    //
    // It lives in Core (not Services.SessionStore) because it is not session
    // specific: 18 call sites write plain .md/.txt files through it, and the
    // generic JSON layer must not depend on the session layer for its saves.
    public static class AtomicFile
    {
        public static void Write(string path, string content)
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