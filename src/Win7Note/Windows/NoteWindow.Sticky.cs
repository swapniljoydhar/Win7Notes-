using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace Win7Note
{
    // Desktop sticky notes (Win7 widget style): little always-on-top notes
    // pinned anywhere on the screen, persisted across restarts, attachable
    // to a note file and convertible into scheduled reminders. They live
    // independently of the main window, so they stay on the desktop even
    // when Win7Note hides to the tray.
    public sealed partial class NoteWindow
    {
        readonly List<StickyNoteItem> stickies = new List<StickyNoteItem>();
        readonly List<StickyNoteForm> stickyForms = new List<StickyNoteForm>();

        void InitStickies()
        {
            try { stickies.Clear(); stickies.AddRange(StickyNoteStore.Load(dataDirectory)); } catch { }
            foreach (StickyNoteItem item in stickies)
                if (item.Visible) ShowSticky(item);
        }

        bool stickySaveFailed;

        void PersistStickies()
        {
            try
            {
                StickyNoteStore.Save(dataDirectory, stickies);
                stickySaveFailed = false;
            }
            catch (Exception ex)
            {
                // Never fail silently: stickies are the user's pinned text —
                // warn once per failure episode, not on every change.
                if (!stickySaveFailed)
                {
                    stickySaveFailed = true;
                    ShowStatusMessage("Could not save sticky notes: " + ex.Message + " — changes will be lost when Win7Note closes.");
                }
            }
        }

        void PersistStickyItem(StickyNoteItem item)
        {
            PersistStickies();
        }

        StickyNoteForm FindStickyForm(StickyNoteItem item)
        {
            foreach (StickyNoteForm form in stickyForms)
                if (ReferenceEquals(form.Item, item)) return form;
            return null;
        }

        StickyNoteForm ShowSticky(StickyNoteItem item)
        {
            if (item == null) return null;
            StickyNoteForm existing = FindStickyForm(item);
            if (existing != null)
            {
                if (!existing.Visible) existing.Show();
                existing.Activate();
                item.Visible = true;
                PersistStickies();
                return existing;
            }
            var form = new StickyNoteForm(item, palette, PersistStickyItem, OpenLinkedStickyNote,
                AttachCurrentToSticky, ScheduleReminderFromSticky, DeleteSticky);
            stickyForms.Add(form);
            form.FormClosed += delegate(object sender, FormClosedEventArgs e)
            {
                stickyForms.Remove(form);
                try { form.Dispose(); } catch { }
            };
            form.Show();
            item.Visible = true;
            PersistStickies();
            return form;
        }

        void ToggleSticky(StickyNoteItem item)
        {
            if (item == null) return;
            StickyNoteForm form = FindStickyForm(item);
            if (form != null && form.Visible)
            {
                item.Visible = false;
                form.Hide();
            }
            else
            {
                ShowSticky(item);
            }
            PersistStickies();
        }

        void DeleteSticky(StickyNoteItem item)
        {
            if (item == null) return;
            StickyNoteForm form = FindStickyForm(item);
            if (form != null)
            {
                form.AllowClose = true;
                form.Close();
            }
            stickies.Remove(item);
            PersistStickies();
            ShowStatusMessage("Sticky deleted.");
        }

        StickyNoteItem CreateStickyItem(string text, string linkedFile)
        {
            var item = new StickyNoteItem { Text = text ?? "", LinkedFile = linkedFile ?? "" };
            try
            {
                var area = Screen.PrimaryScreen.WorkingArea;
                int step = (stickies.Count % 8) * 28;
                item.X = Math.Max(area.Left + 12, area.Right - item.Width - 24 - step);
                item.Y = Math.Max(area.Top + 70 + step, area.Top + 12);
            }
            catch { item.X = 80; item.Y = 80; }
            stickies.Add(item);
            return item;
        }

        void NewStickyNote()
        {
            if (!Visible) ShowMainWindow();
            StickyNoteItem item = CreateStickyItem("", "");
            PersistStickies();
            StickyNoteForm form = ShowSticky(item);
            if (form != null) form.FocusBody();
            ShowStatusMessage("Sticky note pinned — drag its title bar to stick it anywhere on your desktop.");
        }

        void NewStickyFromSelection()
        {
            if (!Visible) ShowMainWindow();
            string text = editor == null ? "" : editor.SelectedText;
            if (string.IsNullOrWhiteSpace(text))
            {
                ShowStatusMessage("Select some text first — New sticky from selection pins it to the desktop.");
                return;
            }
            string linked = "";
            if (current != null && !string.IsNullOrEmpty(current.FilePath))
            {
                try { linked = RoutineSchedule.RelativeLinkedPath(PathSafety.NormalizeRoot(settings.NotesFolder), current.FilePath); } catch { linked = ""; }
            }
            StickyNoteItem item = CreateStickyItem(text.Trim(), linked);
            PersistStickies();
            StickyNoteForm form = ShowSticky(item);
            if (form != null) form.FocusBody();
            ShowStatusMessage("Selection pinned as a sticky note" + (linked.Length > 0 ? " (attached to " + current.Title + ")" : "") + ".");
        }

        void OpenLinkedStickyNote(StickyNoteItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.LinkedFile))
            {
                ShowStatusMessage("This sticky is not attached to a note yet — use Attach current note in its menu.");
                return;
            }
            string root = settings == null ? "" : PathSafety.NormalizeRoot(settings.NotesFolder);
            string path = RoutineSchedule.ResolveLinkedPath(root, item.LinkedFile);
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                ShowStatusMessage("The note linked to this sticky no longer exists.");
                return;
            }
            if (!Visible) ShowMainWindow();
            OpenFile(path);
        }

        bool AttachCurrentToSticky(StickyNoteItem item)
        {
            if (item == null) return false;
            if (current == null || string.IsNullOrEmpty(current.FilePath))
            {
                ShowStatusMessage("Open and save a note first, then attach it to this sticky.");
                return false;
            }
            try
            {
                string root = PathSafety.NormalizeRoot(settings.NotesFolder);
                item.LinkedFile = RoutineSchedule.RelativeLinkedPath(root, current.FilePath);
            }
            catch { item.LinkedFile = current.FilePath; }
            PersistStickies();
            StickyNoteForm form = FindStickyForm(item);
            if (form != null) form.RefreshTitle();
            ShowStatusMessage("Sticky attached to " + current.Title + " — double-click its menu any time to open it.");
            return true;
        }

        void ScheduleReminderFromSticky(StickyNoteItem item)
        {
            if (item == null) return;
            if (!Visible) ShowMainWindow();
            string title = item.FirstLine();
            if (title.Length > 60) title = title.Substring(0, 57) + "...";
            if (title.Length == 0) title = "Sticky reminder";
            DateTime when = DateTime.Now.AddHours(1);
            var routine = new RoutineItem
            {
                Title = title,
                Notes = item.Text ?? "",
                Kind = "once",
                Date = when.ToString("yyyy-MM-dd"),
                Minutes = when.Hour * 60 + when.Minute,
                ReminderLeadMinutes = 0,
                LinkedFile = item.LinkedFile ?? "",
                Enabled = true
            };
            using (var dialog = new RoutineEditDialog(routine, when.Date, PathSafety.NormalizeRoot(settings.NotesFolder), palette))
            {
                if (dialog.ShowDialog(this) == DialogResult.OK && dialog.Result != null)
                {
                    routines.Add(dialog.Result);
                    PersistRoutines();
                    ShowStatusMessage("Reminder scheduled: " + dialog.Result.Title + " — alarms ring from the tray even when Win7Note is hidden.");
                }
            }
        }

        string StickyMenuLabel(StickyNoteItem item)
        {
            string label = item.FirstLine();
            if (label.Length == 0 && !string.IsNullOrEmpty(item.LinkedFile))
                label = Path.GetFileNameWithoutExtension(item.LinkedFile.Replace('/', Path.DirectorySeparatorChar));
            if (label.Length == 0) label = "(empty sticky)";
            if (label.Length > 34) label = label.Substring(0, 31) + "...";
            return label;
        }

        // Theme changes replace the palette object; sticky forms captured the
        // old one, so rebuild the visible ones (geometry/text live in the items).
        // Theme changes replace the palette object; each sticky form recolors
        // itself in place via IPaletteTarget (geometry/text live in the items).
        void ApplyPaletteToStickies()
        {
            foreach (StickyNoteForm form in stickyForms) form.ApplyPalette(palette);
        }

        void RefreshStickyMenu()
        {
            if (stickyMenu == null) return;
            stickyMenu.DropDownItems.Clear();
            stickyMenu.DropDownItems.Add(Item("&New sticky note", Keys.Control | Keys.Alt | Keys.S, delegate { NewStickyNote(); }));
            stickyMenu.DropDownItems.Add(Item("New sticky from &selection", Keys.None, delegate { NewStickyFromSelection(); }));
            stickyMenu.DropDownItems.Add(new ToolStripSeparator());
            if (stickies.Count == 0)
            {
                var none = new ToolStripMenuItem("(no stickies yet — pin your first above)") { Enabled = false };
                stickyMenu.DropDownItems.Add(none);
                return;
            }
            foreach (StickyNoteItem item in stickies)
            {
                StickyNoteItem captured = item;
                var menuItem = new ToolStripMenuItem(StickyMenuLabel(captured));
                menuItem.Checked = captured.Visible;
                menuItem.Click += delegate { ToggleSticky(captured); };
                stickyMenu.DropDownItems.Add(menuItem);
            }
        }
    }
}
