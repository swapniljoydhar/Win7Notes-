using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace Win7Note
{
    // Webnovel release kit: continue the chapter numbering in the folder your
    // chapters already live in, regenerate the Table of Contents index, and
    // copy a chapter as clean plain text for the publisher.
    public sealed partial class NoteWindow
    {
        Dictionary<string, string> releaseLog;
        bool releaseLogLoaded;
        bool releaseLogSyncedOnce;
        int releaseStreakDays;

        void EnsureReleaseLogLoaded()
        {
            if (releaseLogLoaded) return;
            try { releaseLog = ReleaseLogStore.Load(dataDirectory); }
            catch { releaseLog = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); }
            releaseLogLoaded = true;
        }

        // Logs newly ticked Posted chapters (dated by the file's last write, so
        // chapters posted before this feature backfill to their real day) and
        // recomputes the release streak. Announced once per chapter, only for
        // ticks made during this session.
        int SyncReleaseLog(ManuscriptStats stats)
        {
            EnsureReleaseLogLoaded();
            if (stats == null) return releaseStreakDays;
            try
            {
                bool changed = false;
                string announcedTitle = null;
                string todayKey = DateTime.Today.ToString("yyyy-MM-dd");
                foreach (ChapterEntry chapter in stats.Chapters)
                {
                    string key = PathSafety.NormalizeRoot(chapter.FullPath);
                    if (chapter.Posted)
                    {
                        if (!releaseLog.ContainsKey(key))
                        {
                            string dateKey = todayKey;
                            try
                            {
                                DateTime written = File.GetLastWriteTime(chapter.FullPath);
                                if (written != DateTime.MinValue) dateKey = written.ToString("yyyy-MM-dd");
                            }
                            catch { }
                            releaseLog[key] = dateKey;
                            changed = true;
                            if (releaseLogSyncedOnce && dateKey == todayKey && announcedTitle == null)
                                announcedTitle = chapter.Title;
                        }
                    }
                    else
                    {
                        string logged;
                        if (releaseLog.TryGetValue(key, out logged) && logged == todayKey)
                        {
                            releaseLog.Remove(key);
                            changed = true;
                        }
                    }
                }
                if (changed)
                {
                    try { ReleaseLogStore.Save(dataDirectory, releaseLog); } catch { }
                }
                releaseStreakDays = WritingActivity.StreakFromDates(releaseLog.Values, DateTime.Today);
                if (announcedTitle != null)
                    ShowStatusMessage("Posted " + announcedTitle + " logged — release streak " + releaseStreakDays + (releaseStreakDays == 1 ? " day" : " days") + ". Keep the chain going!");
            }
            catch { }
            releaseLogSyncedOnce = true;
            return releaseStreakDays;
        }

        void CreateNextChapter()
        {
            string root = settings == null ? "" : PathSafety.NormalizeRoot(settings.NotesFolder);
            if (root.Length == 0) return;
            try
            {
                Directory.CreateDirectory(root);
                ManuscriptStats stats = ManuscriptStats.Compute(root);
                string directory = root;
                if (!string.IsNullOrEmpty(stats.LatestChapterFullPath))
                {
                    string latestDirectory = Path.GetDirectoryName(stats.LatestChapterFullPath);
                    if (!string.IsNullOrEmpty(latestDirectory)) directory = latestDirectory;
                }
                else
                {
                    directory = Path.Combine(root, "Chapters");
                }
                Directory.CreateDirectory(directory);
                int number = stats.NextChapterNumber;
                string path = UniquePath(directory, "Chapter " + number, ".md");
                if (!PathSafety.IsWithin(root, path, false)) return;
                SessionStore.WriteAtomic(path, NoteTemplates.ChapterPage(number, settings.ChapterWordTarget));
                RefreshTree();
                OpenFile(path);
                ShowStatusMessage("Created Chapter " + number +
                    (settings.ChapterWordTarget > 0 ? " (~" + settings.ChapterWordTarget.ToString("N0") + "-word target)" : "") +
                    " — happy serializing!");
                zoneProjectCacheAt = DateTime.MinValue;
                zoneStatsAt = DateTime.MinValue;
                RefreshWriterZoneProject(true);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not create the next chapter.\n\n" + ex.Message, "Next chapter", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void UpdateChapterIndex()
        {
            string root = settings == null ? "" : PathSafety.NormalizeRoot(settings.NotesFolder);
            if (root.Length == 0) return;
            try
            {
                Directory.CreateDirectory(root);
                string path = Path.Combine(root, "Table of Contents.md");
                string full = PathSafety.NormalizeRoot(path);
                foreach (NoteDocument doc in documents)
                {
                    if (doc != null && !string.IsNullOrEmpty(doc.FilePath) &&
                        string.Equals(PathSafety.NormalizeRoot(doc.FilePath), full, StringComparison.OrdinalIgnoreCase))
                    {
                        OpenFile(full);
                        ShowStatusMessage("Table of Contents is already open — close that tab and run this again to regenerate it.");
                        return;
                    }
                }
                ManuscriptStats stats = ManuscriptStats.Compute(root);
                SessionStore.WriteAtomic(path, ManuscriptStats.BuildIndexMarkdown(stats));
                RefreshTree();
                OpenFile(path);
                ShowStatusMessage("Chapter index updated: " + stats.Chapters.Count + " chapters, " + stats.ChapterWords.ToString("N0") + " words.");
                zoneProjectCacheAt = DateTime.MinValue;
                zoneStatsAt = DateTime.MinValue;
                RefreshWriterZoneProject(true);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not update the chapter index.\n\n" + ex.Message, "Chapter index", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // One clipboard, three flavors: HTML (Webnovel Inkstone keeps bold/
        // italic/paragraphs), RTF (Word-like editors) and plain text fallback.
        // The leading chapter heading is left out of the body because Webnovel
        // takes the title in its own field — CopyChapterTitle covers that box.
        void CopyChapterForPosting() { CopyChapterRich(false); }

        void CopyChapterForPatreon() { CopyChapterRich(true); }

        void CopyChapterRich(bool patreon)
        {
            string markdown = current == null ? "" : (current.Text ?? "");
            string plain = PostingText.Convert(markdown, true);
            if (string.IsNullOrWhiteSpace(plain))
            {
                ShowStatusMessage("Nothing to copy — this note has no body text yet.");
                return;
            }
            try
            {
                var data = new DataObject();
                data.SetData(DataFormats.UnicodeText, plain);
                data.SetData(DataFormats.Text, plain);
                try { data.SetData(DataFormats.Html, PostingText.ToClipboardHtmlBytes(markdown, true)); } catch { }
                try { data.SetData(DataFormats.Rtf, PostingText.ToRtf(markdown, true)); } catch { }
                Clipboard.SetDataObject(data, true);
                ShowStatusMessage(patreon
                    ? "Patreon-ready copy made (body only, formatting kept) — paste into your Patreon post. (Public Webnovel copy is Ctrl+Alt+C.)"
                    : "Webnovel-ready copy made (body only, formatting kept) — paste into Inkstone. Title still in the note's first heading; use Copy chapter title for the title box.");
            }
            catch (Exception ex)
            {
                try
                {
                    Clipboard.SetText(plain);
                    ShowStatusMessage("Rich copy failed (" + ex.Message + ") — plain text copied instead; paste it into " + (patreon ? "Patreon" : "Inkstone") + ".");
                    return;
                }
                catch { }
                MessageBox.Show(this, "Could not copy to the clipboard.\n\n" + ex.Message, "Copy for Webnovel", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void CopyChapterTitle()
        {
            if (current == null) return;
            try
            {
                string title = PostingText.ExtractTitle(current.Text ?? "");
                if (string.IsNullOrWhiteSpace(title))
                    title = Path.GetFileNameWithoutExtension(current.Title ?? "Untitled");
                Clipboard.SetText(title.Trim());
                ShowStatusMessage("Chapter title copied: " + title.Trim() + " — paste it into Webnovel's title field.");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not copy the chapter title.\n\n" + ex.Message, "Copy chapter title", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void OpenWebnovelAuthorZone()
        {
            try
            {
                Process.Start(new ProcessStartInfo("https://inkstone.webnovel.com/") { UseShellExecute = true });
                ShowStatusMessage("Opening Webnovel author zone (Inkstone) in your browser.");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not open the browser.\n\n" + ex.Message, "Webnovel author zone", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
