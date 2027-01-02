using System;
using System.Text.RegularExpressions;

namespace Win7Note
{
    // One source of truth for the Markdown constructs every parser here recognises.
    // TocParser, TagParser, SafeMarkdown and PostingText used to carry their own
    // fence scanners (three dialects that disagreed on "``` junk"), four heading
    // regexes, five wiki-link and six markdown-link regexes, and two different
    // horizontal-rule detectors — one of which was the backtracking-prone regex
    // that once froze the UI (see PostingText's scanner comment). They now share
    // these primitives so the document model cannot drift between parsers again.
    //
    // Fence closing follows CommonMark: same marker character, at least as long
    // as the opening run, and nothing else on the line. Opening allows an info
    // string ("```md"). Up to three leading spaces are tolerated.
    public static class MarkdownText
    {
        // ---- block constructs ----------------------------------------------------

        // ATX heading with optional closing hashes ("## Title ##" -> "Title").
        public static readonly Regex Heading = new Regex(@"^ {0,3}(#{1,6})[ \t]+(.+?)[ \t]*#*[ \t]*$", RegexOptions.Compiled);

        // Heading-start detector: matches bare "#" lines too (TagParser skips them).
        public static readonly Regex HeadingStart = new Regex(@"^ {0,3}#{1,6}(?:[ \t]+|$)", RegexOptions.Compiled);

        // Setext underline: "=..." is H1, "-..." is H2.
        public static readonly Regex SetextUnderline = new Regex(@"^ {0,3}(=+|-+)[ \t]*$", RegexOptions.Compiled);

        static readonly Regex FenceLine = new Regex(@"^ {0,3}(`{3,}|~{3,})", RegexOptions.Compiled);

        // Opening fence: returns the marker character and run length.
        public static bool TryFenceOpen(string line, out char marker, out int length)
        {
            marker = '\0';
            length = 0;
            if (string.IsNullOrEmpty(line)) return false;
            Match m = FenceLine.Match(line);
            if (!m.Success) return false;
            string run = m.Groups[1].Value;
            marker = run[0];
            length = run.Length;
            return true;
        }

        // Closing fence: same character, run at least as long as the opener, and
        // the trimmed line is nothing but that run ("``` junk" does NOT close).
        public static bool TryFenceClose(string line, char openMarker, int openLength)
        {
            if (string.IsNullOrEmpty(line) || openMarker == '\0') return false;
            Match m = FenceLine.Match(line);
            if (!m.Success) return false;
            string run = m.Groups[1].Value;
            if (run[0] != openMarker || run.Length < openLength) return false;
            return line.Trim().Length == run.Length;
        }

        // Linear-time rule/scene detection on an already-trimmed line: three or
        // more of `marker` separated only by spaces/tabs ("* * *", "---", "___").
        // Replaces the old regex form whose backreferences backtracked
        // combinatorially on hostile input and froze the UI.
        public static bool IsMarkerLine(string trimmedLine, char marker)
        {
            if (string.IsNullOrEmpty(trimmedLine)) return false;
            int count = 0;
            foreach (char c in trimmedLine)
            {
                if (c == marker) count++;
                else if (c != ' ' && c != '\t') return false;
            }
            return count >= 3;
        }

        // Horizontal rule on a raw line: up to three leading spaces, then a
        // marker line of -, * or _ (recognises exactly what the old
        // ^ {0,3}([-*_])(?:[ \t]*\1){2,}[ \t]*$ regex recognised, in linear time).
        public static bool IsHorizontalRule(string line)
        {
            if (string.IsNullOrEmpty(line)) return false;
            int lead = 0;
            while (lead < line.Length && line[lead] == ' ') lead++;
            if (lead > 3) return false;
            if (lead == line.Length) return false;
            char marker = line[lead];
            if (marker != '-' && marker != '*' && marker != '_') return false;
            return IsMarkerLine(line.Substring(lead), marker);
        }

        // ---- inline constructs ---------------------------------------------------

        // [[Target]] or [[Target|Display]] — alias-aware, used by every stripper.
        public static readonly Regex WikiLink = new Regex(@"\[\[([^\]|]+)(?:\|([^\]]*))?\]\]", RegexOptions.Compiled);

        // ![alt](url) — permissive URL (matches CleanTitle/StripInlineLinks exactly).
        public static readonly Regex MarkdownImage = new Regex(@"!\[([^\]]*)\]\(([^)]*)\)", RegexOptions.Compiled);

        // [label](url) — label-only strip form (CleanTitle).
        public static readonly Regex MarkdownLinkLabel = new Regex(@"\[([^\]]*)\]\([^)]*\)", RegexOptions.Compiled);

        // [label](url "title") — strict form with a URL group (posting text).
        public static readonly Regex MarkdownLink = new Regex(@"\[([^\]]+)\]\(([^)\s]+)(?:\s+""[^""]*"")?\)", RegexOptions.Compiled);

        // <https://…> / <www.…> autolinks.
        public static readonly Regex AutoLink = new Regex(@"<((?:https?://|www\.)[^>\s]+)>", RegexOptions.Compiled);

        // Any remaining raw HTML tag (stripped from every flattened flavor).
        public static readonly Regex HtmlTag = new Regex(@"<[^>]+>", RegexOptions.Compiled);

        // ---- flattened titles ----------------------------------------------------

        // Plain-text title for outlines: images and links collapse to their labels,
        // wiki links to their display text, emphasis/code markers are dropped and
        // whitespace collapses. Previously lived in TocParser; shared so posting
        // text and TOC titles can never drift apart.
        public static string CleanTitle(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string t = raw.Trim();
            t = MarkdownImage.Replace(t, "$1");
            t = MarkdownLinkLabel.Replace(t, "$1");
            t = WikiLink.Replace(t, delegate(Match m)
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
    }
}