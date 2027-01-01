using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Win7Note
{
    public sealed class AppSettings
    {
        public string Theme { get; set; }
        public string FontFamily { get; set; }
        public float FontSize { get; set; }
        public int FontStyle { get; set; }
        public bool WordWrap { get; set; }
        public bool ShowCounts { get; set; }
        public bool ShowSidebar { get; set; }
        public bool AutoCorrect { get; set; }
        public string NotesFolder { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int SidebarWidth { get; set; }
        public int FilesHeight { get; set; }
        public bool ShowBar { get; set; }
        public int BarX { get; set; }
        public int BarY { get; set; }
        public bool StartupDecided { get; set; }
        public bool AlwaysOnTop { get; set; }
        public bool IsMaximized { get; set; }
        public int SplitterDistanceMain { get; set; }
        public int SplitterDistanceSide { get; set; }
        public List<string> RecentFiles { get; set; }
        public bool ZenMode { get; set; }
        public bool FocusMode { get; set; }
        public List<string> PinnedTabIds { get; set; }
        public List<TaggedFileState> TaggedFiles { get; set; }
        public int WordTarget { get; set; }
        public int SprintMinutes { get; set; }
        public bool BarAlwaysOnTop { get; set; }

        public AppSettings()
        {
            Theme = "System";
            FontFamily = "Consolas";
            FontSize = 11f;
            FontStyle = 0;
            WordWrap = true;
            ShowCounts = true;
            ShowSidebar = true;
            AutoCorrect = true;
            NotesFolder = "";
            X = 80;
            Y = 60;
            Width = 1100;
            Height = 720;
            SidebarWidth = 250;
            FilesHeight = 280;
            ShowBar = true;
            BarX = -1;
            BarY = -1;
            StartupDecided = false;
            AlwaysOnTop = false;
            IsMaximized = false;
            SplitterDistanceMain = 250;
            SplitterDistanceSide = 280;
            RecentFiles = new List<string>();
            ZenMode = false;
            FocusMode = false;
            PinnedTabIds = new List<string>();
            TaggedFiles = new List<TaggedFileState>();
            WordTarget = 50000;
            SprintMinutes = 25;
            BarAlwaysOnTop = true;
        }
    }

    public sealed class TaggedFileState
    {
        public string FilePath { get; set; }
        public List<string> Tags { get; set; }

        public TaggedFileState()
        {
            FilePath = "";
            Tags = new List<string>();
        }
    }

    public sealed class TabState
    {
        public string Id { get; set; }
        public string FilePath { get; set; }
        public string ScratchTitle { get; set; }
        public string Text { get; set; }
        public bool Dirty { get; set; }
        public int SelectionStart { get; set; }
        public int SelectionLength { get; set; }
        public List<string> Tags { get; set; }

        public TabState()
        {
            Id = Guid.NewGuid().ToString("N");
            FilePath = "";
            ScratchTitle = "Untitled";
            Text = "";
            Dirty = false;
            SelectionStart = 0;
            SelectionLength = 0;
            Tags = new List<string>();
        }
    }

    public sealed class SessionData
    {
        public List<TabState> Tabs { get; set; }
        public int ActiveIndex { get; set; }
        public AppSettings Settings { get; set; }

        public SessionData()
        {
            Tabs = new List<TabState>();
            ActiveIndex = 0;
            Settings = new AppSettings();
        }
    }

    public sealed class NoteDocument
    {
        public string Id;
        public string FilePath;
        public string ScratchTitle;
        public string Text;
        public string SavedText;
        public bool Dirty;
        public int SelectionStart;
        public int SelectionLength;
        public List<string> Tags;
        public List<LinkRef> OutgoingLinks;
        string countedText;
        int countedWords;

        // Cached linear word count; recomputed only when the immutable Text reference changes.
        public int WordCount
        {
            get
            {
                if (!ReferenceEquals(countedText, Text))
                {
                    countedText = Text;
                    countedWords = WordCounter.Count(Text);
                }
                return countedWords;
            }
        }

        // Manual tags plus inline #tags found in the note body.
        public List<string> AllTags()
        {
            return TagParser.Merge(Tags, Text);
        }

        public string Title
        {
            get
            {
                if (!string.IsNullOrEmpty(FilePath)) return Path.GetFileName(FilePath);
                if (!string.IsNullOrEmpty(ScratchTitle)) return ScratchTitle;
                return "Untitled";
            }
        }

        public override string ToString()
        {
            return Title;
        }

        public static NoteDocument FromState(TabState state, bool reloadCleanFile)
        {
            if (state == null) return null;
            var doc = new NoteDocument();
            doc.Id = string.IsNullOrEmpty(state.Id) ? Guid.NewGuid().ToString("N") : state.Id;
            doc.FilePath = state.FilePath ?? "";
            doc.ScratchTitle = string.IsNullOrEmpty(state.ScratchTitle) ? "Untitled" : state.ScratchTitle;
            doc.Text = state.Text ?? "";
            doc.SavedText = doc.Text;
            doc.Dirty = state.Dirty;
            doc.SelectionStart = state.SelectionStart;
            doc.SelectionLength = state.SelectionLength;
            doc.Tags = state.Tags ?? new List<string>();
            doc.OutgoingLinks = new List<LinkRef>();
            if (reloadCleanFile && !string.IsNullOrEmpty(doc.FilePath))
            {
                try
                {
                    if (File.Exists(doc.FilePath))
                    {
                        string diskText = File.ReadAllText(doc.FilePath);
                        doc.SavedText = diskText;
                        if (!doc.Dirty) doc.Text = diskText;
                    }
                    else
                    {
                        // File missing - mark saved text as unknown so Dirty stays true
                        if (doc.Dirty) doc.SavedText = null;
                    }
                }
                catch
                {
                    // Read error - mark saved text as unknown
                    if (doc.Dirty) doc.SavedText = null;
                }
            }
            if (doc.Dirty && string.IsNullOrEmpty(doc.FilePath)) doc.SavedText = "";
            doc.ParseLinks();
            return doc;
        }

        public TabState ToState()
        {
            return new TabState
            {
                Id = Id,
                FilePath = FilePath ?? "",
                ScratchTitle = ScratchTitle ?? "Untitled",
                Text = Text ?? "",
                Dirty = Dirty,
                SelectionStart = SelectionStart,
                SelectionLength = SelectionLength,
                Tags = Tags ?? new List<string>()
            };
        }

        public void ParseLinks()
        {
            OutgoingLinks = new List<LinkRef>();
            if (string.IsNullOrEmpty(Text)) return;
            foreach (Match m in WikiLinks.Pattern.Matches(Text))
            {
                string target = WikiLinks.NormalizeTarget(m.Groups[1].Value);
                if (target.Length == 0) continue;
                OutgoingLinks.Add(new LinkRef { Target = target });
            }
        }
    }

    public sealed class LinkRef
    {
        public string Target;
    }

    public static class SessionStore
    {
        public static string SessionPath(string dataDirectory)
        {
            return Path.Combine(dataDirectory, "notepad-session.json");
        }

        public static SessionData Load(string dataDirectory)
        {
            string path = SessionPath(dataDirectory);
            try
            {
                if (File.Exists(path)) return ReadSession(path);
            }
            catch
            {
                try { File.Copy(path, path + ".corrupt", true); } catch { }
            }
            // Atomic saves keep a last-known-good .bak; recover from it before abandoning the session.
            try
            {
                string backup = path + ".bak";
                if (File.Exists(backup)) return ReadSession(backup);
            }
            catch { }
            return null;
        }

        static SessionData ReadSession(string path)
        {
            var serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            var data = serializer.Deserialize<SessionData>(File.ReadAllText(path));
            if (data == null) return null;
            if (data.Tabs == null) data.Tabs = new List<TabState>();
            if (data.Settings == null) data.Settings = new AppSettings();
            return data;
        }

        public static void Save(string dataDirectory, SessionData data)
        {
            var serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            WriteAtomic(SessionPath(dataDirectory), serializer.Serialize(data));
        }

        // Durable atomic save: write + flush a unique temp file in the same folder, then swap it in.
        // The previous version is kept as .bak so a failed or corrupt write never destroys data.
        public static void WriteAtomic(string path, string content)
        {
            string fullPath = Path.GetFullPath(path);
            string parent = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
            string temp = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            byte[] bytes = new UTF8Encoding(false).GetBytes(content ?? "");
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                Exception last = null;
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    try
                    {
                        if (File.Exists(fullPath)) File.Replace(temp, fullPath, fullPath + ".bak", true);
                        else File.Move(temp, fullPath);
                        last = null;
                        break;
                    }
                    catch (IOException ex) { last = ex; System.Threading.Thread.Sleep(25 * (attempt + 1)); }
                    catch (UnauthorizedAccessException ex) { last = ex; System.Threading.Thread.Sleep(25 * (attempt + 1)); }
                }
                if (last != null) throw last;
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch { }
            }
        }
    }

    public sealed class TocEntry
    {
        public int Start;
        public int Length;
        public int Level;
        public string Title;

        public override string ToString()
        {
            return new string(' ', Math.Max(0, Level - 1) * 3) + Title;
        }
    }

    public static class TocParser
    {
        static readonly Regex Heading = new Regex(@"^ {0,3}(#{1,6})[ \t]+(.+?)\s*$", RegexOptions.Compiled);
        static readonly Regex ClosingHashes = new Regex(@"[ \t]+#+[ \t]*$", RegexOptions.Compiled);

        public static List<TocEntry> Parse(string text)
        {
            var entries = new List<TocEntry>();
            if (string.IsNullOrEmpty(text)) return entries;
            int position = 0;
            bool inFence = false;
            char fenceMarker = '\0';
            int fenceLength = 0;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                string trimmed = line.TrimStart();
                if (trimmed.Length >= 3 && (trimmed[0] == '`' || trimmed[0] == '~'))
                {
                    char marker = trimmed[0];
                    int markerCount = 0;
                    while (markerCount < trimmed.Length && trimmed[markerCount] == marker) markerCount++;
                    if (markerCount >= 3)
                    {
                        if (!inFence)
                        {
                            inFence = true;
                            fenceMarker = marker;
                            fenceLength = markerCount;
                        }
                        else if (marker == fenceMarker && markerCount >= fenceLength)
                        {
                            inFence = false;
                            fenceMarker = '\0';
                            fenceLength = 0;
                        }
                        position += raw.Length + 1;
                        continue;
                    }
                }
                if (inFence)
                {
                    position += raw.Length + 1;
                    continue;
                }
                Match match = Heading.Match(line);
                if (match.Success)
                {
                    string title = ClosingHashes.Replace(match.Groups[2].Value, "").Trim();
                    if (title.Length > 0)
                    {
                        int hashOffset = line.IndexOf('#');
                        entries.Add(new TocEntry
                        {
                            Start = position + Math.Max(0, hashOffset),
                            Length = line.Length - Math.Max(0, hashOffset),
                            Level = match.Groups[1].Value.Length,
                            Title = title
                        });
                    }
                }
                position += raw.Length + 1;
            }
            return entries;
        }
    }

    public static class TextSearch
    {
        public static int FindNext(string text, string query, int start, bool matchCase, bool backwards)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query)) return -1;
            StringComparison comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            if (backwards)
            {
                int at = Math.Min(Math.Max(-1, start), text.Length - 1);
                int found = at >= 0 ? text.LastIndexOf(query, at, comparison) : -1;
                if (found < 0) found = text.LastIndexOf(query, text.Length - 1, comparison);
                return found;
            }
            int from = Math.Min(Math.Max(0, start), text.Length);
            int index = from < text.Length ? text.IndexOf(query, from, comparison) : -1;
            if (index < 0) index = text.IndexOf(query, 0, comparison);
            return index;
        }

        public static string ReplaceAll(string text, string query, string replacement, bool matchCase, out int count)
        {
            count = 0;
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query)) return text;
            replacement = replacement ?? "";
            StringComparison comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            var result = new StringBuilder(text.Length);
            int position = 0;
            while (position < text.Length)
            {
                int found = text.IndexOf(query, position, comparison);
                if (found < 0) break;
                result.Append(text, position, found - position);
                result.Append(replacement);
                position = found + query.Length;
                count++;
            }
            if (count == 0) return text;
            result.Append(text, position, text.Length - position);
            return result.ToString();
        }
    }

    public static class AutoCorrector
    {
        static readonly Dictionary<string, string> Corrections = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "teh", "the" }, { "recieve", "receive" }, { "recieved", "received" },
            { "adn", "and" }, { "taht", "that" }, { "thier", "their" },
            { "seperate", "separate" }, { "definately", "definitely" },
            { "occured", "occurred" }, { "untill", "until" }, { "wierd", "weird" },
            { "dont", "don't" }, { "cant", "can't" }, { "wont", "won't" },
            { "isnt", "isn't" }, { "doesnt", "doesn't" }, { "didnt", "didn't" }
        };

        public static string Correct(string word)
        {
            if (string.IsNullOrEmpty(word)) return null;
            string correction;
            if (!Corrections.TryGetValue(word, out correction)) return null;
            if (word.Length > 1 && word.ToUpperInvariant() == word) return correction.ToUpperInvariant();
            if (char.IsUpper(word[0])) return char.ToUpperInvariant(correction[0]) + correction.Substring(1);
            return correction;
        }
    }
}
