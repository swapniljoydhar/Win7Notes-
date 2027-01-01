using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Win7Note
{
    public sealed class TocEntry
    {
        public int Start;
        public int Length;
        public int Level;
        public string Title;
        // "atx" (# Title), "setext" (underlined title), "chapter", "part" (standalone novel lines).
        public string Style;

        public override string ToString()
        {
            return new string(' ', Math.Max(0, Level - 1) * 3) + Title;
        }
    }

    // Recognises document structure the way Word/Google Docs build their outline:
    // ATX headings (#...), setext headings (Title underlined with === or ---),
    // and standalone novel structure lines ("Part One", "Chapter 12", "Epilogue").
    public static class TocParser
    {
        static readonly Regex Heading = new Regex(@"^ {0,3}(#{1,6})[ \t]+(.+?)\s*$", RegexOptions.Compiled);
        static readonly Regex ClosingHashes = new Regex(@"[ \t]+#+[ \t]*$", RegexOptions.Compiled);
        static readonly Regex SetextUnderline = new Regex(@"^ {0,3}(=+|-+)[ \t]*$", RegexOptions.Compiled);
        static readonly Regex HorizontalRule = new Regex(@"^ {0,3}([-*_])(?:[ \t]*\1){2,}[ \t]*$", RegexOptions.Compiled);
        static readonly Regex ChapterLine = new Regex(@"^(part|book|chapter|prologue|epilogue|introduction|conclusion|appendix)\b([^.!?;,:]*)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static readonly Regex ListItem = new Regex(@"^\s*([-*+]\s|\d+[.)]\s)", RegexOptions.Compiled);

        public static string CleanTitle(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string t = raw.Trim();
            t = Regex.Replace(t, @"!\[([^\]]*)\]\([^)]*\)", "$1");
            t = Regex.Replace(t, @"\[([^\]]*)\]\([^)]*\)", "$1");
            t = Regex.Replace(t, @"\[\[([^\]|]+)(?:\|([^\]]*))?\]\]", delegate(Match m)
            {
                string display = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[1].Value;
                return display.Trim();
            });
            t = t.Replace("**", "").Replace("__", "").Replace("~~", "");
            t = Regex.Replace(t, @"(?<![\p{L}\p{N}_])_|_(?![\p{L}\p{N}_])", "");
            t = t.Replace("*", "").Replace("`", "");
            t = Regex.Replace(t, @"\s+", " ");
            return t.Trim();
        }

        public static List<TocEntry> Parse(string text)
        {
            var entries = new List<TocEntry>();
            if (string.IsNullOrEmpty(text)) return entries;
            int position = 0;
            bool inFence = false;
            char fenceMarker = '\0';
            int fenceLength = 0;

            // Previous-line state for setext headings / pseudo chapter lines.
            string prevText = null;
            int prevStart = 0;
            int prevOffset = 0;
            int prevLength = 0;
            bool prevCandidate = false;
            bool prevBlank = true;
            bool prevWasHeadingOrRule = false;

            foreach (string raw in text.Split('\n'))
            {
                int lineStart = position;
                position += raw.Length + 1;
                string line = raw.TrimEnd('\r');
                string trimmedStart = line.TrimStart();
                int leading = line.Length - trimmedStart.Length;
                string trimmed = line.Trim();

                if (trimmedStart.Length >= 3 && (trimmedStart[0] == '`' || trimmedStart[0] == '~'))
                {
                    char marker = trimmedStart[0];
                    int markerCount = 0;
                    while (markerCount < trimmedStart.Length && trimmedStart[markerCount] == marker) markerCount++;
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
                        prevCandidate = false;
                        prevBlank = false;
                        prevWasHeadingOrRule = false;
                        continue;
                    }
                }
                if (inFence)
                {
                    prevCandidate = false;
                    prevBlank = false;
                    continue;
                }

                if (trimmed.Length == 0)
                {
                    prevCandidate = false;
                    prevBlank = true;
                    prevWasHeadingOrRule = false;
                    continue;
                }

                Match setext = SetextUnderline.Match(line);
                if (setext.Success && prevCandidate && prevText != null)
                {
                    entries.Add(new TocEntry
                    {
                        Start = prevStart + prevOffset,
                        Length = prevLength,
                        Level = trimmed[0] == '=' ? 1 : 2,
                        Title = CleanTitle(prevText),
                        Style = "setext"
                    });
                    prevCandidate = false;
                    prevBlank = false;
                    prevWasHeadingOrRule = true;
                    continue;
                }

                Match heading = Heading.Match(line);
                if (heading.Success)
                {
                    string title = CleanTitle(ClosingHashes.Replace(heading.Groups[2].Value, ""));
                    if (title.Length > 0)
                    {
                        int hashOffset = line.IndexOf('#');
                        entries.Add(new TocEntry
                        {
                            Start = lineStart + Math.Max(0, hashOffset),
                            Length = line.Length - Math.Max(0, hashOffset),
                            Level = heading.Groups[1].Value.Length,
                            Title = title,
                            Style = "atx"
                        });
                    }
                    prevCandidate = false;
                    prevBlank = false;
                    prevWasHeadingOrRule = true;
                    continue;
                }

                if (HorizontalRule.IsMatch(line))
                {
                    prevCandidate = false;
                    prevBlank = false;
                    prevWasHeadingOrRule = true;
                    continue;
                }

                Match chapter = ChapterLine.Match(trimmed);
                if (chapter.Success && (prevBlank || prevWasHeadingOrRule) && IsChapterShaped(trimmed))
                {
                    string word = chapter.Groups[1].Value.ToLowerInvariant();
                    int level = (word == "part" || word == "book") ? 1 : 2;
                    entries.Add(new TocEntry
                    {
                        Start = lineStart + leading,
                        Length = trimmed.Length,
                        Level = level,
                        Title = CleanTitle(trimmed),
                        Style = level == 1 ? "part" : "chapter"
                    });
                    prevCandidate = false;
                    prevBlank = false;
                    prevWasHeadingOrRule = true;
                    continue;
                }

                // Ordinary text line: remember it as a possible setext title.
                prevText = trimmed;
                prevStart = lineStart;
                prevOffset = leading;
                prevLength = trimmed.Length;
                prevCandidate = !ListItem.IsMatch(line) && !trimmed.StartsWith(">", StringComparison.Ordinal);
                prevBlank = false;
                prevWasHeadingOrRule = false;
            }
            return entries;
        }

        static bool IsChapterShaped(string trimmed)
        {
            if (trimmed.Length == 0 || trimmed.Length > 70) return false;
            int words = 1;
            foreach (char c in trimmed) if (c == ' ' || c == '\t') words++;
            if (words > 7) return false;
            char last = trimmed[trimmed.Length - 1];
            return last != '.' && last != ',' && last != ';' && last != ':' && last != '!' && last != '?';
        }
    }
}
