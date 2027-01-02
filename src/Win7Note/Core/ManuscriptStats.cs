using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Win7Note
{
    public sealed class ChapterEntry
    {
        public string Title;
        public string FullPath;
        public string RelativePath;
        public int Number; // 0 when the title carries no number
        public int Words;
        public bool Posted;
        public bool PatreonPosted;
        // Chapter text, retained only when Compute is called with keepChapterText.
        // ManuscriptOutline reuses it instead of re-reading every file from disk.
        public string Text;
    }

    // Serialized-work statistics for a webnovel manuscript: chapters in reading
    // order with word counts, totals/averages, and the next chapter number.
    public sealed class ManuscriptStats
    {
        static readonly Regex ChapterNumberPattern = new Regex(@"^Chapter\s+(\d+)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static readonly Regex PostedPattern = new Regex(@"(?im)^\s*-\s+\[(?:x|X)\]\s+(?![^\n]*patreon)[^\n]*(?:posted|published)\b", RegexOptions.Compiled);
        static readonly Regex PatreonPostedPattern = new Regex(@"(?im)^\s*-\s+\[(?:x|X)\]\s+[^\n]*patreon[^\n]*(?:posted|published|early)\b", RegexOptions.Compiled);

        public static bool IsPostedText(string text)
        {
            return !string.IsNullOrEmpty(text) && PostedPattern.IsMatch(text);
        }

        public static bool IsPatreonPostedText(string text)
        {
            return !string.IsNullOrEmpty(text) && PatreonPostedPattern.IsMatch(text);
        }
        const long MaxChapterBytes = 10 * 1024 * 1024;

        public int FileCount;
        public int CharacterCount;
        public bool HasStoryBible;
        public string StoryBiblePath;
        public List<ChapterEntry> Chapters = new List<ChapterEntry>();
        public int ChapterWords;
        public int PostedCount;
        public int PatreonCount;
        public int HighestPostedNumber;
        public int HighestPatronPostedNumber;
        public int PatronLead;
        public int WrittenAhead;
        public int AverageChapterWords;
        public int LatestChapterNumber;
        public string LatestChapterTitle;
        public string LatestChapterFullPath;
        public int NextChapterNumber = 1;

        public static int ChapterNumber(string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return 0;
            Match match = ChapterNumberPattern.Match(title.Trim());
            if (!match.Success) return 0;
            int number;
            return int.TryParse(match.Groups[1].Value, out number) ? number : 0;
        }

        public static bool IsChapterTitle(string title)
        {
            return !string.IsNullOrEmpty(title) && title.StartsWith("Chapter", StringComparison.OrdinalIgnoreCase);
        }

        public static ManuscriptStats Compute(string root)
        {
            return Compute(root, false);
        }

        // keepChapterText retains each chapter's text on its ChapterEntry so callers
        // that need the content (ManuscriptOutline) do not pay a second full read.
        public static ManuscriptStats Compute(string root, bool keepChapterText)
        {
            var stats = new ManuscriptStats();
            string normalizedRoot = PathSafety.NormalizeRoot(root);
            if (normalizedRoot.Length == 0 || !Directory.Exists(normalizedRoot)) return stats;

            foreach (FileFinderEntry entry in FileFinder.Search(normalizedRoot, "", 20000))
            {
                stats.FileCount++;
                if (!stats.HasStoryBible && string.Equals(entry.Title, "Story Bible", StringComparison.OrdinalIgnoreCase))
                {
                    stats.HasStoryBible = true;
                    stats.StoryBiblePath = entry.FullPath;
                }
                string[] segments = entry.RelativePath.Split('/');
                for (int s = 0; s < segments.Length - 1; s++)
                {
                    if (string.Equals(segments[s], "Characters", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(segments[s], "Character", StringComparison.OrdinalIgnoreCase))
                    {
                        stats.CharacterCount++;
                        break;
                    }
                }
                if (!IsChapterTitle(entry.Title)) continue;
                int words = 0;
                bool posted = false;
                bool patreonPosted = false;
                string text = null;
                try
                {
                    var info = new FileInfo(entry.FullPath);
                    if (info.Exists && info.Length <= MaxChapterBytes)
                    {
                        text = File.ReadAllText(entry.FullPath);
                        words = WordCounter.Count(text);
                        posted = IsPostedText(text);
                        patreonPosted = IsPatreonPostedText(text);
                    }
                }
                catch { text = null; }
                if (posted) stats.PostedCount++;
                if (patreonPosted) stats.PatreonCount++;
                stats.Chapters.Add(new ChapterEntry
                {
                    Title = entry.Title,
                    FullPath = entry.FullPath,
                    RelativePath = entry.RelativePath,
                    Number = ChapterNumber(entry.Title),
                    Words = words,
                    Posted = posted,
                    PatreonPosted = patreonPosted,
                    Text = keepChapterText ? text : null
                });
            }

            stats.Chapters.Sort(delegate(ChapterEntry a, ChapterEntry b)
            {
                int aNumber = a.Number > 0 ? a.Number : int.MaxValue;
                int bNumber = b.Number > 0 ? b.Number : int.MaxValue;
                int byNumber = aNumber.CompareTo(bNumber);
                return byNumber != 0 ? byNumber : string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase);
            });

            foreach (ChapterEntry chapter in stats.Chapters)
            {
                stats.ChapterWords += chapter.Words;
                if (chapter.Posted && chapter.Number > stats.HighestPostedNumber) stats.HighestPostedNumber = chapter.Number;
                if (chapter.PatreonPosted && chapter.Number > stats.HighestPatronPostedNumber) stats.HighestPatronPostedNumber = chapter.Number;
                if (chapter.Number > stats.LatestChapterNumber)
                {
                    stats.LatestChapterNumber = chapter.Number;
                    stats.LatestChapterTitle = chapter.Title;
                    stats.LatestChapterFullPath = chapter.FullPath;
                }
            }
            stats.AverageChapterWords = stats.Chapters.Count == 0 ? 0 : stats.ChapterWords / stats.Chapters.Count;
            stats.NextChapterNumber = stats.LatestChapterNumber > 0 ? stats.LatestChapterNumber + 1 : 1;
            stats.PatronLead = Math.Max(0, stats.HighestPatronPostedNumber - stats.HighestPostedNumber);
            stats.WrittenAhead = Math.Max(0, stats.LatestChapterNumber - stats.HighestPostedNumber);
            return stats;
        }

        // Table of Contents page for a serialized work: every chapter in order,
        // linked by wiki-link, with its word count.
        public static string BuildIndexMarkdown(ManuscriptStats stats)
        {
            if (stats == null) stats = new ManuscriptStats();
            string content = "# Table of Contents\n\n"
                + (stats.HasStoryBible ? "[[Story Bible]]\n\n" : "")
                + stats.Chapters.Count + (stats.Chapters.Count == 1 ? " chapter" : " chapters")
                + " · " + stats.ChapterWords.ToString("N0") + " words"
                + (stats.Chapters.Count > 0 ? " · average " + stats.AverageChapterWords.ToString("N0") + " words/chapter" : "")
                + "\n\n";
            if (stats.Chapters.Count == 0)
                return content + "_No chapters yet — use Next chapter in the Writer's Zone to start Chapter 1._\n";
            foreach (ChapterEntry chapter in stats.Chapters)
                content += "- [[" + chapter.Title + "]] — " + chapter.Words.ToString("N0") + " words\n";
            return content;
        }
    }
}
