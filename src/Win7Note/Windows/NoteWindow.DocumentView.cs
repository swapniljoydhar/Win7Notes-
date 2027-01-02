using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Win7Note
{
    // Docs-style rendered document view (F9): Markdown shown formatted like a word
    // processor, with a clickable outline. Every rendered character maps back to its
    // source offset, so clicking in the document moves the editor caret to the same
    // place, and outline jumps scroll both views to the heading.
    public sealed partial class NoteWindow
    {
        Panel documentHost;
        RichTextBox docView;
        ListBox docOutline;
        bool documentViewOn;
        bool docRendering;
        bool docSync;
        readonly List<int> docMap = new List<int>();
        readonly Dictionary<int, int> headingDocPos = new Dictionary<int, int>();
        readonly Dictionary<int, string> docImagePaths = new Dictionary<int, string>();
        readonly Dictionary<string, Font> docFonts = new Dictionary<string, Font>();
        int fadeParaStart = -1;
        int fadeParaEnd = -1;
        Font tocBoldFont;

        static readonly Regex DocFence = new Regex(@"^ {0,3}(`{3,}|~{3,})", RegexOptions.Compiled);
        static readonly Regex DocSetext = new Regex(@"^ {0,3}(=+|-+)[ \t]*$", RegexOptions.Compiled);
        static readonly Regex DocUnordered = new Regex(@"^(\s*)[-*+][ \t]+(.*)$", RegexOptions.Compiled);
        static readonly Regex DocOrdered = new Regex(@"^(\s*)(\d+[.)])[ \t]+(.*)$", RegexOptions.Compiled);
        static readonly Regex DocQuote = new Regex(@"^ {0,3}>[ \t]?(.*)$", RegexOptions.Compiled);
        static readonly Regex DocHr = new Regex(@"^ {0,3}([-*_])(?:[ \t]*\1){2,}[ \t]*$", RegexOptions.Compiled);

        internal bool DocumentViewVisible { get { return documentViewOn; } }

        Font DocFont(string family, float size, FontStyle style)
        {
            string key = family + "|" + size.ToString("0.##") + "|" + (int)style;
            Font font;
            if (!docFonts.TryGetValue(key, out font))
            {
                font = new Font(family, size, style);
                docFonts[key] = font;
            }
            return font;
        }

        Font DocVariant(Font baseFont, FontStyle add)
        {
            return DocFont(baseFont.FontFamily.Name, baseFont.Size, baseFont.Style | add);
        }

        void DisposeDocumentViewFonts()
        {
            foreach (Font font in docFonts.Values) font.Dispose();
            docFonts.Clear();
            if (tocBoldFont != null) { tocBoldFont.Dispose(); tocBoldFont = null; }
        }

        void BuildDocumentView()
        {
            documentHost = new Panel { Dock = DockStyle.Fill, Visible = false, BackColor = palette.Editor };

            var outlinePanel = new Panel { Dock = DockStyle.Right, Width = 252, BackColor = palette.Panel, Padding = new Padding(0) };
            var outlineHeader = new SectionHeader(palette) { Text = "Outline", Dock = DockStyle.Top };
            outlinePanel.Controls.Add(outlineHeader);
            docOutline = new ListBox
            {
                Dock = DockStyle.Fill,
                IntegralHeight = false,
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                BackColor = palette.Editor,
                ForeColor = palette.Text
            };
            docOutline.DrawItem += DrawDocOutlineItem;
            docOutline.SelectedIndexChanged += delegate
            {
                if (docSync || docRendering) return;
                int i = docOutline.SelectedIndex;
                if (i >= 0 && i < tocEntries.Count) ScrollDocToEntry(i, true);
            };
            docOutline.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                int index = docOutline.IndexFromPoint(e.Location);
                if (index >= 0 && index == docOutline.SelectedIndex && index < tocEntries.Count) ScrollDocToEntry(index, true);
            };
            outlinePanel.Controls.Add(docOutline);
            documentHost.Controls.Add(outlinePanel);

            docView = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                WordWrap = true,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                DetectUrls = false,
                HideSelection = false,
                BackColor = palette.Editor,
                ForeColor = palette.Text,
                Font = DocFont("Georgia", 11.5f, FontStyle.Regular)
            };
            docView.SelectionChanged += DocViewSelectionChanged;
            docView.MouseDoubleClick += DocViewMouseDoubleClick;
            documentHost.Controls.Add(docView);
        }

        void ToggleDocumentView()
        {
            if (documentViewOn)
            {
                documentViewOn = false;
                if (documentHost != null) documentHost.Visible = false;
                if (editor != null) { editor.Visible = true; editor.Focus(); }
                if (documentViewItem != null) documentViewItem.Checked = false;
                return;
            }
            if (editor == null) return;
            RefreshToc();
            RenderDocumentView();
            documentViewOn = true;
            editor.Visible = false;
            if (documentHost != null) documentHost.Visible = true;
            if (documentViewItem != null) documentViewItem.Checked = true;
            UpdateDocOutlineCurrent(editor.SelectionStart);
            if (docView != null) docView.Focus();
        }

        int CurrentHeadingIndex(int sourcePos)
        {
            int currentIndex = -1;
            for (int i = 0; i < tocEntries.Count; i++)
            {
                if (tocEntries[i].Start <= sourcePos) currentIndex = i;
                else break;
            }
            return currentIndex;
        }

        // Called from the editor's SelectionChanged: tracks which heading the caret is under.
        void UpdateTocCurrent()
        {
            if (editor == null) return;
            int index = CurrentHeadingIndex(editor.SelectionStart);
            if (index == tocCurrentIndex) return;
            tocCurrentIndex = index;
            if (tocList != null) tocList.Invalidate();
            if (documentViewOn) UpdateDocOutlineCurrent(editor.SelectionStart);
        }

        void UpdateDocOutlineCurrent(int sourcePos)
        {
            if (docOutline == null) return;
            int index = CurrentHeadingIndex(sourcePos);
            tocCurrentIndex = index;
            if (docOutline.SelectedIndex != index)
            {
                docSync = true;
                docOutline.SelectedIndex = index;
                docSync = false;
            }
            docOutline.Invalidate();
            if (tocList != null) tocList.Invalidate();
        }

        bool ScrollDocToEntry(int index, bool syncEditor)
        {
            if (index < 0 || index >= tocEntries.Count) return false;
            int docPos;
            if (!headingDocPos.TryGetValue(index, out docPos)) return false;
            TocEntry entry = tocEntries[index];
            if (documentViewOn && docView != null)
            {
                docView.Select(docPos, 0);
                docView.ScrollToCaret();
            }
            if (syncEditor && editor != null && entry.Start >= 0 && entry.Start + entry.Length <= editor.TextLength)
                editor.Select(entry.Start, entry.Length);
            tocCurrentIndex = index;
            UpdateDocOutlineCurrent(entry.Start);
            return true;
        }

        void DocViewSelectionChanged(object sender, EventArgs e)
        {
            if (docRendering || docSync || !documentViewOn || docView == null) return;
            int docCaret = docView.SelectionStart;
            if (docCaret < 0 || docCaret >= docMap.Count) return;
            int srcPos = docMap[docCaret];
            if (editor != null && !loadingEditor && editor.SelectionStart != srcPos)
                editor.Select(srcPos, 0);
            UpdateDocOutlineCurrent(srcPos);
            ApplyParagraphFade(srcPos);
        }

        void DrawDocOutlineItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= docOutline.Items.Count || palette == null) return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (var brush = new SolidBrush(selected ? palette.Selected : palette.Editor))
                e.Graphics.FillRectangle(brush, e.Bounds);
            TocEntry entry = docOutline.Items[e.Index] as TocEntry;
            if (entry == null) return;
            int indent = 10 + (Math.Max(1, entry.Level) - 1) * 11;
            bool isCurrent = tocCurrentIndex >= 0 && tocCurrentIndex < tocEntries.Count && object.ReferenceEquals(entry, tocEntries[tocCurrentIndex]);
            TextRenderer.DrawText(e.Graphics, entry.Title, isCurrent ? TocBoldFont() : docOutline.Font,
                new Rectangle(e.Bounds.X + indent, e.Bounds.Y, Math.Max(0, e.Bounds.Width - indent - 8), e.Bounds.Height),
                isCurrent ? palette.Text : palette.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (selected || isCurrent)
            {
                using (var pen = new Pen(palette.Accent, 2f))
                    e.Graphics.DrawLine(pen, e.Bounds.Left + 1, e.Bounds.Top + 5, e.Bounds.Left + 1, e.Bounds.Bottom - 6);
            }
        }

        Font TocBoldFont()
        {
            if (tocBoldFont == null && tocList != null) tocBoldFont = new Font(tocList.Font, FontStyle.Bold);
            if (tocBoldFont != null) return tocBoldFont;
            if (docOutline != null) return docOutline.Font;
            return Control.DefaultFont;
        }

        // ---- Rendering ----

        void DocAppend(string text, int[] src, Font font, Color color, Color back, bool underline,
                       HorizontalAlignment align, int indent, int spaceBefore, int spaceAfter)
        {
            if (string.IsNullOrEmpty(text)) return;
            int start = docView.TextLength;
            docView.AppendText(text);
            // RichTextBox stores paragraph breaks as CRLF, so measure what was really
            // inserted and align the source map to the stored characters.
            int delta = docView.TextLength - start;
            docView.Select(start, delta);
            // net472 RichTextBox has no SelectionUnderline/paragraph-spacing properties:
            // underline is a font style, and spacing is emulated with blank lines by the caller.
            docView.SelectionFont = underline ? DocVariant(font, FontStyle.Underline) : font;
            docView.SelectionColor = color;
            docView.SelectionBackColor = back == Color.Empty ? docView.BackColor : back;
            docView.SelectionAlignment = align;
            docView.SelectionIndent = indent;
            int fallback = docMap.Count > 0 ? docMap[docMap.Count - 1] : 0;
            string stored = delta > 0 ? docView.Text.Substring(start, delta) : "";
            int j = 0;
            for (int k = 0; k < stored.Length; k++)
            {
                docMap.Add(src != null && j < src.Length ? src[j] : fallback);
                if (stored[k] == '\r' && k + 1 < stored.Length && stored[k + 1] == '\n') continue;
                if (stored[k] == '\n' && k > 0 && stored[k - 1] == '\r') { j++; continue; }
                j++;
            }
            docView.Select(docView.TextLength, 0);
        }

        static int[] SrcSlice(int[] src, int start, int length)
        {
            var slice = new int[Math.Max(0, length)];
            for (int i = 0; i < slice.Length; i++)
            {
                int at = start + i;
                slice[i] = at >= 0 && at < src.Length ? src[at] : 0;
            }
            return slice;
        }

        static int[] SrcRepeat(int value, int length)
        {
            var result = new int[Math.Max(0, length)];
            for (int i = 0; i < result.Length; i++) result[i] = value;
            return result;
        }

        void DocAppendInline(string s, int[] src, Font baseFont, Color baseColor,
                             HorizontalAlignment align, int indent, int spaceBefore, int spaceAfter, int newlineSrc)
        {
            if (spaceBefore >= 12)
            {
                int blanks = spaceBefore >= 18 ? 2 : 1;
                for (int b = 0; b < blanks; b++)
                    DocAppend("\n", new[] { src.Length > 0 ? src[0] : 0 }, baseFont, baseColor, Color.Empty, false, align, indent, 0, 0);
            }
            var plain = new StringBuilder();
            var plainSrc = new List<int>();
            Action flushPlain = delegate
            {
                if (plain.Length == 0) return;
                DocAppend(plain.ToString(), plainSrc.ToArray(), baseFont, baseColor, Color.Empty, false, align, indent, 0, 0);
                plain.Length = 0;
                plainSrc.Clear();
            };

            int i = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '`')
                {
                    int end = s.IndexOf('`', i + 1);
                    if (end > i + 1)
                    {
                        flushPlain();
                        Font codeFont = DocFont("Consolas", Math.Max(8f, baseFont.Size * 0.85f), FontStyle.Regular);
                        DocAppend(s.Substring(i + 1, end - i - 1), SrcSlice(src, i + 1, end - i - 1),
                            codeFont, palette.Accent, palette.AccentSoft, false, align, indent, 0, 0);
                        i = end + 1;
                        continue;
                    }
                }
                else if ((c == '*' || c == '_') && i + 1 < s.Length && s[i + 1] == c)
                {
                    string token = new string(c, 2);
                    int end = s.IndexOf(token, i + 2, StringComparison.Ordinal);
                    if (end > i + 2 && !(c == '_' && i > 0 && !char.IsWhiteSpace(s[i - 1])))
                    {
                        flushPlain();
                        DocAppend(s.Substring(i + 2, end - i - 2), SrcSlice(src, i + 2, end - i - 2),
                            DocVariant(baseFont, FontStyle.Bold), baseColor, Color.Empty, false, align, indent, 0, 0);
                        i = end + 2;
                        continue;
                    }
                }
                else if (c == '~' && i + 1 < s.Length && s[i + 1] == '~')
                {
                    int end = s.IndexOf("~~", i + 2, StringComparison.Ordinal);
                    if (end > i + 2)
                    {
                        flushPlain();
                        DocAppend(s.Substring(i + 2, end - i - 2), SrcSlice(src, i + 2, end - i - 2),
                            DocVariant(baseFont, FontStyle.Strikeout), baseColor, Color.Empty, false, align, indent, 0, 0);
                        i = end + 2;
                        continue;
                    }
                }
                else if (c == '*')
                {
                    int end = -1;
                    for (int j = i + 1; j < s.Length; j++)
                    {
                        if (s[j] == '*')
                        {
                            if (j + 1 < s.Length && s[j + 1] == '*') { j++; continue; }
                            end = j;
                            break;
                        }
                    }
                    if (end > i + 1)
                    {
                        flushPlain();
                        DocAppend(s.Substring(i + 1, end - i - 1), SrcSlice(src, i + 1, end - i - 1),
                            DocVariant(baseFont, FontStyle.Italic), baseColor, Color.Empty, false, align, indent, 0, 0);
                        i = end + 1;
                        continue;
                    }
                }
                else if (c == '_' && (i == 0 || char.IsWhiteSpace(s[i - 1])))
                {
                    int end = -1;
                    for (int j = i + 1; j < s.Length; j++)
                    {
                        if (s[j] == '_' && (j + 1 >= s.Length || char.IsWhiteSpace(s[j + 1]) || char.IsPunctuation(s[j + 1]))) { end = j; break; }
                    }
                    if (end > i + 1)
                    {
                        flushPlain();
                        DocAppend(s.Substring(i + 1, end - i - 1), SrcSlice(src, i + 1, end - i - 1),
                            DocVariant(baseFont, FontStyle.Italic), baseColor, Color.Empty, false, align, indent, 0, 0);
                        i = end + 1;
                        continue;
                    }
                }
                else if (c == '[' && i + 1 < s.Length && s[i + 1] == '[')
                {
                    int end = s.IndexOf("]]", i + 2, StringComparison.Ordinal);
                    if (end > i + 2)
                    {
                        flushPlain();
                        string inner = s.Substring(i + 2, end - i - 2);
                        int pipe = inner.IndexOf('|');
                        string display = pipe >= 0 ? inner.Substring(pipe + 1) : inner;
                        int displayStart = pipe >= 0 ? i + 2 + pipe + 1 : i + 2;
                        DocAppend(display, SrcSlice(src, displayStart, display.Length),
                            baseFont, palette.Accent, Color.Empty, true, align, indent, 0, 0);
                        i = end + 2;
                        continue;
                    }
                }
                else if (c == '!' && i + 1 < s.Length && s[i + 1] == '[')
                {
                    int closeLabel = s.IndexOf(']', i + 2);
                    if (closeLabel > i && closeLabel + 1 < s.Length && s[closeLabel + 1] == '(')
                    {
                        int closeUrl = s.IndexOf(')', closeLabel + 2);
                        if (closeUrl > closeLabel)
                        {
                            flushPlain();
                            string alt = s.Substring(i + 2, closeLabel - i - 2);
                            string target = s.Substring(closeLabel + 2, closeUrl - closeLabel - 2).Trim();
                            if (!target.StartsWith("<"))
                            {
                                int titleSpace = target.IndexOf(' ');
                                if (titleSpace > 0) target = target.Substring(0, titleSpace);
                            }
                            if (!DocAppendImage(target, src[i]))
                            {
                                string shown = "[image: " + alt + "]";
                                DocAppend(shown, SrcRepeat(src[i], shown.Length),
                                    DocVariant(baseFont, FontStyle.Italic), palette.Muted, Color.Empty, false, align, indent, 0, 0);
                            }
                            i = closeUrl + 1;
                            continue;
                        }
                    }
                }
                else if (c == '[')
                {
                    int closeLabel = s.IndexOf(']', i + 1);
                    if (closeLabel > i && closeLabel + 1 < s.Length && s[closeLabel + 1] == '(')
                    {
                        int closeUrl = s.IndexOf(')', closeLabel + 2);
                        if (closeUrl > closeLabel)
                        {
                            flushPlain();
                            DocAppend(s.Substring(i + 1, closeLabel - i - 1), SrcSlice(src, i + 1, closeLabel - i - 1),
                                baseFont, palette.Accent, Color.Empty, true, align, indent, 0, 0);
                            i = closeUrl + 1;
                            continue;
                        }
                    }
                }
                plain.Append(c);
                plainSrc.Add(src[i]);
                i++;
            }
            flushPlain();
            DocAppend("\n", new[] { newlineSrc }, baseFont, baseColor, Color.Empty, false, align, indent, 0, 0);
            if (spaceAfter >= 6)
                DocAppend("\n", new[] { newlineSrc }, baseFont, baseColor, Color.Empty, false, align, indent, 0, 0);
        }

        // FocusWriter-style fade: paragraphs away from the caret dim to the
        // muted color in document view. Ranges are source blocks between blank
        // lines; rendered runs are recolored via docMap, caret restored after.
        void ApplyParagraphFade(int sourcePos)
        {
            if (settings == null || !settings.FadeOtherParagraphs || docView == null || editor == null || palette == null) return;
            try
            {
                string text = editor.Text ?? "";
                int foundStart = -1;
                int foundEnd = -1;
                int pos = 0;
                int paraStart = 0;
                bool inPara = false;
                foreach (string raw in text.Split('\n'))
                {
                    int lineStart = pos;
                    pos += raw.Length + 1;
                    string line = (raw ?? "").TrimEnd('\r');
                    if (line.Trim().Length == 0)
                    {
                        if (inPara && sourcePos >= paraStart && sourcePos < lineStart)
                        {
                            foundStart = paraStart;
                            foundEnd = lineStart;
                            break;
                        }
                        inPara = false;
                    }
                    else if (!inPara)
                    {
                        inPara = true;
                        paraStart = lineStart;
                    }
                }
                if (foundStart < 0 && inPara && sourcePos >= paraStart)
                {
                    foundStart = paraStart;
                    foundEnd = text.Length;
                }
                if (foundStart < 0)
                {
                    foundStart = Math.Max(0, Math.Min(text.Length, sourcePos));
                    foundEnd = foundStart;
                }
                if (foundStart == fadeParaStart && foundEnd == fadeParaEnd) return;
                fadeParaStart = foundStart;
                fadeParaEnd = foundEnd;

                int caret = docView.SelectionStart;
                int caretLength = docView.SelectionLength;
                bool wasSync = docSync;
                docSync = true;
                try
                {
                    int i = 0;
                    while (i < docMap.Count)
                    {
                        bool current = docMap[i] >= foundStart && docMap[i] < foundEnd;
                        int j = i + 1;
                        while (j < docMap.Count && ((docMap[j] >= foundStart && docMap[j] < foundEnd) == current)) j++;
                        docView.Select(i, j - i);
                        docView.SelectionColor = current ? palette.Text : palette.Muted;
                        i = j;
                    }
                }
                finally
                {
                    docView.Select(caret, caretLength);
                    docSync = wasSync;
                }
            }
            catch { try { docSync = false; } catch { } }
        }

        void RenderDocumentView()
        {
            if (docView == null || editor == null || palette == null) return;
            fadeParaStart = -1;
            fadeParaEnd = -1;
            docRendering = true;
            try
            {
                string text = editor.Text ?? "";
                docMap.Clear();
                headingDocPos.Clear();
                docImagePaths.Clear();
                docView.Clear();

                var entryByStart = new Dictionary<int, int>();
                for (int i = 0; i < tocEntries.Count; i++) entryByStart[tocEntries[i].Start] = i;

                Font bodyFont = DocFont("Georgia", 11.5f, FontStyle.Regular);
                Font quoteFont = DocFont("Georgia", 11.5f, FontStyle.Italic);
                Font codeFont = DocFont("Consolas", 9.5f, FontStyle.Regular);

                var paragraph = new StringBuilder();
                var paragraphSrc = new List<int>();
                int paragraphNewlineSrc = 0;
                var quote = new StringBuilder();
                var quoteSrc = new List<int>();
                int quoteNewlineSrc = 0;
                var code = new StringBuilder();
                var codeSrc = new List<int>();

                Action flushParagraph = delegate
                {
                    if (paragraph.Length == 0) return;
                    DocAppendInline(paragraph.ToString(), paragraphSrc.ToArray(), bodyFont, palette.Text,
                        HorizontalAlignment.Left, 0, 0, 7, paragraphNewlineSrc);
                    paragraph.Length = 0;
                    paragraphSrc.Clear();
                };
                Action flushQuote = delegate
                {
                    if (quote.Length == 0) return;
                    DocAppendInline(quote.ToString(), quoteSrc.ToArray(), quoteFont, palette.Muted,
                        HorizontalAlignment.Left, 26, 2, 7, quoteNewlineSrc);
                    quote.Length = 0;
                    quoteSrc.Clear();
                };
                Action flushCode = delegate
                {
                    if (code.Length == 0) return;
                    DocAppend(code.ToString(), codeSrc.ToArray(), codeFont, palette.Text, palette.Panel, false,
                        HorizontalAlignment.Left, 12, 6, 8);
                    code.Length = 0;
                    codeSrc.Clear();
                };
                Action flushAll = delegate { flushParagraph(); flushQuote(); };

                bool inFence = false;
                char fenceMarker = '\0';
                int fenceLength = 0;
                bool prevWasSetextTitle = false;

                int position = 0;
                foreach (string raw in text.Split('\n'))
                {
                    int lineStart = position;
                    position += raw.Length + 1;
                    string line = raw.TrimEnd('\r');
                    string trimmedStart = line.TrimStart();
                    int leading = line.Length - trimmedStart.Length;
                    string trimmed = line.Trim();
                    int contentStart = lineStart + leading;

                    Match fence = DocFence.Match(line);
                    int fenceRun = 0;
                    if (fence.Success)
                    {
                        string markerText = fence.Groups[1].Value;
                        fenceRun = markerText.Length;
                        char marker = markerText[0];
                        if (!inFence)
                        {
                            flushAll();
                            inFence = true;
                            fenceMarker = marker;
                            fenceLength = fenceRun;
                            prevWasSetextTitle = false;
                            continue;
                        }
                        if (marker == fenceMarker && fenceRun >= fenceLength && trimmed.Length == fenceRun)
                        {
                            flushCode();
                            inFence = false;
                            continue;
                        }
                    }
                    if (inFence)
                    {
                        if (code.Length > 0)
                        {
                            code.Append('\n');
                            codeSrc.Add(lineStart > 0 ? lineStart - 1 : 0);
                        }
                        code.Append(line);
                        for (int k = 0; k < line.Length; k++) codeSrc.Add(lineStart + k);
                        prevWasSetextTitle = false;
                        continue;
                    }

                    if (prevWasSetextTitle && DocSetext.IsMatch(line))
                    {
                        prevWasSetextTitle = false;
                        continue;
                    }
                    prevWasSetextTitle = false;

                    if (trimmed.Length == 0)
                    {
                        flushAll();
                        continue;
                    }

                    int entryIndex;
                    bool isHeadingLine = entryByStart.TryGetValue(contentStart, out entryIndex);
                    if (isHeadingLine)
                    {
                        TocEntry entry = tocEntries[entryIndex];
                        flushAll();
                        headingDocPos[entryIndex] = docView.TextLength;
                        Font headingFont; int before; int after;
                        if (entry.Level <= 1) { headingFont = DocFont("Georgia", 21f, FontStyle.Bold); before = 20; after = 9; }
                        else if (entry.Level == 2) { headingFont = DocFont("Georgia", 16f, FontStyle.Bold); before = 16; after = 7; }
                        else if (entry.Level == 3) { headingFont = DocFont("Segoe UI", 12.5f, FontStyle.Bold); before = 13; after = 5; }
                        else { headingFont = DocFont("Segoe UI", 11f, FontStyle.Bold); before = 11; after = 4; }
                        HorizontalAlignment align = HorizontalAlignment.Left;
                        string display;
                        int[] displaySrc;
                        if (entry.Style == "atx")
                        {
                            int hashes = 0;
                            while (hashes < trimmedStart.Length && trimmedStart[hashes] == '#') hashes++;
                            int titleOffset = hashes;
                            while (titleOffset < trimmedStart.Length && (trimmedStart[titleOffset] == ' ' || trimmedStart[titleOffset] == '\t')) titleOffset++;
                            string titleRaw = trimmedStart.Substring(titleOffset).Trim();
                            titleRaw = Regex.Replace(titleRaw, @"[ \t]+#+[ \t]*$", "");
                            int titleStart = contentStart + titleOffset;
                            display = titleRaw;
                            displaySrc = new int[titleRaw.Length];
                            for (int k = 0; k < titleRaw.Length; k++) displaySrc[k] = titleStart + k;
                        }
                        else if (entry.Style == "part" || entry.Style == "chapter")
                        {
                            align = HorizontalAlignment.Center;
                            display = trimmed.ToUpperInvariant();
                            displaySrc = new int[trimmed.Length];
                            for (int k = 0; k < trimmed.Length; k++) displaySrc[k] = contentStart + k;
                            before = Math.Max(before, 18);
                            after = Math.Max(after, 9);
                        }
                        else
                        {
                            display = trimmed;
                            displaySrc = new int[trimmed.Length];
                            for (int k = 0; k < trimmed.Length; k++) displaySrc[k] = contentStart + k;
                            prevWasSetextTitle = true;
                        }
                        DocAppendInline(display, displaySrc, headingFont, palette.Text, align, align == HorizontalAlignment.Center ? 0 : 0, before, after, lineStart + line.Length);
                        continue;
                    }

                    if (DocHr.IsMatch(line))
                    {
                        flushAll();
                        string shown = "·  ·  ·";
                        int[] hrSrc = SrcRepeat(contentStart, shown.Length);
                        DocAppend(shown, hrSrc, bodyFont, palette.Muted, Color.Empty, false, HorizontalAlignment.Center, 0, 8, 8);
                        DocAppend("\n", new[] { lineStart + line.Length }, bodyFont, palette.Muted, Color.Empty, false, HorizontalAlignment.Center, 0, 0, 0);
                        DocAppend("\n", new[] { lineStart + line.Length }, bodyFont, palette.Muted, Color.Empty, false, HorizontalAlignment.Center, 0, 0, 0);
                        continue;
                    }

                    Match unordered = DocUnordered.Match(line);
                    Match ordered = unordered.Success ? null : DocOrdered.Match(line);
                    if (unordered.Success || ordered.Success)
                    {
                        flushAll();
                        Match listMatch = unordered.Success ? unordered : ordered;
                        int depth = Math.Min(3, listMatch.Groups[1].Value.Length / 2);
                        int indent = 18 * (depth + 1);
                        string content = listMatch.Groups[listMatch.Groups.Count - 1].Value;
                        int contentOffset = line.Length - content.Length;
                        string marker;
                        if (unordered.Success)
                        {
                            string c0 = content.TrimStart();
                            if (c0.Length >= 3 && c0[0] == '[' && c0[2] == ']' && (c0[1] == ' ' || c0[1] == 'x' || c0[1] == 'X'))
                            {
                                marker = (c0[1] == ' ' ? "☐  " : "☑  ");
                                int skip = content.Length - c0.Length + 3;
                                content = c0.Substring(3).TrimStart();
                                contentOffset = line.Length - content.Length;
                                if (skip < 0) skip = 0;
                            }
                            else marker = "•  ";
                        }
                        else marker = listMatch.Groups[2].Value + "  ";
                        DocAppend(marker, SrcRepeat(contentStart, marker.Length), bodyFont, palette.Muted, Color.Empty, false, HorizontalAlignment.Left, indent, 1, 1);
                        int[] contentSrc = new int[content.Length];
                        for (int k = 0; k < content.Length; k++) contentSrc[k] = lineStart + contentOffset + k;
                        DocAppendInline(content, contentSrc, bodyFont, palette.Text, HorizontalAlignment.Left, indent, 0, 1, lineStart + line.Length);
                        continue;
                    }

                    Match quoteMatch = DocQuote.Match(line);
                    if (quoteMatch.Success)
                    {
                        flushParagraph();
                        string content = quoteMatch.Groups[1].Value;
                        int contentOffset = line.Length - content.TrimStart().Length - (content.Length - quoteMatch.Groups[1].Value.TrimStart().Length);
                        int contentStartInLine = line.IndexOf(content, Math.Max(0, leading));
                        if (contentStartInLine < 0) contentStartInLine = leading;
                        contentOffset = contentStartInLine;
                        if (quote.Length > 0)
                        {
                            quote.Append(' ');
                            quoteSrc.Add(lineStart > 0 ? lineStart - 1 : 0);
                        }
                        else contentOffset = contentStartInLine;
                        string cTrim = content.Trim();
                        int cLead = content.Length - content.TrimStart().Length;
                        for (int k = 0; k < cTrim.Length; k++)
                        {
                            quote.Append(cTrim[k]);
                            quoteSrc.Add(lineStart + contentOffset + cLead + k);
                        }
                        quoteNewlineSrc = lineStart + line.Length;
                        continue;
                    }

                    flushQuote();
                    if (paragraph.Length > 0)
                    {
                        paragraph.Append(' ');
                        paragraphSrc.Add(lineStart > 0 ? lineStart - 1 : 0);
                    }
                    for (int k = 0; k < trimmed.Length; k++)
                    {
                        paragraph.Append(trimmed[k]);
                        paragraphSrc.Add(contentStart + k);
                    }
                    paragraphNewlineSrc = lineStart + line.Length;
                }
                flushAll();
                flushCode();

                // Sentinel: maps the very end of the rendered text back to the source end.
                var endSrc = new int[docView.TextLength - docMap.Count + 1];
                for (int i = 0; i < endSrc.Length; i++) endSrc[i] = text.Length;
                for (int i = 0; i < endSrc.Length; i++) docMap.Add(endSrc[i]);

                docOutline.BeginUpdate();
                docOutline.Items.Clear();
                foreach (TocEntry entry in tocEntries) docOutline.Items.Add(entry);
                if (tocEntries.Count == 0) docOutline.Items.Add("(no headings — add # Title lines)");
                docOutline.EndUpdate();
                docView.Select(0, 0);
                ApplyParagraphFade(editor.SelectionStart);
            }
            finally
            {
                docRendering = false;
            }
        }
    }
}
