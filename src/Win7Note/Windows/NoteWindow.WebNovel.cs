using System;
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
        void CopyChapterForPosting()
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
                ShowStatusMessage("Webnovel-ready copy made (body only, formatting kept) — paste into Inkstone. Title still in the note's first heading; use Copy chapter title for the title box.");
            }
            catch (Exception ex)
            {
                try
                {
                    Clipboard.SetText(plain);
                    ShowStatusMessage("Rich copy failed (" + ex.Message + ") — plain text copied instead; paste it into Inkstone.");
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
