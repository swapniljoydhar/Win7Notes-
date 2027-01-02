using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Win7Note
{
    public sealed class SnapshotEntry
    {
        public string Title;
        public DateTime Timestamp;
        public string FullPath;
        public int Words;
    }

    // Scrivener-style chapter snapshots: point-in-time copies kept in a hidden
    // .snapshots folder under the notebooks root (skipped by the tree, quick
    // open, stats and backups), named "<Chapter>-yyyyMMdd-HHmmss.md".
    public static class Snapshots
    {
        static readonly Regex FileNamePattern = new Regex(@"^(.*)-(\d{8})-(\d{6})$", RegexOptions.Compiled);

        public static string DirectoryPath(string notesRoot)
        {
            return Path.Combine(PathSafety.NormalizeRoot(notesRoot), ".snapshots");
        }

        public static string SanitizeTitle(string title)
        {
            string safe = PathSafety.SafeFileName(title ?? "");
            if (string.IsNullOrEmpty(safe)) safe = "Chapter";
            return safe.Replace("..", "");
        }

        public static string MakeFileName(string title, DateTime when)
        {
            string stamp = when.ToString("yyyyMMdd-HHmmss");
            string safe = PathSafety.SafeFileName(SanitizeTitle(title) + "-" + stamp + ".md");
            if (!string.IsNullOrEmpty(safe)) return safe;
            return "Snapshot-" + stamp + ".md";
        }

        public static bool TryParseFileName(string fileName, out string title, out DateTime timestamp)
        {
            title = null;
            timestamp = DateTime.MinValue;
            if (string.IsNullOrEmpty(fileName)) return false;
            string name = Path.GetFileNameWithoutExtension(fileName);
            Match match = FileNamePattern.Match(name);
            if (!match.Success) return false;
            DateTime parsed;
            if (!DateTime.TryParseExact(match.Groups[2].Value + match.Groups[3].Value, "yyyyMMddHHmmss", null, System.Globalization.DateTimeStyles.None, out parsed))
                return false;
            title = match.Groups[1].Value;
            timestamp = parsed;
            return true;
        }

        public static string Write(string notesRoot, string title, string text, DateTime when)
        {
            string directory = DirectoryPath(notesRoot);
            Directory.CreateDirectory(directory);
            for (int attempt = 0; attempt < 60; attempt++)
            {
                string path = Path.Combine(directory, MakeFileName(title, when.AddSeconds(attempt)));
                if (!File.Exists(path))
                {
                    SessionStore.WriteAtomic(path, text ?? "");
                    return path;
                }
            }
            // 60 snapshots of one chapter inside 60 seconds means something is looping.
            // Never overwrite an existing snapshot: give this one a unique title suffix
            // (still parseable by TryParseFileName) instead of destroying the writer's copy.
            string unique = Path.Combine(directory, MakeFileName(title + " (" + Guid.NewGuid().ToString("N").Substring(0, 6) + ")", when));
            SessionStore.WriteAtomic(unique, text ?? "");
            return unique;
        }

        public static List<SnapshotEntry> ListForChapter(string notesRoot, string chapterTitle)
        {
            var result = new List<SnapshotEntry>();
            string directory = DirectoryPath(notesRoot);
            if (string.IsNullOrEmpty(notesRoot) || !Directory.Exists(directory)) return result;
            string[] files;
            try { files = Directory.GetFiles(directory, "*.md"); } catch { files = new string[0]; }
            foreach (string file in files)
            {
                string title;
                DateTime timestamp;
                if (!TryParseFileName(file, out title, out timestamp)) continue;
                if (!string.Equals(title, chapterTitle ?? "", StringComparison.OrdinalIgnoreCase)) continue;
                int words = 0;
                try { words = WordCounter.Count(File.ReadAllText(file)); } catch { }
                result.Add(new SnapshotEntry { Title = title, Timestamp = timestamp, FullPath = file, Words = words });
            }
            result.Sort(delegate(SnapshotEntry a, SnapshotEntry b) { return b.Timestamp.CompareTo(a.Timestamp); });
            return result;
        }
    }
}
