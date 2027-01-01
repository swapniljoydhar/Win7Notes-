using System;
using System.Collections.Generic;
using System.Net;
using System.Text.RegularExpressions;

namespace Win7Note
{
    // Converts a Markdown chapter into clean plain text ready to paste into a
    // publisher's editor (Royal Road, Scribble Hub, Wattpad, ...): headings and
    // emphasis become plain words, wiki/Markdown links become readable text,
    // code fences and tables are flattened, HTML tags are stripped.
    public static class PostingText
    {
        static readonly Regex SetextPattern = new Regex(@"^(=+|-+)$", RegexOptions.Compiled);
        static readonly Regex RulePattern = new Regex(@"^([-*_])(\s*\1\s*){2,}$", RegexOptions.Compiled);
        static readonly Regex TableSeparatorPattern = new Regex(@"^\|?[\s:\-|]+\|?$", RegexOptions.Compiled);

        public static string Convert(string markdown)
        {
            if (string.IsNullOrEmpty(markdown)) return "";
            string normalized = markdown.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = normalized.Split('\n');
            var output = new List<string>();
            bool inFence = false;
            bool previousWasText = false;
            foreach (string rawLine in lines)
            {
                string line = rawLine ?? "";
                string trimmed = line.Trim();
                if (trimmed.StartsWith("```"))
                {
                    inFence = !inFence;
                    previousWasText = false;
                    continue;
                }
                if (inFence)
                {
                    output.Add(line);
                    previousWasText = trimmed.Length > 0;
                    continue;
                }
                if (SetextPattern.IsMatch(trimmed))
                {
                    // A setext underline (previous line was a heading) or a rule — either way the line itself goes.
                    previousWasText = false;
                    continue;
                }
                if (RulePattern.IsMatch(trimmed))
                {
                    previousWasText = false;
                    continue;
                }

                string text = line;
                while (true)
                {
                    string t = text.TrimStart();
                    if (!t.StartsWith(">")) break;
                    text = t.Substring(1);
                    if (text.StartsWith(" ")) text = text.Substring(1);
                }

                if (trimmed.StartsWith("|"))
                {
                    if (TableSeparatorPattern.IsMatch(trimmed) && trimmed.IndexOf('-') >= 0)
                    {
                        previousWasText = false;
                        continue;
                    }
                    text = string.Join("  ", TableCells(text));
                    output.Add(text);
                    previousWasText = text.Trim().Length > 0;
                    continue;
                }

                text = Regex.Replace(text, @"^\s{0,3}#{1,6}\s+", "");
                text = Regex.Replace(text, @"\s+#+\s*$", "");
                text = ConvertInline(text);
                output.Add(text);
                previousWasText = text.Trim().Length > 0;
            }
            string result = string.Join("\n", output.ToArray()).Trim();
            return result.Length == 0 ? "" : result + "\n";
        }

        static List<string> TableCells(string line)
        {
            var cells = new List<string>();
            foreach (string cell in line.Trim().Trim('|').Split('|'))
                cells.Add(ConvertInline(cell.Trim()));
            return cells;
        }

        public static string ConvertInline(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string s = text;
            s = Regex.Replace(s, @"!\[([^\]]*)\]\([^)]*\)", "$1");
            s = Regex.Replace(s, @"\[\[([^\]|]+)(?:\|([^\]]+))?\]\]", delegate(Match m)
            {
                string shown = m.Groups[2].Value;
                return !string.IsNullOrEmpty(shown) ? shown : m.Groups[1].Value.Trim();
            });
            s = Regex.Replace(s, @"\[([^\]]+)\]\(([^)\s]+)(?:\s+""[^""]*"")?\)", "$1 ($2)");
            s = Regex.Replace(s, @"<((?:https?://|www\.)[^>\s]+)>", "$1");
            s = Regex.Replace(s, @"`+([^`]*)`+", "$1");
            for (int i = 0; i < 2; i++)
            {
                s = Regex.Replace(s, @"\*\*([^*]+)\*\*", "$1");
                s = Regex.Replace(s, @"__([^_]+)__", "$1");
            }
            s = Regex.Replace(s, @"\*([^*]+)\*", "$1");
            s = Regex.Replace(s, @"(?<![\w])_([^_]+)_(?![\w])", "$1");
            s = Regex.Replace(s, @"~~([^~]+)~~", "$1");
            s = Regex.Replace(s, @"<[^>]+>", "");
            try { s = WebUtility.HtmlDecode(s); } catch { }
            return s;
        }
    }
}
