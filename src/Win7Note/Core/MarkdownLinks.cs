using System;
using System.IO;
using System.Text.RegularExpressions;

namespace Win7Note
{
    // Finds the Markdown link/image token under a caret index (used for
    // Ctrl+click-to-open in the editor). Line-local scan only, so it is cheap
    // enough to run on every mouse move for the hover cursor.
    public static class MarkdownLinks
    {
        static readonly Regex LinkPattern = new Regex("(!?)\\[([^\\]]*)\\]\\(([^)\\s]+)(?:\\s+\"[^\"]*\")?\\)", RegexOptions.Compiled);

        public static bool TryParseAt(string text, int index, out string target, out bool isImage)
        {
            target = null;
            isImage = false;
            if (string.IsNullOrEmpty(text) || index < 0 || index >= text.Length) return false;
            int lineStart = text.LastIndexOf('\n', index) + 1;
            int lineEnd = text.IndexOf('\n', index);
            if (lineEnd < 0) lineEnd = text.Length;
            string line = text.Substring(lineStart, lineEnd - lineStart).TrimEnd('\r');
            int rel = index - lineStart;
            // Scan a window around the caret only: on a pathological line (tens of
            // thousands of '[') the full-line regex is quadratic. Real links are short.
            int windowStart = Math.Max(0, rel - 1024);
            int windowLength = Math.Min(line.Length - windowStart, rel - windowStart + 4096);
            string window = line.Substring(windowStart, windowLength);
            int relInWindow = rel - windowStart;
            foreach (Match match in LinkPattern.Matches(window))
            {
                if (relInWindow < match.Index || relInWindow >= match.Index + match.Length) continue;
                string found = match.Groups[3].Value.Trim();
                if (found.Length == 0) continue;
                isImage = match.Groups[1].Value == "!";
                target = found;
                return true;
            }
            return false;
        }

        public static bool IsNoteFile(string path)
        {
            string ext = Path.GetExtension(path ?? "");
            return string.Equals(ext, ".md", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".markdown", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".txt", StringComparison.OrdinalIgnoreCase);
        }
    }
}
