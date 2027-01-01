using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Win7Note
{
    public sealed class TocEntry
    {
        public int Start;
        public int Length;
        public int Level;
        public string Title;

        public override string ToString()
        {
            return new string(' ', Math.Max(0, Level - 1) * 3) + Title;
        }
    }

    public static class TocParser
    {
        static readonly Regex Heading = new Regex(@"^ {0,3}(#{1,6})[ \t]+(.+?)\s*$", RegexOptions.Compiled);
        static readonly Regex ClosingHashes = new Regex(@"[ \t]+#+[ \t]*$", RegexOptions.Compiled);

        public static List<TocEntry> Parse(string text)
        {
            var entries = new List<TocEntry>();
            if (string.IsNullOrEmpty(text)) return entries;
            int position = 0;
            bool inFence = false;
            char fenceMarker = '\0';
            int fenceLength = 0;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                string trimmed = line.TrimStart();
                if (trimmed.Length >= 3 && (trimmed[0] == '`' || trimmed[0] == '~'))
                {
                    char marker = trimmed[0];
                    int markerCount = 0;
                    while (markerCount < trimmed.Length && trimmed[markerCount] == marker) markerCount++;
                    if (markerCount >= 3)
                    {
                        if (!inFence)
                        {
                            inFence = true;
                            fenceMarker = marker;
                            fenceLength = markerCount;
                        }
                        else if (marker == fenceMarker && markerCount >= fenceLength)
                        {
                            inFence = false;
                            fenceMarker = '\0';
                            fenceLength = 0;
                        }
                        position += raw.Length + 1;
                        continue;
                    }
                }
                if (inFence)
                {
                    position += raw.Length + 1;
                    continue;
                }
                Match match = Heading.Match(line);
                if (match.Success)
                {
                    string title = ClosingHashes.Replace(match.Groups[2].Value, "").Trim();
                    if (title.Length > 0)
                    {
                        int hashOffset = line.IndexOf('#');
                        entries.Add(new TocEntry
                        {
                            Start = position + Math.Max(0, hashOffset),
                            Length = line.Length - Math.Max(0, hashOffset),
                            Level = match.Groups[1].Value.Length,
                            Title = title
                        });
                    }
                }
                position += raw.Length + 1;
            }
            return entries;
        }
    }
}
