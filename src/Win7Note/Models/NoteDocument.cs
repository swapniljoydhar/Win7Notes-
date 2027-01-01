using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Win7Note
{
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
        public DateTime LastSavedUtc;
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
}
