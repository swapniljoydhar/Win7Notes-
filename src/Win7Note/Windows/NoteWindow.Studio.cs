using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace Win7Note
{
    // Studio tools borrowed from the big novel suites: the Novel planner
    // (Scrivener binder + corkboard), per-chapter snapshots, and whole-
    // manuscript export (Scrivener Compile).
    public sealed partial class NoteWindow
    {
        void OpenNovelPlanner()
        {
            string root = settings == null ? "" : PathSafety.NormalizeRoot(settings.NotesFolder);
            if (root.Length == 0 || !Directory.Exists(root))
            {
                MessageBox.Show(this, "Set a notebooks folder first (Settings), then the planner will map your manuscript from its Chapter files and folders.", "Novel planner", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!Visible) ShowMainWindow();
            ManuscriptOutline outline = ManuscriptOutline.Build(root);
            if (outline.Chapters.Count == 0)
            {
                MessageBox.Show(this, "No chapter files found yet. Name them like \"Chapter 1.md\" inside your notebooks folder (the Next chapter button in the Writer's Zone creates them), then open the planner again.", "Novel planner", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (var dialog = new PlannerDialog(outline, palette))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK || string.IsNullOrEmpty(dialog.SelectedPath)) return;
                if (dialog.SelectedAction == "snapshot") { SnapshotChapterFile(dialog.SelectedPath); return; }
                if (dialog.SelectedAction == "schedule") { ScheduleChapterSession(dialog.SelectedPath); return; }
                int heading = dialog.SelectedHeadingIndex;
                OpenFile(dialog.SelectedPath);
                if (heading >= 0) JumpToHeading(heading);
            }
        }

        void OpenSnapshots()
        {
            if (current == null || string.IsNullOrEmpty(current.FilePath))
            {
                ShowStatusMessage("Save this chapter to a file first — snapshots belong to saved chapters.");
                return;
            }
            string root = PathSafety.NormalizeRoot(settings.NotesFolder);
            if (root.Length == 0) return;
            string title = Path.GetFileNameWithoutExtension(current.FilePath);
            List<SnapshotEntry> snapshots = Snapshots.ListForChapter(root, title);
            using (var dialog = new SnapshotsDialog(title, snapshots, palette))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                if (dialog.ActionType == "snapshot") WriteSnapshotNow();
                else if (dialog.ActionType == "restore") RestoreSnapshot(dialog.SelectedSnapshotPath);
            }
        }

        void WriteSnapshotNow()
        {
            if (current == null) return;
            string root = PathSafety.NormalizeRoot(settings.NotesFolder);
            if (root.Length == 0) return;
            try
            {
                string title = Path.GetFileNameWithoutExtension(current.Title ?? "Chapter");
                string path = Snapshots.Write(root, title, current.Text ?? "", DateTime.Now);
                ShowStatusMessage("Snapshot saved: " + Path.GetFileName(path));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not save the snapshot.\n\n" + ex.Message, "Snapshots", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void RestoreSnapshot(string snapshotPath)
        {
            if (current == null || string.IsNullOrEmpty(current.FilePath) || string.IsNullOrEmpty(snapshotPath)) return;
            string chapterPath;
            string snapshotText;
            try
            {
                chapterPath = Path.GetFullPath(current.FilePath);
                snapshotText = File.ReadAllText(snapshotPath);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not read that snapshot.\n\n" + ex.Message, "Snapshots", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (current.Dirty)
            {
                DialogResult answer = MessageBox.Show(this,
                    "This chapter has unsaved changes. Save them before restoring?\n\nYes — save, then restore\nNo — discard the unsaved changes (they are kept in an auto-snapshot)\nCancel — abort",
                    "Restore snapshot", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (answer == DialogResult.Cancel) return;
                if (answer == DialogResult.Yes && !SaveDocument(current, false)) return;
            }
            string root = PathSafety.NormalizeRoot(settings.NotesFolder);
            try
            {
                // Safety first, Scrivener-style: snapshot whatever is about to be replaced.
                try { Snapshots.Write(root, Path.GetFileNameWithoutExtension(current.Title ?? "Chapter"), current.Text ?? "", DateTime.Now); } catch { }
                SessionStore.WriteAtomic(chapterPath, snapshotText);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not restore the snapshot.\n\n" + ex.Message, "Snapshots", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            current.ParseLinks();
            current.Text = snapshotText;
            current.SavedText = snapshotText;
            current.Dirty = false;
            current.LastSavedUtc = DateTime.Now;
            UpdateTabTitle(current);
            if (editor != null)
            {
                loadingEditor = true;
                editor.Text = snapshotText;
                editor.SelectionStart = 0;
                editor.SelectionLength = 0;
                loadingEditor = false;
            }
            zoneStatsAt = DateTime.MinValue;
            zoneProjectCacheAt = DateTime.MinValue;
            RefreshToc();
            UpdateTitleAndStatus();
            UpdateBacklinks();
            ShowStatusMessage("Restored " + Path.GetFileName(snapshotPath) + " into " + current.Title + " (previous version auto-snapshotted).");
        }

        void SnapshotChapterFile(string path)
        {
            string root = PathSafety.NormalizeRoot(settings.NotesFolder);
            if (root.Length == 0 || string.IsNullOrEmpty(path)) return;
            try
            {
                string text = File.ReadAllText(path);
                string title = Path.GetFileNameWithoutExtension(path);
                string saved = Snapshots.Write(root, title, text, DateTime.Now);
                ShowStatusMessage("Snapshot saved for " + title + ": " + Path.GetFileName(saved));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not snapshot that chapter.\n\n" + ex.Message, "Novel planner", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void ScheduleChapterSession(string path)
        {
            string root = PathSafety.NormalizeRoot(settings.NotesFolder);
            if (root.Length == 0 || string.IsNullOrEmpty(path)) return;
            string title = Path.GetFileNameWithoutExtension(path);
            var routine = new RoutineItem
            {
                Title = "Write: " + title,
                Notes = "Writing session for " + title + " (scheduled from the Novel planner).",
                Kind = "daily",
                Minutes = 19 * 60,
                ReminderLeadMinutes = 15,
                LinkedFile = RoutineSchedule.RelativeLinkedPath(root, path),
                EnsureLinkedNote = false,
                GoalWords = settings == null ? 0 : settings.ChapterWordTarget,
                Enabled = true
            };
            routines.Add(routine);
            PersistRoutines();
            ShowStatusMessage("Daily writing session scheduled for " + title + " at 19:00 (" + routine.GoalWords.ToString("N0") + "-word goal) — edit it in the Calendar.");
        }

        void ExportManuscript()
        {
            string root = settings == null ? "" : PathSafety.NormalizeRoot(settings.NotesFolder);
            if (root.Length == 0 || !Directory.Exists(root))
            {
                ShowStatusMessage("Set a notebooks folder first (Settings) to export your manuscript.");
                return;
            }
            ManuscriptStats stats = ManuscriptStats.Compute(root);
            if (stats.Chapters.Count == 0)
            {
                MessageBox.Show(this, "No chapter files found yet — name them \"Chapter 1.md\" etc., or use Next chapter in the Writer's Zone to start Chapter 1.", "Export manuscript", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string bookTitle = Path.GetFileName(root);
            if (string.IsNullOrWhiteSpace(bookTitle)) bookTitle = "Manuscript";
            using (var dialog = new SaveFileDialog())
            {
                dialog.Title = "Export manuscript";
                dialog.Filter = "Markdown (*.md)|*.md|HTML (*.html)|*.html|Plain text (*.txt)|*.txt";
                dialog.DefaultExt = "md";
                dialog.FileName = PathSafety.SafeFileName(bookTitle + " manuscript.md") ?? "Manuscript.md";
                try { dialog.InitialDirectory = root; } catch { }
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var items = new List<ChapterExportItem>();
                    int words = 0;
                    foreach (ChapterEntry chapter in stats.Chapters)
                    {
                        string text = "";
                        try { text = File.ReadAllText(chapter.FullPath); } catch { }
                        items.Add(new ChapterExportItem { Title = chapter.Title, Number = chapter.Number, Text = text });
                        words += chapter.Words;
                    }
                    string extension = Path.GetExtension(dialog.FileName ?? "").ToLowerInvariant();
                    string content = extension == ".html"
                        ? ManuscriptExport.BuildHtml(bookTitle, items)
                        : extension == ".txt"
                            ? ManuscriptExport.BuildPlainText(bookTitle, items)
                            : ManuscriptExport.BuildMarkdown(bookTitle, items);
                    SessionStore.WriteAtomic(dialog.FileName, content);
                    ShowStatusMessage("Exported " + items.Count + " chapters (" + words.ToString("N0") + " words) to " + Path.GetFileName(dialog.FileName) + ".");
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Could not export the manuscript.\n\n" + ex.Message, "Export manuscript", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }
}
