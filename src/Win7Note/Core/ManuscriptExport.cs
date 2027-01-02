using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Win7Note
{
    public sealed class ChapterExportItem
    {
        public string Title;
        public int Number;
        public string Text;
    }

    // Scrivener-Compile-style whole-manuscript export builders: markdown in,
    // markdown / plain text / standalone HTML out, chapters in reading order.
    public static class ManuscriptExport
    {
        public static string BuildMarkdown(string bookTitle, IList<ChapterExportItem> chapters)
        {
            var sb = new StringBuilder();
            sb.Append("# ").Append(SafeBookTitle(bookTitle)).Append("\n\n");
            bool first = true;
            foreach (ChapterExportItem chapter in chapters ?? new List<ChapterExportItem>())
            {
                if (!first) sb.Append("\n---\n\n");
                first = false;
                sb.Append((chapter.Text ?? "").Trim()).Append("\n");
            }
            return sb.ToString();
        }

        public static string BuildPlainText(string bookTitle, IList<ChapterExportItem> chapters)
        {
            var sb = new StringBuilder();
            sb.Append(SafeBookTitle(bookTitle)).Append("\n\n");
            bool first = true;
            foreach (ChapterExportItem chapter in chapters ?? new List<ChapterExportItem>())
            {
                if (!first) sb.Append("\n");
                first = false;
                sb.Append(PostingText.Convert(chapter.Text ?? "", false).Trim()).Append("\n\n");
            }
            return sb.ToString();
        }

        public static string BuildHtml(string bookTitle, IList<ChapterExportItem> chapters)
        {
            var sb = new StringBuilder();
            sb.Append("<!DOCTYPE html>\n<html>\n<head>\n<meta charset=\"utf-8\">\n");
            sb.Append("<title>").Append(EscapeHtml(SafeBookTitle(bookTitle))).Append("</title>\n");
            sb.Append("<style>body{font-family:Georgia,serif;line-height:1.65;max-width:42em;margin:2.5em auto;padding:0 1em;color:#222}p{margin:0 0 1em}h1{font-size:1.6em;margin:2em 0 1em;page-break-before:always}h1:first-of-type{page-break-before:auto}</style>\n");
            sb.Append("</head>\n<body>\n<h1>").Append(EscapeHtml(SafeBookTitle(bookTitle))).Append("</h1>\n");
            foreach (ChapterExportItem chapter in chapters ?? new List<ChapterExportItem>())
            {
                sb.Append("<h1>").Append(EscapeHtml(chapter.Title ?? "")).Append("</h1>\n");
                sb.Append(FragmentInner(PostingText.ToHtmlFragment(chapter.Text ?? "", true))).Append("\n");
            }
            sb.Append("</body>\n</html>\n");
            return sb.ToString();
        }

        // Body text with a leading "# Chapter ..." heading line removed.
        public static string StripChapterHeading(string text)
        {
            if (string.IsNullOrEmpty(text)) return text ?? "";
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            int i = 0;
            while (i < lines.Length && (lines[i] ?? "").Trim().Length == 0) i++;
            if (i < lines.Length && FinalChapterLine(lines[i] ?? ""))
                return string.Join("\n", lines.Skip(i + 1).ToArray());
            return text;
        }

        static bool FinalChapterLine(string line)
        {
            string trimmed = (line ?? "").TrimStart();
            if (!trimmed.StartsWith("#")) return false;
            string rest = trimmed.TrimStart('#').Trim();
            return rest.StartsWith("Chapter", StringComparison.OrdinalIgnoreCase);
        }

        static string FragmentInner(string fragmentHtml)
        {
            if (string.IsNullOrEmpty(fragmentHtml)) return "";
            int startMarker = fragmentHtml.IndexOf("<!--StartFragment-->");
            int endMarker = fragmentHtml.IndexOf("<!--EndFragment-->");
            if (startMarker < 0 || endMarker <= startMarker) return "";
            int start = startMarker + "<!--StartFragment-->".Length;
            return fragmentHtml.Substring(start, endMarker - start).Trim();
        }

        static string SafeBookTitle(string bookTitle)
        {
            return string.IsNullOrWhiteSpace(bookTitle) ? "Manuscript" : bookTitle.Trim();
        }

        static string EscapeHtml(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }
    }
}
