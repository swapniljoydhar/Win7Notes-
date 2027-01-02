using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;

namespace Win7Note
{
    // Inline #tags for the hybrid organization mode. Headings (# Heading) and fenced code are ignored.
    // Fence and heading detection come from MarkdownText — same rules as the TOC and renderers.
    public static class TagParser
    {
        static readonly Regex InlineTag = new Regex(@"(?<![\p{L}\p{N}_#])#([\p{L}\p{N}_][\p{L}\p{N}_\-/]*)", RegexOptions.Compiled);
        const int MaxTagLength = 48;

        public static List<string> ExtractInlineTags(string text)
        {
            var tags = new List<string>();
            if (string.IsNullOrEmpty(text)) return tags;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool inFence = false;
            char fenceChar = '\0';
            int fenceLength = 0;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (inFence)
                {
                    if (MarkdownText.TryFenceClose(line, fenceChar, fenceLength))
                    {
                        inFence = false;
                        fenceChar = '\0';
                        fenceLength = 0;
                    }
                    continue;
                }
                char openMarker;
                int openLength;
                if (MarkdownText.TryFenceOpen(line, out openMarker, out openLength))
                {
                    inFence = true;
                    fenceChar = openMarker;
                    fenceLength = openLength;
                    continue;
                }
                if (MarkdownText.HeadingStart.IsMatch(line)) continue;
                foreach (Match match in InlineTag.Matches(line))
                {
                    string tag = match.Groups[1].Value;
                    if (tag.Length == 0 || tag.Length > MaxTagLength) continue;
                    if (seen.Add(tag)) tags.Add(tag);
                }
            }
            return tags;
        }

        // Manual tags first, then inline #tags without duplicates (case-insensitive).
        public static List<string> Merge(List<string> manual, string text)
        {
            var merged = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (manual != null)
            {
                foreach (string raw in manual)
                {
                    if (raw == null) continue;
                    string tag = raw.Trim().TrimStart('#').Trim();
                    if (tag.Length == 0) continue;
                    if (seen.Add(tag)) merged.Add(tag);
                }
            }
            foreach (string tag in ExtractInlineTags(text))
                if (seen.Add(tag)) merged.Add(tag);
            return merged;
        }

        public static bool Matches(IEnumerable<string> tags, string filter)
        {
            if (string.IsNullOrEmpty(filter)) return true;
            if (tags == null) return false;
            foreach (string tag in tags)
                if (tag != null && tag.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
    }
}
