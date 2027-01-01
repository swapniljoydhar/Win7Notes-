using System;
using System.Collections.Generic;
using System.IO;

namespace Win7Note
{
    public sealed class FileFinderEntry
    {
        public string Title;
        public string RelativePath;
        public string FullPath;
        public int Score;
    }

    // Filename search behind Ctrl+P Quick Open: fuzzy subsequence scoring over every
    // note under the notebooks folder (reparse points and tool folders skipped).
    public static class FileFinder
    {
        static readonly string[] NoteExtensions = { ".md", ".markdown", ".txt" };
        const int MaxScannedFiles = 20000;

        // Subsequence score: -1 when the query is not a subsequence of the candidate.
        // Rewards consecutive runs and matches at word boundaries (after '/', '\\', '_', '-', ' ', '.').
        public static int Score(string query, string candidate)
        {
            if (string.IsNullOrEmpty(query)) return 0;
            if (string.IsNullOrEmpty(candidate)) return -1;
            string q = query.ToLowerInvariant();
            string c = candidate.ToLowerInvariant();
            int score = 0;
            int ci = 0;
            int previousMatch = -2;
            for (int qi = 0; qi < q.Length; qi++)
            {
                int found = -1;
                for (int i = ci; i < c.Length; i++)
                {
                    if (c[i] == q[qi]) { found = i; break; }
                }
                if (found < 0) return -1;
                score += 10;
                if (found == previousMatch + 1) score += 15;
                if (found == 0) score += 20;
                else if (IsBoundary(c[found - 1])) score += 12;
                if (found > ci) score -= Math.Min(8, found - ci);
                previousMatch = found;
                ci = found + 1;
            }
            score -= c.Length / 16;
            return score;
        }

        static bool IsBoundary(char c)
        {
            return c == '/' || c == '\\' || c == '_' || c == '-' || c == ' ' || c == '.';
        }

        public static bool Matches(string query, string candidate)
        {
            return Score(query, candidate) >= 0;
        }

        public static List<FileFinderEntry> Search(string root, string query, int maxResults)
        {
            var results = new List<FileFinderEntry>();
            string normalizedRoot = PathSafety.NormalizeRoot(root);
            if (normalizedRoot.Length == 0 || !Directory.Exists(normalizedRoot)) return results;
            if (maxResults <= 0) maxResults = 50;
            string trimmedQuery = (query ?? "").Trim();
            string rootPrefix = normalizedRoot + Path.DirectorySeparatorChar;
            int scanned = 0;

            var pending = new Stack<string>();
            pending.Push(normalizedRoot);
            while (pending.Count > 0 && scanned < MaxScannedFiles)
            {
                string directory = pending.Pop();
                string[] files;
                try { files = Directory.GetFiles(directory); }
                catch { files = new string[0]; }
                foreach (string file in files)
                {
                    scanned++;
                    string extension = Path.GetExtension(file);
                    bool note = false;
                    foreach (string candidate in NoteExtensions)
                        if (extension.Equals(candidate, StringComparison.OrdinalIgnoreCase)) { note = true; break; }
                    if (!note) continue;
                    if (PathSafety.IsReparsePoint(file)) continue;
                    string full;
                    try { full = Path.GetFullPath(file); }
                    catch { continue; }
                    if (!full.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase)) continue;
                    string relative = full.Substring(rootPrefix.Length).Replace('\\', '/');
                    string title = Path.GetFileNameWithoutExtension(file);
                    int score = trimmedQuery.Length == 0
                        ? 0
                        : Math.Max(Score(trimmedQuery, title), Score(trimmedQuery, relative));
                    if (score < 0) continue;
                    results.Add(new FileFinderEntry
                    {
                        Title = title,
                        RelativePath = relative,
                        FullPath = full,
                        Score = score
                    });
                }
                string[] children;
                try { children = Directory.GetDirectories(directory); }
                catch { children = new string[0]; }
                foreach (string child in children)
                {
                    if (PathSafety.IsReparsePoint(child)) continue;
                    if (PathSafety.IsSkippedDirectory(Path.GetFileName(child))) continue;
                    pending.Push(child);
                }
            }

            results.Sort(delegate(FileFinderEntry a, FileFinderEntry b)
            {
                int byScore = b.Score.CompareTo(a.Score);
                if (byScore != 0) return byScore;
                return string.Compare(a.RelativePath, b.RelativePath, StringComparison.OrdinalIgnoreCase);
            });
            if (results.Count > maxResults) results.RemoveRange(maxResults, results.Count - maxResults);
            return results;
        }
    }
}
