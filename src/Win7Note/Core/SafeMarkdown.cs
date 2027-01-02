using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Win7Note
{
    // Safe Markdown -> HTML renderer used by the built-in preview and HTML export.
    // Everything is HTML-encoded first; only vetted inline constructs are re-introduced.
    // Raw HTML, script/style tags, images, event attributes and unsafe URL schemes never survive.
    public static class SafeMarkdown
    {
        static readonly Regex Heading = new Regex(@"^ {0,3}(#{1,6})[ \t]+(.+?)[ \t]*#*[ \t]*$", RegexOptions.Compiled);
        static readonly Regex UnorderedItem = new Regex(@"^ {0,3}[-*+][ \t]+(.*)$", RegexOptions.Compiled);
        static readonly Regex OrderedItem = new Regex(@"^ {0,3}\d+[.)][ \t]+(.*)$", RegexOptions.Compiled);
        static readonly Regex Quote = new Regex(@"^ {0,3}>[ \t]?(.*)$", RegexOptions.Compiled);
        static readonly Regex HorizontalRule = new Regex(@"^ {0,3}([-*_])(?:[ \t]*\1){2,}[ \t]*$", RegexOptions.Compiled);
        static readonly Regex SetextH1 = new Regex(@"^ {0,3}=+[ \t]*$", RegexOptions.Compiled);
        static readonly Regex SetextH2 = new Regex(@"^ {0,3}-+[ \t]*$", RegexOptions.Compiled);
        static readonly Regex Fence = new Regex(@"^ {0,3}(`{3,}|~{3,})", RegexOptions.Compiled);
        static readonly Regex Bold = new Regex(@"\*\*(.+?)\*\*", RegexOptions.Compiled);
        static readonly Regex ItalicStar = new Regex(@"(?<!\*)\*(?!\*)(.+?)(?<!\*)\*(?!\*)", RegexOptions.Compiled);
        static readonly Regex ItalicUnderscore = new Regex(@"(?<![\p{L}\p{N}_])_(?!_)(.+?)(?<!_)_(?![\p{L}\p{N}_])", RegexOptions.Compiled);
        static readonly Regex Strike = new Regex(@"~~(.+?)~~", RegexOptions.Compiled);
        static readonly Regex Placeholder = new Regex("\uE000(\\d+)\uE001", RegexOptions.Compiled);
        static readonly Regex OrderedMarker = new Regex(@"^\d+[.)][ \t]+", RegexOptions.Compiled);

        public static string ToHtml(string markdown, string title)
        {
            var body = new StringBuilder();
            if (!string.IsNullOrEmpty(markdown))
            {
                string normalized = markdown.Replace("\r\n", "\n").Replace('\r', '\n');
                string[] lines = normalized.Split('\n');
                bool inCode = false;
                char codeChar = '\0';
                int codeLength = 0;
                var code = new StringBuilder();
                var paragraph = new StringBuilder();
                string listTag = null;

                for (int index = 0; index < lines.Length; index++)
                {
                    string line = lines[index];
                    Match fence = Fence.Match(line);
                    if (inCode)
                    {
                        if (fence.Success)
                        {
                            string marker = fence.Groups[1].Value;
                            if (marker[0] == codeChar && marker.Length >= codeLength && line.Trim().Length == marker.Length)
                            {
                                body.Append("<pre><code>").Append(HtmlEncode(code.ToString())).Append("</code></pre>\n");
                                code.Length = 0;
                                inCode = false;
                                continue;
                            }
                        }
                        code.Append(line).Append('\n');
                        continue;
                    }
                    if (fence.Success)
                    {
                        FlushParagraph(body, paragraph);
                        CloseList(body, ref listTag);
                        inCode = true;
                        codeChar = fence.Groups[1].Value[0];
                        codeLength = fence.Groups[1].Value.Length;
                        code.Length = 0;
                        continue;
                    }
                    if (line.Trim().Length == 0)
                    {
                        FlushParagraph(body, paragraph);
                        CloseList(body, ref listTag);
                        continue;
                    }
                    Match heading = Heading.Match(line);
                    if (heading.Success)
                    {
                        FlushParagraph(body, paragraph);
                        CloseList(body, ref listTag);
                        int level = heading.Groups[1].Value.Length;
                        body.Append("<h").Append(level).Append(">")
                            .Append(Inline(heading.Groups[2].Value.Trim()))
                            .Append("</h").Append(level).Append(">\n");
                        continue;
                    }
                    if (paragraph.Length > 0 && (SetextH1.IsMatch(line) || SetextH2.IsMatch(line)))
                    {
                        int setextLevel = SetextH1.IsMatch(line) ? 1 : 2;
                        body.Append("<h").Append(setextLevel).Append(">")
                            .Append(Inline(paragraph.ToString()))
                            .Append("</h").Append(setextLevel).Append(">\n");
                        paragraph.Length = 0;
                        CloseList(body, ref listTag);
                        continue;
                    }
                    if (HorizontalRule.IsMatch(line))
                    {
                        FlushParagraph(body, paragraph);
                        CloseList(body, ref listTag);
                        body.Append("<hr>\n");
                        continue;
                    }
                    Match unordered = UnorderedItem.Match(line);
                    if (unordered.Success)
                    {
                        FlushParagraph(body, paragraph);
                        if (listTag != "ul") { CloseList(body, ref listTag); body.Append("<ul>\n"); listTag = "ul"; }
                        body.Append("<li>").Append(InlineListItem(unordered.Groups[1].Value)).Append("</li>\n");
                        continue;
                    }
                    Match ordered = OrderedItem.Match(line);
                    if (ordered.Success)
                    {
                        FlushParagraph(body, paragraph);
                        if (listTag != "ol") { CloseList(body, ref listTag); body.Append("<ol>\n"); listTag = "ol"; }
                        body.Append("<li>").Append(InlineListItem(ordered.Groups[1].Value)).Append("</li>\n");
                        continue;
                    }
                    Match quote = Quote.Match(line);
                    if (quote.Success)
                    {
                        FlushParagraph(body, paragraph);
                        CloseList(body, ref listTag);
                        body.Append("<blockquote>").Append(Inline(quote.Groups[1].Value)).Append("</blockquote>\n");
                        continue;
                    }
                    if (paragraph.Length > 0) paragraph.Append(' ');
                    paragraph.Append(line.Trim());
                }
                if (inCode && code.Length > 0)
                    body.Append("<pre><code>").Append(HtmlEncode(code.ToString())).Append("</code></pre>\n");
                FlushParagraph(body, paragraph);
                CloseList(body, ref listTag);
            }

            string safeTitle = HtmlEncode(string.IsNullOrWhiteSpace(title) ? "Preview" : title);
            return "<!DOCTYPE html>\n<html><head><meta charset=\"utf-8\">" +
                "<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; script-src 'none'; object-src 'none'; img-src 'none'; style-src 'unsafe-inline'\">" +
                "<title>" + safeTitle + "</title>" +
                "<style>body{font-family:Georgia,'Segoe UI',serif;max-width:760px;margin:2rem auto;padding:0 1.25rem;line-height:1.65;color:#2f2a22;background:#fffdf6}" +
                "h1,h2,h3,h4{font-family:'Segoe UI',sans-serif;line-height:1.25;color:#3b2f18}h1{border-bottom:1px solid #d9cfa8;padding-bottom:.3rem}" +
                "code{font-family:Consolas,monospace;background:#f2ecd6;padding:.15em .35em;border-radius:3px;font-size:.92em}" +
                "pre{background:#f2ecd6;padding:1rem;border-radius:5px;overflow:auto}pre code{background:transparent;padding:0}" +
                "blockquote{border-left:3px solid #c9b36b;margin:.8rem 0;padding:.2rem .9rem;color:#5e5030}" +
                "a{color:#7a4e00}.wikilink{color:#7a4e00;border-bottom:1px dashed #b08a3a}.image-alt{color:#7a6a45;font-style:italic}" +
                "li{margin:.2rem 0}hr{border:0;border-top:1px solid #d9cfa8;margin:1.2rem 0}</style></head><body>\n" +
                body.ToString() + "</body></html>";
        }

        static void FlushParagraph(StringBuilder body, StringBuilder paragraph)
        {
            if (paragraph.Length == 0) return;
            body.Append("<p>").Append(Inline(paragraph.ToString())).Append("</p>\n");
            paragraph.Length = 0;
        }

        static void CloseList(StringBuilder body, ref string listTag)
        {
            if (listTag == null) return;
            body.Append("</").Append(listTag).Append(">\n");
            listTag = null;
        }

        static string InlineListItem(string item)
        {
            string trimmed = item.TrimStart();
            if (trimmed.Length >= 3 && trimmed[0] == '[' && trimmed[2] == ']' &&
                (trimmed[1] == ' ' || trimmed[1] == 'x' || trimmed[1] == 'X'))
            {
                bool done = trimmed[1] == 'x' || trimmed[1] == 'X';
                string rest = trimmed.Length > 3 ? trimmed.Substring(3).TrimStart() : "";
                return "<input type=\"checkbox\" disabled" + (done ? " checked" : "") + "> " + Inline(rest);
            }
            return Inline(item);
        }

        static string HtmlEncode(string value)
        {
            return WebUtility.HtmlEncode(value ?? "");
        }

        // Extracts code spans, safe links, wiki links and images (as alt text) into placeholders,
        // encodes all remaining text, then applies emphasis and restores the vetted tokens.
        static string Inline(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            var sb = new StringBuilder();
            var tokens = new List<string>();
            int i = 0;
            while (i < raw.Length)
            {
                char c = raw[i];
                if (c == '`')
                {
                    int end = raw.IndexOf('`', i + 1);
                    if (end > i + 1)
                    {
                        sb.Append(Token(tokens, "<code>" + HtmlEncode(raw.Substring(i + 1, end - i - 1)) + "</code>"));
                        i = end + 1;
                        continue;
                    }
                }
                if (c == '!' && i + 1 < raw.Length && raw[i + 1] == '[')
                {
                    int labelEnd, urlEnd;
                    string label, url;
                    if (TryLink(raw, i + 1, out label, out url, out labelEnd, out urlEnd))
                    {
                        string safeUrl = SafeUrl(url);
                        if (safeUrl == null && IsSafeRelativePath(url)) safeUrl = url.Trim();
                        if (safeUrl != null)
                            sb.Append(Token(tokens, "<img src=\"" + HtmlEncode(safeUrl) + "\" alt=\"" + HtmlEncode(label) + "\">"));
                        else
                            sb.Append(Token(tokens, "<span class=\"image-alt\">[image: " + HtmlEncode(label) + "]</span>"));
                        i = urlEnd;
                        continue;
                    }
                }
                if (c == '[' && !(i + 1 < raw.Length && raw[i + 1] == '['))
                {
                    int labelEnd, urlEnd;
                    string label, url;
                    if (TryLink(raw, i, out label, out url, out labelEnd, out urlEnd))
                    {
                        string safeUrl = SafeUrl(url);
                        if (safeUrl != null)
                        {
                            string anchor = "<a href=\"" + HtmlEncode(safeUrl) + "\" target=\"_blank\" rel=\"noopener noreferrer\">" +
                                Inline(label) + "</a>";
                            sb.Append(Token(tokens, anchor));
                        }
                        else
                        {
                            sb.Append(Inline(label));
                        }
                        i = urlEnd;
                        continue;
                    }
                }
                if (c == '[' && i + 1 < raw.Length && raw[i + 1] == '[')
                {
                    int close = raw.IndexOf("]]", i + 2, StringComparison.Ordinal);
                    if (close > i + 2)
                    {
                        string inner = raw.Substring(i + 2, close - i - 2);
                        string target = WikiLinks.NormalizeTarget(inner);
                        if (target.Length > 0)
                        {
                            string display = WikiLinks.DisplayText(inner);
                            sb.Append(Token(tokens, "<span class=\"wikilink\">" + HtmlEncode(display) + "</span>"));
                            i = close + 2;
                            continue;
                        }
                    }
                }
                sb.Append(c);
                i++;
            }

            string encoded = HtmlEncode(sb.ToString());
            encoded = Bold.Replace(encoded, "<strong>$1</strong>");
            encoded = Strike.Replace(encoded, "<del>$1</del>");
            encoded = ItalicStar.Replace(encoded, "<em>$1</em>");
            encoded = ItalicUnderscore.Replace(encoded, "<em>$1</em>");
            encoded = Placeholder.Replace(encoded, delegate(Match match)
            {
                int index;
                if (!int.TryParse(match.Groups[1].Value, out index)) return "";
                return index >= 0 && index < tokens.Count ? tokens[index] : "";
            });
            return encoded;
        }

        static string Token(List<string> tokens, string html)
        {
            tokens.Add(html);
            return "\uE000" + (tokens.Count - 1) + "\uE001";
        }

        // Parses [label](url) starting at the '[' at start.
        static bool TryLink(string raw, int start, out string label, out string url, out int labelEnd, out int urlEnd)
        {
            label = null; url = null; labelEnd = -1; urlEnd = -1;
            int closeLabel = raw.IndexOf(']', start + 1);
            if (closeLabel < 0 || closeLabel + 1 >= raw.Length || raw[closeLabel + 1] != '(') return false;
            int depth = 0;
            int closeUrl = -1;
            for (int i = closeLabel + 2; i < raw.Length; i++)
            {
                char ch = raw[i];
                if (ch == '(') depth++;
                else if (ch == ')')
                {
                    if (depth == 0) { closeUrl = i; break; }
                    depth--;
                }
                else if (ch == '\n' || ch == '\r') return false;
            }
            if (closeUrl < 0) return false;
            label = raw.Substring(start + 1, closeLabel - start - 1);
            url = raw.Substring(closeLabel + 2, closeUrl - closeLabel - 2);
            labelEnd = closeLabel;
            urlEnd = closeUrl + 1;
            return true;
        }

        // Local attachment paths ("attachments/x.png", "../img/y.jpg") are safe to
        // emit as <img src> in exported HTML; anything scheme-like is not.
        public static bool IsSafeRelativePath(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            string trimmed = url.Trim();
            if (trimmed.Length > 2048 || trimmed.StartsWith("//")) return false;
            foreach (char c in trimmed)
                if (char.IsControl(c) || char.IsWhiteSpace(c)) return false;
            int colon = trimmed.IndexOf(':');
            int slash = trimmed.IndexOf('/');
            return colon < 0 || (slash >= 0 && slash < colon);
        }

        public static string SafeUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return null;
            string trimmed = url.Trim();
            if (trimmed.Length > 2048) return null;
            foreach (char c in trimmed)
                if (char.IsControl(c) || char.IsWhiteSpace(c)) return null;
            Uri parsed;
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out parsed)) return null;
            string scheme = parsed.Scheme.ToLowerInvariant();
            if (scheme != "http" && scheme != "https" && scheme != "mailto") return null;
            return trimmed;
        }
    }
}
