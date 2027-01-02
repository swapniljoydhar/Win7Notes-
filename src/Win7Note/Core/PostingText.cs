using System;
using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Win7Note
{
    // Converts a Markdown chapter into publisher-ready clipboard content.
    // One block parse feeds three flavors so they can never drift apart:
    // plain text, an HTML fragment (CF_HTML bytes for rich editors such as
    // Webnovel's Inkstone), and RTF (Word and other rich editors). The leading
    // chapter heading is dropped from the body on request because Webnovel
    // takes the chapter title in its own field — see ExtractTitle.
    public static class PostingText
    {
        sealed class Block
        {
            public string Kind; // p, h, list, quote, scene, code
            public int Level;
            public string Text;
        }

        static readonly Regex SetextPattern = new Regex(@"^(=+|-+)$", RegexOptions.Compiled);
        // Rule/scene detection is a hand scanner, not a regex: the old patterns
        // put \s* on BOTH sides of each repetition, so the whitespace between
        // markers could be attributed either way — on a hostile "- - - … !"
        // line the regex backtracked combinatorially and froze the UI.
        static bool IsRuleOrSceneLine(string trimmed, char marker)
        {
            if (string.IsNullOrEmpty(trimmed)) return false;
            int count = 0;
            foreach (char c in trimmed)
            {
                if (c == marker) count++;
                else if (c != ' ' && c != '\t') return false;
            }
            return count >= 3;
        }
        static readonly Regex HeadingPattern = new Regex(@"^\s{0,3}(#{1,6})\s+(.*?)\s*$", RegexOptions.Compiled);
        static readonly Regex TableSeparatorPattern = new Regex(@"^\|?[\s:\-|]+\|?$", RegexOptions.Compiled);
        static readonly Regex BulletPattern = new Regex(@"^\s*[-*+]\s+(.*)$", RegexOptions.Compiled);
        static readonly Regex OrderedPattern = new Regex(@"^\s*(\d+[.)])\s+(.*)$", RegexOptions.Compiled);
        static readonly Regex StandaloneChapterPattern = new Regex(@"^(Chapter|Part|Book|Prologue|Epilogue)\s+(\d+|[A-Za-z]+)(?:\s*[:\-—].*)?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static string Convert(string markdown)
        {
            return Convert(markdown, false);
        }

        public static string Convert(string markdown, bool stripLeadingTitle)
        {
            List<Block> blocks = ParseBlocks(markdown, stripLeadingTitle);
            var parts = new List<string>();
            foreach (Block block in blocks)
            {
                string part;
                if (block.Kind == "code") part = block.Text ?? "";
                else if (block.Kind == "scene") part = "* * *";
                else part = ConvertInline(block.Text ?? "");
                if (part.Trim().Length > 0 || block.Kind == "code") parts.Add(part);
            }
            string result = string.Join("\n\n", parts.ToArray()).Trim();
            return result.Length == 0 ? "" : result + "\n";
        }

        public static string ExtractTitle(string markdown)
        {
            if (string.IsNullOrEmpty(markdown)) return "";
            List<Block> blocks = ParseBlocks(markdown, false);
            if (blocks.Count > 0 && blocks[0].Kind == "h")
                return ConvertInline(blocks[0].Text ?? "").Trim();
            string normalized = markdown.Replace("\r\n", "\n").Replace('\r', '\n');
            foreach (string rawLine in normalized.Split('\n'))
            {
                string line = (rawLine ?? "").Trim();
                if (line.Length == 0) continue;
                if (StandaloneChapterPattern.IsMatch(line)) return ConvertInline(line).Trim();
                break;
            }
            return "";
        }

        public static string ToHtmlFragment(string markdown, bool stripLeadingTitle)
        {
            List<Block> blocks = ParseBlocks(markdown, stripLeadingTitle);
            var html = new List<string>();
            foreach (Block block in blocks)
            {
                if (block.Kind == "code")
                    html.Add("<p>" + EscapeHtml(block.Text ?? "").Replace("\n", "<br>\n") + "</p>");
                else if (block.Kind == "scene")
                    html.Add("<p style=\"text-align:center\">* * *</p>");
                else if (block.Kind == "h")
                    html.Add("<p><strong>" + InlineHtml(block.Text ?? "") + "</strong></p>");
                else if (block.Kind == "list")
                    html.Add("<p>" + InlineHtml(ListHtmlText(block.Text ?? "")) + "</p>");
                else
                    html.Add("<p>" + InlineHtml(block.Text ?? "") + "</p>");
            }
            return "<html>\r\n<body>\r\n<!--StartFragment-->\r\n"
                + string.Join("\r\n", html.ToArray())
                + (html.Count > 0 ? "\r\n" : "")
                + "<!--EndFragment-->\r\n</body>\r\n</html>";
        }

        // Full CF_HTML clipboard payload with byte-exact fragment offsets.
        public static byte[] ToClipboardHtmlBytes(string markdown, bool stripLeadingTitle)
        {
            string fragment = ToHtmlFragment(markdown, stripLeadingTitle);
            string template = "Version:0.9\r\nStartHTML:{0000000000}\r\nEndHTML:{0000000000}\r\nStartFragment:{0000000000}\r\nEndFragment:{0000000000}\r\n";
            int headerBytes = Encoding.UTF8.GetByteCount(template);
            byte[] fragmentBytes = Encoding.UTF8.GetBytes(fragment);
            int startMarker = fragment.IndexOf("<!--StartFragment-->");
            int endMarker = fragment.IndexOf("<!--EndFragment-->");
            int startFragment = headerBytes + Encoding.UTF8.GetByteCount(fragment.Substring(0, startMarker + "<!--StartFragment-->".Length));
            int endFragment = headerBytes + Encoding.UTF8.GetByteCount(fragment.Substring(0, endMarker));
            string header = string.Format("Version:0.9\r\nStartHTML:{0:D10}\r\nEndHTML:{1:D10}\r\nStartFragment:{2:D10}\r\nEndFragment:{3:D10}\r\n",
                0, headerBytes + fragmentBytes.Length, startFragment, endFragment);
            byte[] headerArr = Encoding.UTF8.GetBytes(header);
            byte[] all = new byte[headerArr.Length + fragmentBytes.Length];
            Buffer.BlockCopy(headerArr, 0, all, 0, headerArr.Length);
            Buffer.BlockCopy(fragmentBytes, 0, all, headerArr.Length, fragmentBytes.Length);
            return all;
        }

        public static string ToRtf(string markdown, bool stripLeadingTitle)
        {
            List<Block> blocks = ParseBlocks(markdown, stripLeadingTitle);
            var sb = new StringBuilder();
            sb.Append("{\\rtf1\\ansi\\uc1\\deff0{\\fonttbl{\\f0 Georgia;}}\\f0\\fs24 ");
            foreach (Block block in blocks)
            {
                if (block.Kind == "code")
                {
                    sb.Append("\\pard\\ql ");
                    sb.Append(EscapeRtf(block.Text ?? "").Replace("\n", "\\line\n"));
                    sb.Append("\\par\n");
                }
                else if (block.Kind == "scene")
                {
                    sb.Append("\\pard\\qc * * *\\par\n\\pard\\ql ");
                }
                else if (block.Kind == "h")
                {
                    sb.Append("\\pard\\ql {\\b ");
                    sb.Append(InlineRtf(block.Text ?? ""));
                    sb.Append("\\b0}\\par\n");
                }
                else
                {
                    sb.Append("\\pard\\ql ");
                    sb.Append(InlineRtf(block.Text ?? ""));
                    sb.Append("\\par\n");
                }
            }
            sb.Append("}");
            return sb.ToString();
        }

        static List<Block> ParseBlocks(string markdown, bool stripLeadingTitle)
        {
            var blocks = new List<Block>();
            if (string.IsNullOrEmpty(markdown)) return blocks;
            string normalized = markdown.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = normalized.Split('\n');
            var paraLines = new List<string>();
            int i = 0;
            while (i < lines.Length)
            {
                string line = lines[i] ?? "";
                string trimmed = line.Trim();

                if (trimmed.StartsWith("```"))
                {
                    FlushParagraph(blocks, paraLines);
                    i++;
                    var fence = new List<string>();
                    while (i < lines.Length && !(lines[i] ?? "").Trim().StartsWith("```"))
                    {
                        fence.Add(lines[i] ?? "");
                        i++;
                    }
                    if (i < lines.Length) i++;
                    blocks.Add(new Block { Kind = "code", Text = string.Join("\n", fence.ToArray()) });
                    continue;
                }
                if (trimmed.Length == 0)
                {
                    FlushParagraph(blocks, paraLines);
                    i++;
                    continue;
                }
                if (SetextPattern.IsMatch(trimmed))
                {
                    if (paraLines.Count == 1)
                    {
                        blocks.Add(new Block
                        {
                            Kind = "h",
                            Level = trimmed.StartsWith("=") ? 1 : 2,
                            Text = paraLines[0].Trim()
                        });
                        paraLines.Clear();
                    }
                    else
                    {
                        FlushParagraph(blocks, paraLines);
                    }
                    i++;
                    continue;
                }
                if (IsRuleOrSceneLine(trimmed, '*'))
                {
                    FlushParagraph(blocks, paraLines);
                    blocks.Add(new Block { Kind = "scene", Text = "" });
                    i++;
                    continue;
                }
                if (IsRuleOrSceneLine(trimmed, '-') || IsRuleOrSceneLine(trimmed, '*') || IsRuleOrSceneLine(trimmed, '_'))
                {
                    FlushParagraph(blocks, paraLines);
                    i++;
                    continue;
                }
                Match heading = HeadingPattern.Match(line);
                if (heading.Success)
                {
                    FlushParagraph(blocks, paraLines);
                    string headingText = Regex.Replace(heading.Groups[2].Value, @"\s+#+\s*$", "").Trim();
                    blocks.Add(new Block { Kind = "h", Level = heading.Groups[1].Value.Length, Text = headingText });
                    i++;
                    continue;
                }
                if (line.TrimStart().StartsWith(">"))
                {
                    FlushParagraph(blocks, paraLines);
                    var quoteLines = new List<string>();
                    while (i < lines.Length && (lines[i] ?? "").TrimStart().StartsWith(">"))
                    {
                        string t = (lines[i] ?? "").TrimStart().Substring(1);
                        if (t.StartsWith(" ")) t = t.Substring(1);
                        quoteLines.Add(t);
                        i++;
                    }
                    blocks.Add(new Block { Kind = "quote", Text = string.Join("\n", quoteLines.ToArray()) });
                    continue;
                }
                Match bullet = BulletPattern.Match(line);
                Match ordered = OrderedPattern.Match(line);
                if (bullet.Success || ordered.Success)
                {
                    FlushParagraph(blocks, paraLines);
                    if (bullet.Success)
                        blocks.Add(new Block { Kind = "list", Text = "- " + bullet.Groups[1].Value.Trim() });
                    else
                        blocks.Add(new Block { Kind = "list", Text = ordered.Groups[1].Value + " " + ordered.Groups[2].Value.Trim() });
                    i++;
                    continue;
                }
                if (trimmed.StartsWith("|"))
                {
                    FlushParagraph(blocks, paraLines);
                    var cellRows = new List<string>();
                    while (i < lines.Length && (lines[i] ?? "").Trim().StartsWith("|"))
                    {
                        string t = (lines[i] ?? "").Trim();
                        if (!(TableSeparatorPattern.IsMatch(t) && t.IndexOf('-') >= 0))
                            cellRows.Add(string.Join("  ", TableCellTexts(t).ToArray()));
                        i++;
                    }
                    if (cellRows.Count > 0)
                        blocks.Add(new Block { Kind = "p", Text = string.Join("\n", cellRows.ToArray()) });
                    continue;
                }
                paraLines.Add(line);
                i++;
            }
            FlushParagraph(blocks, paraLines);

            if (stripLeadingTitle && blocks.Count > 0)
            {
                if (blocks[0].Kind == "h" && blocks[0].Level == 1)
                {
                    blocks.RemoveAt(0);
                }
                else if (blocks[0].Kind == "p")
                {
                    string[] blockLines = (blocks[0].Text ?? "").Split('\n');
                    if (blockLines.Length > 0 && StandaloneChapterPattern.IsMatch(blockLines[0].Trim()))
                    {
                        if (blockLines.Length == 1)
                        {
                            blocks.RemoveAt(0);
                        }
                        else
                        {
                            blocks[0].Text = string.Join("\n", blockLines, 1, blockLines.Length - 1);
                        }
                    }
                }
            }
            return blocks;
        }

        static void FlushParagraph(List<Block> blocks, List<string> paraLines)
        {
            if (paraLines.Count == 0) return;
            blocks.Add(new Block { Kind = "p", Text = string.Join("\n", paraLines.ToArray()) });
            paraLines.Clear();
        }

        static List<string> TableCellTexts(string line)
        {
            var cells = new List<string>();
            foreach (string cell in line.Trim().Trim('|').Split('|')) cells.Add(cell.Trim());
            return cells;
        }

        static string ListHtmlText(string text)
        {
            if (text.StartsWith("- [ ]") || text.StartsWith("- [x]") || text.StartsWith("- [X]")) return text;
            if (text.StartsWith("- ")) return "• " + text.Substring(2);
            return text;
        }

        static string StripInlineLinks(string s)
        {
            s = Regex.Replace(s, @"!\[([^\]]*)\]\([^)]*\)", "$1");
            s = Regex.Replace(s, @"\[\[([^\]|]+)(?:\|([^\]]+))?\]\]", delegate(Match m)
            {
                string shown = m.Groups[2].Value;
                return !string.IsNullOrEmpty(shown) ? shown : m.Groups[1].Value.Trim();
            });
            s = Regex.Replace(s, @"\[([^\]]+)\]\(([^)\s]+)(?:\s+""[^""]*"")?\)", "$1");
            s = Regex.Replace(s, @"<((?:https?://|www\.)[^>\s]+)>", "$1");
            s = Regex.Replace(s, @"<[^>]+>", "");
            return s;
        }

        public static string InlineHtml(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string s;
            try { s = WebUtility.HtmlDecode(text); } catch { s = text; }
            s = StripInlineLinks(s);
            s = Regex.Replace(s, @"`+([^`]*)`+", "$1");
            s = EscapeHtml(s);
            s = Regex.Replace(s, @"\*\*\*([^*]+)\*\*\*", "<strong><em>$1</em></strong>");
            s = Regex.Replace(s, @"\*\*([^*]+)\*\*", "<strong>$1</strong>");
            s = Regex.Replace(s, @"__([^_]+)__", "<strong>$1</strong>");
            s = Regex.Replace(s, @"\*([^*]+)\*", "<em>$1</em>");
            s = Regex.Replace(s, @"(?<![\w])_([^_]+)_(?![\w])", "<em>$1</em>");
            s = Regex.Replace(s, @"~~([^~]+)~~", "<s>$1</s>");
            return s.Replace("\n", "<br>\n");
        }

        public static string InlineRtf(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string s = StripInlineLinks(text);
            s = Regex.Replace(s, @"`+([^`]*)`+", "$1");
            s = EscapeRtf(s);
            s = Regex.Replace(s, @"\*\*\*([^*]+)\*\*\*", "{\\b\\i $1\\i0\\b0 }");
            s = Regex.Replace(s, @"\*\*([^*]+)\*\*", "{\\b $1\\b0}");
            s = Regex.Replace(s, @"__([^_]+)__", "{\\b $1\\b0}");
            s = Regex.Replace(s, @"\*([^*]+)\*", "{\\i $1\\i0}");
            s = Regex.Replace(s, @"(?<![\w])_([^_]+)_(?![\w])", "{\\i $1\\i0}");
            s = Regex.Replace(s, @"~~([^~]+)~~", "$1");
            return s.Replace("\n", "\\line\n");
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

        static string EscapeHtml(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }

        static string EscapeRtf(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder();
            foreach (char c in s)
            {
                if (c == '\\') sb.Append("\\\\");
                else if (c == '{') sb.Append("\\{");
                else if (c == '}') sb.Append("\\}");
                else if (c == '\n' || c == '\r' || c == '\t') sb.Append(c);
                else if (c < 32 || c > 126)
                {
                    int value = c;
                    if (value > 32767) value -= 65536;
                    sb.Append("\\u");
                    sb.Append(value);
                    sb.Append('?');
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
