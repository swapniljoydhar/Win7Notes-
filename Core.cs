using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Win7Note
{
    // Linear-time word count shared by the status bar, word target and tests.
    public static class WordCounter
    {
        public static int Count(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int count = 0;
            bool inWord = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool word = char.IsLetterOrDigit(c) || c == '_' || c == '\'';
                if (word)
                {
                    if (!inWord)
                    {
                        count++;
                        inWord = true;
                    }
                }
                else inWord = false;
            }
            return count;
        }
    }

    public static class SprintClock
    {
        public const int MinMinutes = 10;
        public const int MaxMinutes = 60;

        public static int ClampMinutes(int minutes)
        {
            if (minutes <= 0) return 25;
            return Math.Max(MinMinutes, Math.Min(MaxMinutes, minutes));
        }

        public static string Format(int seconds)
        {
            if (seconds < 0) seconds = 0;
            return (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
        }
    }

    // Inline #tags for the hybrid organization mode. Headings (# Heading) and fenced code are ignored.
    public static class TagParser
    {
        static readonly Regex InlineTag = new Regex(@"(?<![\p{L}\p{N}_#])#([\p{L}\p{N}_][\p{L}\p{N}_\-/]*)", RegexOptions.Compiled);
        static readonly Regex HeadingLine = new Regex(@"^ {0,3}#{1,6}(?:[ \t]+|$)", RegexOptions.Compiled);
        static readonly Regex FenceLine = new Regex(@"^ {0,3}(`{3,}|~{3,})", RegexOptions.Compiled);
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
                Match fence = FenceLine.Match(line);
                if (fence.Success)
                {
                    string marker = fence.Groups[1].Value;
                    if (!inFence)
                    {
                        inFence = true;
                        fenceChar = marker[0];
                        fenceLength = marker.Length;
                    }
                    else if (marker[0] == fenceChar && marker.Length >= fenceLength)
                    {
                        inFence = false;
                        fenceChar = '\0';
                        fenceLength = 0;
                    }
                    continue;
                }
                if (inFence) continue;
                if (HeadingLine.IsMatch(line)) continue;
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

    // Every filesystem mutation in notebook space goes through these checks so a note name,
    // rename target or wiki-link can never escape the configured notes folder.
    public static class PathSafety
    {
        static readonly HashSet<string> ReservedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        public static string NormalizeRoot(string root)
        {
            if (string.IsNullOrWhiteSpace(root)) return "";
            try
            {
                string full = Path.GetFullPath(root.Trim());
                string pathRoot = Path.GetPathRoot(full);
                if (string.IsNullOrEmpty(pathRoot)) return "";
                while (full.Length > pathRoot.Length && (full.EndsWith("\\") || full.EndsWith("/")))
                    full = full.Substring(0, full.Length - 1);
                return full;
            }
            catch { return ""; }
        }

        public static bool IsWithin(string root, string candidate, bool allowRoot)
        {
            string normalizedRoot = NormalizeRoot(root);
            if (normalizedRoot.Length == 0 || string.IsNullOrWhiteSpace(candidate)) return false;
            string full;
            try { full = Path.GetFullPath(candidate); }
            catch { return false; }
            if (string.Equals(full, normalizedRoot, StringComparison.OrdinalIgnoreCase)) return allowRoot;
            string prefix = normalizedRoot + Path.DirectorySeparatorChar;
            return full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        // Returns a safe single path segment, or null when the name is empty, reserved,
        // contains separators/control characters, or ends in a dot/space.
        public static string SafeFileName(string name)
        {
            if (name == null) return null;
            name = name.Trim();
            if (name.Length == 0 || name == "." || name == "..") return null;
            if (name.EndsWith(".") || name.EndsWith(" ")) return null;
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
            if (name.IndexOf('/') >= 0 || name.IndexOf('\\') >= 0) return null;
            string stem = name;
            int dot = stem.IndexOf('.');
            if (dot >= 0) stem = stem.Substring(0, dot);
            if (ReservedNames.Contains(stem.TrimEnd())) return null;
            return name;
        }

        public static bool IsReparsePoint(string path)
        {
            try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }
            catch { return false; }
        }
    }

    public static class WikiLinks
    {
        public static readonly Regex Pattern = new Regex(@"\[\[([^\[\]\r\n]+)\]\]", RegexOptions.Compiled);
        static readonly string[] NoteExtensions = { ".md", ".markdown", ".txt" };
        static readonly string[] SkippedDirectories = { ".git", ".svn", ".vs", ".idea", "node_modules" };

        public static string NormalizeTarget(string raw)
        {
            if (raw == null) return "";
            string target = raw;
            int bar = target.IndexOf('|');
            if (bar >= 0) target = target.Substring(0, bar);
            int hash = target.IndexOf('#');
            if (hash >= 0) target = target.Substring(0, hash);
            return target.Trim();
        }

        public static string DisplayText(string raw)
        {
            if (raw == null) return "";
            int bar = raw.IndexOf('|');
            if (bar >= 0)
            {
                string alias = raw.Substring(bar + 1).Trim();
                if (alias.Length > 0) return alias;
            }
            return NormalizeTarget(raw);
        }

        static string StripNoteExtension(string value)
        {
            foreach (string extension in NoteExtensions)
                if (value.Length > extension.Length && value.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
                    return value.Substring(0, value.Length - extension.Length);
            return value;
        }

        public static bool IsSafeTitle(string target)
        {
            if (string.IsNullOrWhiteSpace(target)) return false;
            return PathSafety.SafeFileName(target.Trim() + ".md") != null;
        }

        // Finds a note on disk under notesRoot by file name (without extension), breadth-first,
        // ignoring reparse points, tool folders and anything outside the root.
        public static string ResolveOnDisk(string notesRoot, string rawTarget)
        {
            string target = NormalizeTarget(rawTarget);
            if (target.Length == 0) return null;
            target = StripNoteExtension(target);
            if (!IsSafeTitle(target)) return null;
            string root = PathSafety.NormalizeRoot(notesRoot);
            if (root.Length == 0 || !Directory.Exists(root)) return null;

            var queue = new Queue<string>();
            queue.Enqueue(root);
            while (queue.Count > 0)
            {
                string directory = queue.Dequeue();
                string[] files;
                try { files = Directory.GetFiles(directory); }
                catch { files = new string[0]; }
                foreach (string file in files)
                {
                    string extension = Path.GetExtension(file);
                    bool note = false;
                    foreach (string candidate in NoteExtensions)
                        if (extension.Equals(candidate, StringComparison.OrdinalIgnoreCase)) { note = true; break; }
                    if (!note) continue;
                    if (PathSafety.IsReparsePoint(file)) continue;
                    if (string.Equals(Path.GetFileNameWithoutExtension(file), target, StringComparison.OrdinalIgnoreCase))
                        return Path.GetFullPath(file);
                }
                string[] children;
                try { children = Directory.GetDirectories(directory); }
                catch { children = new string[0]; }
                Array.Sort(children, StringComparer.OrdinalIgnoreCase);
                foreach (string child in children)
                {
                    if (PathSafety.IsReparsePoint(child)) continue;
                    string name = Path.GetFileName(child);
                    bool skip = false;
                    foreach (string skipped in SkippedDirectories)
                        if (string.Equals(name, skipped, StringComparison.OrdinalIgnoreCase)) { skip = true; break; }
                    if (!skip) queue.Enqueue(child);
                }
            }
            return null;
        }

        public static int Count(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            return Pattern.Matches(text).Count;
        }
    }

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

    public static class BackupService
    {
        static readonly string[] SkippedDirectories = { ".git", ".svn", ".vs", ".idea", "node_modules" };

        public static string BackupDirectory(string dataDirectory)
        {
            try
            {
                string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (!string.IsNullOrWhiteSpace(documents))
                    return Path.Combine(documents, "Win7Note Backups");
            }
            catch { }
            return Path.Combine(dataDirectory, "Backups");
        }

        // One-click zip of the notebooks folder (plus session and revision checklist).
        // Skips reparse points so a junction can never pull unrelated files into the backup.
        public static string CreateBackup(string notesFolder, string dataDirectory, string destinationDirectory, out int fileCount)
        {
            fileCount = 0;
            string root = PathSafety.NormalizeRoot(notesFolder);
            if (root.Length == 0 || !Directory.Exists(root)) throw new DirectoryNotFoundException("The notebooks folder does not exist.");
            string destination = string.IsNullOrWhiteSpace(destinationDirectory) ? BackupDirectory(dataDirectory) : destinationDirectory;
            Directory.CreateDirectory(destination);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string zipPath = Path.Combine(destination, "Win7Notes-backup-" + stamp + ".zip");
            int suffix = 2;
            while (File.Exists(zipPath)) zipPath = Path.Combine(destination, "Win7Notes-backup-" + stamp + "-" + suffix++ + ".zip");

            string temp = zipPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            string skipInsideNotes = "";
            if (PathSafety.IsWithin(root, destination, true)) skipInsideNotes = Path.GetFullPath(destination);
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
                {
                    int count = 0;
                    AddDirectory(archive, root, "notes", skipInsideNotes, ref count);
                    AddAppFile(archive, dataDirectory, "notepad-session.json", "app/notepad-session.json", ref count);
                    AddAppFile(archive, dataDirectory, "revision-checklist.json", "app/revision-checklist.json", ref count);
                    fileCount = count;
                }
                File.Move(temp, zipPath);
                return zipPath;
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch { }
            }
        }

        static void AddDirectory(ZipArchive archive, string directory, string entryPrefix, string skipDirectory, ref int count)
        {
            string[] files;
            try { files = Directory.GetFiles(directory); }
            catch { files = new string[0]; }
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (string file in files)
            {
                if (PathSafety.IsReparsePoint(file)) continue;
                try
                {
                    string entryName = entryPrefix + "/" + Path.GetFileName(file);
                    ZipArchiveEntry entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
                    using (Stream input = File.OpenRead(file))
                    using (Stream output = entry.Open()) input.CopyTo(output);
                    count++;
                }
                catch { }
            }
            string[] children;
            try { children = Directory.GetDirectories(directory); }
            catch { children = new string[0]; }
            Array.Sort(children, StringComparer.OrdinalIgnoreCase);
            foreach (string child in children)
            {
                if (PathSafety.IsReparsePoint(child)) continue;
                if (!string.IsNullOrEmpty(skipDirectory) && string.Equals(Path.GetFullPath(child), skipDirectory, StringComparison.OrdinalIgnoreCase)) continue;
                string name = Path.GetFileName(child);
                bool skip = false;
                foreach (string skipped in SkippedDirectories)
                    if (string.Equals(name, skipped, StringComparison.OrdinalIgnoreCase)) { skip = true; break; }
                if (skip) continue;
                AddDirectory(archive, child, entryPrefix + "/" + name, skipDirectory, ref count);
            }
        }

        static void AddAppFile(ZipArchive archive, string dataDirectory, string fileName, string entryName, ref int count)
        {
            try
            {
                string path = Path.Combine(dataDirectory ?? "", fileName);
                if (!File.Exists(path)) return;
                ZipArchiveEntry entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
                using (Stream input = File.OpenRead(path))
                using (Stream output = entry.Open()) input.CopyTo(output);
                count++;
            }
            catch { }
        }
    }
}
