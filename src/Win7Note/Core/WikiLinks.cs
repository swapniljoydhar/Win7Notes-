using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;

namespace Win7Note
{
    public static class WikiLinks
    {
        public static readonly Regex Pattern = new Regex(@"\[\[([^\[\]\r\n]+)\]\]", RegexOptions.Compiled);
        static readonly string[] NoteExtensions = { ".md", ".markdown", ".txt" };

        public static string NormalizeTarget(string raw)
        {
            if (raw == null) return "";
            string target = raw;
            int bar = target.IndexOf('|');
            if (bar >= 0) target = target.Substring(0, bar);
            int hash = target.IndexOf('#');
            if (hash >= 0) target = target.Substring(0, hash);
            return target.Trim();
        }

        public static string DisplayText(string raw)
        {
            if (raw == null) return "";
            int bar = raw.IndexOf('|');
            if (bar >= 0)
            {
                string alias = raw.Substring(bar + 1).Trim();
                if (alias.Length > 0) return alias;
            }
            return NormalizeTarget(raw);
        }

        static string StripNoteExtension(string value)
        {
            foreach (string extension in NoteExtensions)
                if (value.Length > extension.Length && value.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
                    return value.Substring(0, value.Length - extension.Length);
            return value;
        }

        public static bool IsSafeTitle(string target)
        {
            if (string.IsNullOrWhiteSpace(target)) return false;
            return PathSafety.SafeFileName(target.Trim() + ".md") != null;
        }

        // Resolution runs on the UI thread when a link is followed, so the walk is
        // capped like FileFinder: a pathological tree must not freeze the window.
        const int MaxVisitedEntries = 20000;

        // Finds a note on disk under notesRoot by file name (without extension), breadth-first,
        // ignoring reparse points, tool folders and anything outside the root.
        public static string ResolveOnDisk(string notesRoot, string rawTarget)
        {
            string target = NormalizeTarget(rawTarget);
            if (target.Length == 0) return null;
            target = StripNoteExtension(target);
            if (!IsSafeTitle(target)) return null;
            string root = PathSafety.NormalizeRoot(notesRoot);
            if (root.Length == 0 || !Directory.Exists(root)) return null;

            int visited = 0;
            var queue = new Queue<string>();
            queue.Enqueue(root);
            while (queue.Count > 0)
            {
                string directory = queue.Dequeue();
                string[] files;
                try { files = Directory.GetFiles(directory); }
                catch { files = new string[0]; }
                foreach (string file in files)
                {
                    if (++visited > MaxVisitedEntries) return null;
                    string extension = Path.GetExtension(file);
                    bool note = false;
                    foreach (string candidate in NoteExtensions)
                        if (extension.Equals(candidate, StringComparison.OrdinalIgnoreCase)) { note = true; break; }
                    if (!note) continue;
                    if (PathSafety.IsReparsePoint(file)) continue;
                    if (string.Equals(Path.GetFileNameWithoutExtension(file), target, StringComparison.OrdinalIgnoreCase))
                        return Path.GetFullPath(file);
                }
                string[] children;
                try { children = Directory.GetDirectories(directory); }
                catch { children = new string[0]; }
                Array.Sort(children, StringComparer.OrdinalIgnoreCase);
                foreach (string child in children)
                {
                    if (PathSafety.IsReparsePoint(child)) continue;
                    string name = Path.GetFileName(child);
                    if (!PathSafety.IsSkippedDirectory(name)) queue.Enqueue(child);
                }
            }
            return null;
        }
    }
}
