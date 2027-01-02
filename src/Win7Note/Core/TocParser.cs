using System;
using System.Collections.Generic;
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
    // Block constructs (headings, setext, rules, fences) come from MarkdownText so
    // the outline and the renderers can never disagree about what a document is.
    public static class TocParser
    {
        static readonly Regex ChapterLine = new Regex(@"^(part|book|chapter|prologue|epilogue|introduction|conclusion|appendix)\b([^.!?;,:]*)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static readonly Regex ListItem = new Regex(@"^\s*([-*+]\s|\d+[.)]\s)", RegexOptions.Compiled);

        // Shared with the posting-text strippers — one implementation, one result.
        public static string CleanTitle(string raw)
        {
            return MarkdownText.CleanTitle(raw);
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

                if (inFence)
                {
                    if (MarkdownText.TryFenceClose(line, fenceMarker, fenceLength))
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
                char openMarker;
                int openLength;
                if (MarkdownText.TryFenceOpen(line, out openMarker, out openLength))
                {
                    inFence = true;
                    fenceMarker = openMarker;
                    fenceLength = openLength;
                    prevCandidate = false;
                    prevBlank = false;
                    prevWasHeadingOrRule = false;
                    continue;
                }

                if (trimmed.Length == 0)
                {
                    prevCandidate = false;
                    prevBlank = true;
                    prevWasHeadingOrRule = false;
                    continue;
                }

                Match setext = MarkdownText.SetextUnderline.Match(line);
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

                Match heading = MarkdownText.Heading.Match(line);
                if (heading.Success)
                {
                    // The shared heading regex already strips closing hashes ("## T ##" -> "T").
                    string title = CleanTitle(heading.Groups[2].Value);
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

                if (MarkdownText.IsHorizontalRule(line))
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
