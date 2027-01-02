using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Win7Note
{
    public sealed class OutlineScene
    {
        public string Title;
        public int Level;
        public int HeadingIndex; // index into TocParser.Parse(chapter text), for jump-to-scene
        public int Words;
        public string Synopsis;
    }

    public sealed class OutlineChapter
    {
        public string Title;
        public string FullPath;
        public string RelativePath;
        public string Folder;
        public int Number;
        public int Words;
        public bool Posted;
        public bool PatreonPosted;
        public string Synopsis;
        public List<OutlineScene> Scenes = new List<OutlineScene>();
    }

    public sealed class OutlineVolume
    {
        public string Title;
        public int Words;
        public List<OutlineChapter> Chapters = new List<OutlineChapter>();
    }

    // Scrivener-binder / Novel-Factory-style manuscript structure derived from
    // the real files: folders are volumes, Chapter N files are chapters, and
    // headings inside a chapter are its scenes with per-scene word counts and
    // a one-paragraph synopsis (the Hook section wins for the chapter card).
    public sealed class ManuscriptOutline
    {
        public List<OutlineVolume> Volumes = new List<OutlineVolume>();
        public List<OutlineChapter> Chapters = new List<OutlineChapter>();
        public int TotalWords;

        public static ManuscriptOutline Build(string root)
        {
            var outline = new ManuscriptOutline();
            string normalizedRoot = PathSafety.NormalizeRoot(root);
            if (normalizedRoot.Length == 0 || !Directory.Exists(normalizedRoot)) return outline;

            // keepChapterText: Stats already read every chapter file — reuse its text
            // instead of a second unbounded full-disk pass over the manuscript.
            ManuscriptStats stats = ManuscriptStats.Compute(normalizedRoot, true);
            var byFolder = new Dictionary<string, OutlineVolume>(StringComparer.OrdinalIgnoreCase);
            foreach (ChapterEntry entry in stats.Chapters)
            {
                string text = entry.Text ?? "";
                var chapter = new OutlineChapter
                {
                    Title = entry.Title,
                    FullPath = entry.FullPath,
                    RelativePath = entry.RelativePath,
                    Folder = FolderOf(entry.RelativePath),
                    Number = entry.Number,
                    Words = entry.Words,
                    Posted = entry.Posted,
                    PatreonPosted = entry.PatreonPosted,
                    Synopsis = ""
                };
                List<TocEntry> headings = TocParser.Parse(text);
                for (int i = 0; i < headings.Count; i++)
                {
                    if (headings[i].Level < 2) continue; // the H1 is the chapter, not a scene
                    int start = Math.Max(0, Math.Min(text.Length, headings[i].Start));
                    int end = i + 1 < headings.Count ? Math.Max(start, Math.Min(text.Length, headings[i + 1].Start)) : text.Length;
                    string segment = end > start ? text.Substring(start, end - start) : "";
                    chapter.Scenes.Add(new OutlineScene
                    {
                        Title = headings[i].Title,
                        Level = headings[i].Level,
                        HeadingIndex = i,
                        Words = WordCounter.Count(segment),
                        Synopsis = SynopsisFromSegment(segment)
                    });
                }
                chapter.Synopsis = ChapterSynopsis(chapter, text);
                outline.Chapters.Add(chapter);

                OutlineVolume volume;
                if (!byFolder.TryGetValue(chapter.Folder, out volume))
                {
                    volume = new OutlineVolume { Title = chapter.Folder.Length == 0 ? "Manuscript" : chapter.Folder };
                    byFolder[chapter.Folder] = volume;
                    outline.Volumes.Add(volume);
                }
                volume.Chapters.Add(chapter);
                volume.Words += chapter.Words;
                outline.TotalWords += chapter.Words;
            }
            outline.Volumes.Sort(delegate(OutlineVolume a, OutlineVolume b)
            {
                bool aRoot = a.Title == "Manuscript";
                bool bRoot = b.Title == "Manuscript";
                if (aRoot != bRoot) return aRoot ? -1 : 1;
                return string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase);
            });
            return outline;
        }

        static string FolderOf(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath)) return "";
            int slash = relativePath.LastIndexOf('/');
            if (slash < 0) return "";
            string directory = relativePath.Substring(0, slash);
            int inner = directory.LastIndexOf('/');
            return inner >= 0 ? directory.Substring(inner + 1) : directory;
        }

        static string ChapterSynopsis(OutlineChapter chapter, string text)
        {
            foreach (OutlineScene scene in chapter.Scenes)
                if (scene.Title != null && scene.Title.IndexOf("hook", StringComparison.OrdinalIgnoreCase) >= 0 && !string.IsNullOrEmpty(scene.Synopsis))
                    return scene.Synopsis;
            string opening = FirstParagraph(text, true);
            if (!string.IsNullOrEmpty(opening)) return opening;
            foreach (OutlineScene scene in chapter.Scenes)
                if (!string.IsNullOrEmpty(scene.Synopsis)) return scene.Synopsis;
            return FirstParagraph(text, true);
        }

        // First paragraph after a heading line, markdown-flattened and trimmed.
        public static string SynopsisFromSegment(string segment)
        {
            return FirstParagraph(segment, true);
        }

        public static string FirstParagraph(string text, bool skipFirstLine)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var collected = new List<string>();
            bool started = false;
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            for (int i = skipFirstLine ? 1 : 0; i < lines.Length; i++)
            {
                string line = lines[i] ?? "";
                if (line.Trim().Length == 0)
                {
                    if (started) break;
                    continue;
                }
                if (line.TrimStart().StartsWith("#")) continue;
                started = true;
                collected.Add(line.Trim());
            }
            string joined = PostingText.ConvertInline(string.Join(" ", collected.ToArray()));
            joined = Regex.Replace(joined, @"\s+", " ").Trim();
            if (joined.Length > 180) joined = joined.Substring(0, 177).TrimEnd() + "…";
            return joined;
        }
    }
}
