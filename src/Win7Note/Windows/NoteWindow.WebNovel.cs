using System;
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

        void CopyChapterForPosting()
        {
            string text = current == null ? "" : PostingText.Convert(current.Text);
            if (string.IsNullOrWhiteSpace(text))
            {
                ShowStatusMessage("Nothing to copy — this note is empty.");
                return;
            }
            try
            {
                Clipboard.SetText(text);
                ShowStatusMessage("Clean text for \"" + current.Title + "\" copied — paste it straight into your publisher.");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not copy to the clipboard.\n\n" + ex.Message, "Copy for posting", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
