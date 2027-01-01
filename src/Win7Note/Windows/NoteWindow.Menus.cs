using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Win7Note
{
    public sealed partial class NoteWindow
    {
        ToolStripMenuItem Item(string text, Keys shortcut, EventHandler action)
        {
            var item = new ToolStripMenuItem(text);
            if (shortcut != Keys.None) item.ShortcutKeys = shortcut;
            item.Click += action;
            return item;
        }

        void BuildMenus()
        {
            menu = new MenuStrip();
            var file = new ToolStripMenuItem("&File");
            file.DropDownItems.Add(Item("&New scratchpad", Keys.Control | Keys.N, delegate { NewScratch(""); }));
            file.DropDownItems.Add(Item("&Open...", Keys.Control | Keys.O, delegate { OpenFilesDialog(); }));
            file.DropDownItems.Add(Item("&Quick open note...", Keys.Control | Keys.P, delegate { ShowQuickOpen(); }));
            recentFilesMenu = new ToolStripMenuItem("&Recent files");
            UpdateRecentFilesMenu();
            file.DropDownItems.Add(recentFilesMenu);
            file.DropDownItems.Add(Item("Open &notebooks folder in Explorer", Keys.None, delegate { OpenFolderInExplorer(); }));
            file.DropDownItems.Add(Item("Change &notebooks folder...", Keys.None, delegate { ChooseNotesFolder(); }));
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add(Item("&Save", Keys.Control | Keys.S, delegate { if (current != null) SaveDocument(current, false); }));
            file.DropDownItems.Add(Item("Save &as...", Keys.Control | Keys.Shift | Keys.S, delegate { if (current != null) SaveDocument(current, true); }));
            file.DropDownItems.Add(Item("Save a&ll", Keys.Control | Keys.Shift | Keys.A, delegate { SaveAllDocuments(); }));
            file.DropDownItems.Add(Item("&Back up notebooks folder now", Keys.Control | Keys.Shift | Keys.B, delegate { RunBackupNow(); }));
            exportMenu = new ToolStripMenuItem("&Export");
            exportMenu.DropDownItems.Add(Item("Export as &Markdown (.md)", Keys.None, delegate { ExportCurrentAsMarkdown(); }));
            exportMenu.DropDownItems.Add(Item("Export as &HTML", Keys.None, delegate { ExportCurrentAsHtml(); }));
            exportMenu.DropDownItems.Add(Item("Export &All as Markdown...", Keys.None, delegate { ExportAllAsMarkdown(); }));
            file.DropDownItems.Add(exportMenu);
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add(Item("&Close tab", Keys.Control | Keys.W, delegate { if (current != null) CloseDocument(current); }));
            file.DropDownItems.Add(Item("E&xit", Keys.None, delegate { ExitApplication(); }));

            var notebook = new ToolStripMenuItem("&Notebook");
            notebook.DropDownItems.Add(Item("New note in selected &folder", Keys.Control | Keys.Shift | Keys.N, delegate { NewNoteInSelectedFolder(); }));
            notebook.DropDownItems.Add(Item("New f&older", Keys.None, delegate { NewFolderInSelectedFolder(); }));
            notebook.DropDownItems.Add(Item("&Rename", Keys.None, delegate { RenameSelectedNode(); }));
            notebook.DropDownItems.Add(Item("&Delete (to Recycle Bin)", Keys.None, delegate { DeleteSelectedNode(); }));
            notebook.DropDownItems.Add(new ToolStripSeparator());
            notebook.DropDownItems.Add(Item("Open in &Explorer", Keys.None, delegate { OpenSelectedInExplorer(); }));
            notebook.DropDownItems.Add(Item("&Refresh", Keys.F5, delegate { RefreshTree(); }));

            var edit = new ToolStripMenuItem("&Edit");
            edit.DropDownItems.Add(Item("&Undo", Keys.Control | Keys.Z, delegate { editor.Undo(); }));
            edit.DropDownItems.Add(Item("&Redo", Keys.Control | Keys.Y, delegate { editor.Redo(); }));
            edit.DropDownItems.Add(new ToolStripSeparator());
            edit.DropDownItems.Add(Item("Cu&t", Keys.Control | Keys.X, delegate { editor.Cut(); }));
            edit.DropDownItems.Add(Item("&Copy", Keys.Control | Keys.C, delegate { editor.Copy(); }));
            edit.DropDownItems.Add(Item("&Paste", Keys.Control | Keys.V, delegate { editor.Paste(); }));
            edit.DropDownItems.Add(Item("Insert &image\u2026", Keys.Control | Keys.Shift | Keys.I, delegate { InsertImageFromPicker(); }));
            edit.DropDownItems.Add(Item("Select &all", Keys.Control | Keys.A, delegate { editor.SelectAll(); }));
            edit.DropDownItems.Add(new ToolStripSeparator());
            edit.DropDownItems.Add(Item("&Find...", Keys.Control | Keys.F, delegate { ShowFind(false); }));
            edit.DropDownItems.Add(Item("&Replace...", Keys.Control | Keys.H, delegate { ShowFind(true); }));
            edit.DropDownItems.Add(Item("Find &next", Keys.F3, delegate { FindNext(false); }));
            edit.DropDownItems.Add(Item("Find &previous", Keys.Shift | Keys.F3, delegate { FindNext(true); }));

            var tools = new ToolStripMenuItem("&Tools");
            tools.DropDownItems.Add(Item("Check &spelling...", Keys.F7, delegate { CheckSpelling(); }));
            autoCorrectItem = Item("Autocorrect &common typos", Keys.None, delegate
            {
                settings.AutoCorrect = !settings.AutoCorrect;
                autoCorrectItem.Checked = settings.AutoCorrect;
                sessionDirty = true;
            });
            tools.DropDownItems.Add(autoCorrectItem);
            tools.DropDownItems.Add(new ToolStripSeparator());
            stickyMenu = new ToolStripMenuItem("&Sticky notes");
            stickyMenu.DropDownOpening += delegate { RefreshStickyMenu(); };
            tools.DropDownItems.Add(stickyMenu);
            tools.DropDownItems.Add(Item("&Settings...", Keys.Control | Keys.Oemcomma, delegate { ShowSettings(); }));
            tools.DropDownItems.Add(Item("&Jump to heading...", Keys.Control | Keys.J, delegate { JumpToHeadingPalette(); }));
            tools.DropDownItems.Add(Item("&Font and size...", Keys.None, delegate { ChooseFont(); }));
            tools.DropDownItems.Add(Item("&Increase font size", Keys.Control | Keys.Oemplus, delegate { AdjustFont(1f); }));
            tools.DropDownItems.Add(Item("&Decrease font size", Keys.Control | Keys.OemMinus, delegate { AdjustFont(-1f); }));
            tools.DropDownItems.Add(Item("&Reset font size", Keys.Control | Keys.D0, delegate { SetFontSize(11f); }));

            var novel = new ToolStripMenuItem("&Novel");
            var templates = new ToolStripMenuItem("New from &template");
            foreach (NoteTemplate template in NoteTemplates.All())
            {
                NoteTemplate captured = template;
                templates.DropDownItems.Add(Item(captured.Name, Keys.None, delegate { CreateFromTemplate(captured); }));
            }
            writerZoneItem = Item("&Writer's Zone", Keys.None, delegate { ToggleWriterZone(); });
            writerZoneItem.Checked = settings.ShowWriterZone;
            novel.DropDownItems.Add(writerZoneItem);
            novel.DropDownItems.Add(templates);
            novel.DropDownItems.Add(new ToolStripSeparator());
            novel.DropDownItems.Add(Item("&Revision checklist (5 passes)...", Keys.None, delegate { OpenRevisionChecklist(); }));
            novel.DropDownItems.Add(Item("&Calendar & routine...", Keys.Control | Keys.Shift | Keys.C, delegate { OpenCalendar(); }));
            novel.DropDownItems.Add(Item("&Next chapter", Keys.None, delegate { CreateNextChapter(); }));
            novel.DropDownItems.Add(Item("&Update chapter index", Keys.None, delegate { UpdateChapterIndex(); }));
            novel.DropDownItems.Add(Item("Novel &planner (binder & corkboard)...", Keys.None, delegate { OpenNovelPlanner(); }));
            novel.DropDownItems.Add(Item("&Snapshot chapter...", Keys.None, delegate { OpenSnapshots(); }));
            novel.DropDownItems.Add(Item("E&xport manuscript...", Keys.None, delegate { ExportManuscript(); }));
            novel.DropDownItems.Add(Item("Copy for &Webnovel — body only", Keys.Control | Keys.Alt | Keys.C, delegate { CopyChapterForPosting(); }));
            novel.DropDownItems.Add(Item("Copy chapter &title", Keys.None, delegate { CopyChapterTitle(); }));
            novel.DropDownItems.Add(Item("&Open Webnovel author zone (Inkstone)", Keys.None, delegate { OpenWebnovelAuthorZone(); }));
            novel.DropDownItems.Add(Item("Copy for &Patreon — early access", Keys.Control | Keys.Alt | Keys.P, delegate { CopyChapterForPatreon(); }));
            novel.DropDownItems.Add(Item("Set &word target...", Keys.None, delegate { PromptWordTarget(); }));
            novel.DropDownItems.Add(new ToolStripSeparator());
            novel.DropDownItems.Add(Item("Start / &pause sprint", Keys.None, delegate { ToggleSprint(); }));
            novel.DropDownItems.Add(Item("&Reset sprint", Keys.None, delegate { ResetSprint(); }));
            var sprintLength = new ToolStripMenuItem("Sprint &length");
            foreach (int minutes in new int[] { 10, 15, 20, 25, 30, 40, 45, 60 })
            {
                int captured = minutes;
                sprintLength.DropDownItems.Add(Item(captured + " minutes", Keys.None, delegate { SetSprintMinutes(captured); }));
            }
            novel.DropDownItems.Add(sprintLength);
            novel.DropDownItems.Add(new ToolStripSeparator());
            novel.DropDownItems.Add(Item("One-click &backup now", Keys.None, delegate { RunBackupNow(); }));

            var view = new ToolStripMenuItem("&View");
            var theme = new ToolStripMenuItem("&Theme");
            lightThemeItem = Item("Win7 &light", Keys.None, delegate { SetTheme("Light"); });
            darkThemeItem = Item("&Dark", Keys.None, delegate { SetTheme("Dark"); });
            systemThemeItem = Item("&Use Windows setting", Keys.None, delegate { SetTheme("System"); });
            theme.DropDownItems.AddRange(new ToolStripItem[] { lightThemeItem, darkThemeItem, systemThemeItem });
            view.DropDownItems.Add(theme);
            sidebarItem = Item("Show &sidebar", Keys.Control | Keys.B, delegate
            {
                settings.ShowSidebar = !settings.ShowSidebar;
                mainSplit.Panel1Collapsed = !settings.ShowSidebar;
                sidebarItem.Checked = settings.ShowSidebar;
                sessionDirty = true;
            });
            view.DropDownItems.Add(sidebarItem);
            wordWrapItem = Item("&Word wrap", Keys.None, delegate
            {
                settings.WordWrap = !settings.WordWrap;
                editor.WordWrap = settings.WordWrap;
                wordWrapItem.Checked = settings.WordWrap;
                sessionDirty = true;
            });
            view.DropDownItems.Add(wordWrapItem);
            countsItem = Item("Character and &selection counts", Keys.None, delegate
            {
                settings.ShowCounts = !settings.ShowCounts;
                countsItem.Checked = settings.ShowCounts;
                UpdateStatus();
                sessionDirty = true;
            });
            view.DropDownItems.Add(countsItem);
            toolbarItem = Item("&Toolbar", Keys.None, delegate
            {
                settings.ShowToolbar = !settings.ShowToolbar;
                toolbarItem.Checked = settings.ShowToolbar;
                if (toolbar != null) toolbar.Visible = settings.ShowToolbar && !settings.ZenMode;
                sessionDirty = true;
            });
            view.DropDownItems.Add(toolbarItem);
            typewriterItem = Item("&Typewriter mode (centre current line)", Keys.None, delegate
            {
                settings.TypewriterMode = !settings.TypewriterMode;
                typewriterItem.Checked = settings.TypewriterMode;
                sessionDirty = true;
            });
            view.DropDownItems.Add(typewriterItem);
            fadeItem = Item("&Fade other paragraphs (document view)", Keys.None, delegate
            {
                settings.FadeOtherParagraphs = !settings.FadeOtherParagraphs;
                fadeItem.Checked = settings.FadeOtherParagraphs;
                sessionDirty = true;
                if (documentViewOn) RenderDocumentView();
            });
            fadeItem.Checked = settings.FadeOtherParagraphs;
            view.DropDownItems.Add(fadeItem);
            alwaysOnTopItem = Item("&Always on top", Keys.None, delegate
            {
                settings.AlwaysOnTop = !settings.AlwaysOnTop;
                TopMost = settings.AlwaysOnTop;
                alwaysOnTopItem.Checked = settings.AlwaysOnTop;
                sessionDirty = true;
            });
            view.DropDownItems.Add(alwaysOnTopItem);
            closeToTrayItem = Item("&Close button minimizes to tray", Keys.None, delegate
            {
                settings.CloseToTray = !settings.CloseToTray;
                closeToTrayItem.Checked = settings.CloseToTray;
                sessionDirty = true;
            });
            view.DropDownItems.Add(closeToTrayItem);
            view.DropDownItems.Add(new ToolStripSeparator());
            view.DropDownItems.Add(Item("&Tags editor", Keys.Control | Keys.T, delegate { if (tagPanel.Visible) HideTagEditor(); else ShowTagEditor(); }));
            view.DropDownItems.Add(Item("&Global search", Keys.Control | Keys.G, delegate
            {
                if (globalSearchBox == null) return;
                if (mainSplit.Panel1Collapsed)
                {
                    settings.FocusMode = false;
                    settings.ZenMode = false;
                    if (focusModeItem != null) focusModeItem.Checked = false;
                    if (zenModeItem != null) zenModeItem.Checked = false;
                    ApplyZenFocusMode();
                }
                globalSearchBox.Focus();
                globalSearchBox.SelectAll();
            }));
            view.DropDownItems.Add(new ToolStripSeparator());
            focusModeItem = Item("&Focus mode (hide sidebar)", Keys.Control | Keys.Shift | Keys.F, delegate { ToggleFocusMode(); });
            view.DropDownItems.Add(focusModeItem);
            zenModeItem = Item("&Zen mode (fullscreen minimal)", Keys.Control | Keys.Shift | Keys.Z, delegate { ToggleZenMode(); });
            view.DropDownItems.Add(zenModeItem);
            view.DropDownItems.Add(new ToolStripSeparator());
            documentViewItem = Item("&Document view (rendered)", Keys.F9, delegate { ToggleDocumentView(); });
            view.DropDownItems.Add(documentViewItem);
            view.DropDownItems.Add(Item("&Privacy blur", Keys.Control | Keys.Shift | Keys.H, delegate { TogglePrivacyBlur(); }));

            var window = new ToolStripMenuItem("&Window");
            window.DropDownItems.Add(Item("&Next tab", Keys.Control | Keys.Tab, delegate { CycleTab(1); }));
            window.DropDownItems.Add(Item("&Previous tab", Keys.Control | Keys.Shift | Keys.Tab, delegate { CycleTab(-1); }));
            window.DropDownItems.Add(new ToolStripSeparator());
            pinnedTabItem = Item("&Pin current tab", Keys.Control | Keys.Shift | Keys.P, delegate { TogglePinCurrentTab(); });
            window.DropDownItems.Add(pinnedTabItem);

            var help = new ToolStripMenuItem("&Help");
            help.DropDownItems.Add(Item("&Keyboard shortcuts", Keys.F1, delegate { using (var dialog = new ShortcutsDialog(palette)) dialog.ShowDialog(this); }));
            help.DropDownItems.Add(Item("&About", Keys.None, delegate { using (var dialog = new AboutDialog(VersionText(), palette)) dialog.ShowDialog(this); }));

            menu.Items.AddRange(new ToolStripItem[] { file, notebook, edit, tools, novel, view, window, help });
            MainMenuStrip = menu;
        }

        internal bool IsDocumentPinned(NoteDocument document)
        {
            return document != null && settings.PinnedTabIds != null && settings.PinnedTabIds.Contains(document.Id);
        }

        void TogglePinCurrentTab()
        {
            if (current == null) return;
            if (settings.PinnedTabIds == null) settings.PinnedTabIds = new List<string>();
            if (settings.PinnedTabIds.Contains(current.Id))
                settings.PinnedTabIds.Remove(current.Id);
            else
                settings.PinnedTabIds.Add(current.Id);
            if (pinnedTabItem != null) pinnedTabItem.Checked = IsDocumentPinned(current);
            UpdateTabTitle(current);
            sessionDirty = true;
        }

        void ToggleFocusMode()
        {
            settings.FocusMode = !settings.FocusMode;
            if (focusModeItem != null) focusModeItem.Checked = settings.FocusMode;
            if (!settings.FocusMode) settings.ZenMode = false;
            if (zenModeItem != null) zenModeItem.Checked = settings.ZenMode;
            ApplyZenFocusMode();
            sessionDirty = true;
        }

        void ToggleZenMode()
        {
            settings.ZenMode = !settings.ZenMode;
            if (settings.ZenMode) preZenWindowState = WindowState;
            if (zenModeItem != null) zenModeItem.Checked = settings.ZenMode;
            if (settings.ZenMode)
            {
                settings.FocusMode = true;
                if (focusModeItem != null) focusModeItem.Checked = true;
                settings.TypewriterMode = true;
                if (typewriterItem != null) typewriterItem.Checked = true;
            }
            ApplyZenFocusMode();
            sessionDirty = true;
        }

        void ApplyZenFocusMode()
        {
            if (toolbar != null) toolbar.Visible = settings.ShowToolbar && !settings.ZenMode;
            if (!settings.ZenMode && FormBorderStyle == FormBorderStyle.None)
                WindowState = preZenWindowState;
            if (settings.ZenMode)
            {
                mainSplit.Panel1Collapsed = true;
                if (menu != null) menu.Visible = false;
                if (status != null) status.Visible = false;
                if (findPanel != null) findPanel.Visible = false;
                if (tagPanel != null) tagPanel.Visible = false;
                WindowState = FormWindowState.Maximized;
                FormBorderStyle = FormBorderStyle.None;
            }
            else if (settings.FocusMode)
            {
                mainSplit.Panel1Collapsed = true;
                if (menu != null) menu.Visible = true;
                if (status != null) status.Visible = true;
                FormBorderStyle = FormBorderStyle.Sizable;
            }
            else
            {
                mainSplit.Panel1Collapsed = !settings.ShowSidebar;
                if (menu != null) menu.Visible = true;
                if (status != null) status.Visible = true;
                FormBorderStyle = FormBorderStyle.Sizable;
            }
        }

        ToolStripButton AddToolbarButton(string text, string toolTip, EventHandler action)
        {
            var button = new ToolStripButton(text)
            {
                ToolTipText = toolTip,
                DisplayStyle = ToolStripItemDisplayStyle.Text,
                Padding = new Padding(6, 2, 6, 2),
                Margin = new Padding(1, 0, 1, 0)
            };
            button.Click += action;
            toolbar.Items.Add(button);
            return button;
        }

        void BuildToolbar()
        {
            toolbar = new ToolStrip
            {
                GripStyle = ToolStripGripStyle.Hidden,
                Padding = new Padding(6, 3, 6, 3),
                CanOverflow = true
            };
            AddToolbarButton("New", "New scratchpad (Ctrl+N)", delegate { NewScratch(""); });
            AddToolbarButton("Open", "Open note (Ctrl+O)", delegate { OpenFilesDialog(); });
            AddToolbarButton("Save", "Save (Ctrl+S)", delegate { if (current != null) SaveDocument(current, false); });
            toolbar.Items.Add(new ToolStripSeparator());
            AddToolbarButton("Quick Open", "Quick open by name — creates it if missing (Ctrl+P)", delegate { ShowQuickOpen(); });
            AddToolbarButton("Find", "Find (Ctrl+F)", delegate { ShowFind(false); });
            var templatesButton = new ToolStripDropDownButton
            {
                Text = "Templates",
                ToolTipText = "New from novel template",
                DisplayStyle = ToolStripItemDisplayStyle.Text,
                Padding = new Padding(6, 2, 6, 2),
                Margin = new Padding(1, 0, 1, 0)
            };
            foreach (NoteTemplate template in NoteTemplates.All())
            {
                NoteTemplate captured = template;
                templatesButton.DropDownItems.Add(Item(captured.Name, Keys.None, delegate { CreateFromTemplate(captured); }));
            }
            toolbar.Items.Add(templatesButton);
            toolbar.Items.Add(new ToolStripSeparator());
            AddToolbarButton("Calendar", "Calendar & routine schedule (Ctrl+Shift+C)", delegate { OpenCalendar(); });
            AddToolbarButton("Document", "Document view — rendered Markdown (F9)", delegate { ToggleDocumentView(); });
            AddToolbarButton("Writer's Zone", "Writer's Zone — sprint, word target, today's schedule and novel tools in one panel", delegate { ToggleWriterZone(); });
            toolbarZenButton = AddToolbarButton("Zen", "Zen mode — fullscreen minimal (Ctrl+Shift+Z)", delegate { ToggleZenMode(); });
            toolbar.Items.Add(new ToolStripSeparator());
            AddToolbarButton("Settings", "Settings (Ctrl+,)", delegate { ShowSettings(); });
        }

        void ShowQuickOpen()
        {
            if (!Visible) ShowMainWindow();
            string root = PathSafety.NormalizeRoot(settings.NotesFolder);
            if (root.Length == 0) return;
            using (var dialog = new QuickOpenDialog(root, palette))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                if (!string.IsNullOrEmpty(dialog.SelectedPath))
                {
                    OpenFile(dialog.SelectedPath);
                    return;
                }
                if (!string.IsNullOrEmpty(dialog.CreateTitle))
                {
                    string safe = PathSafety.SafeFileName(dialog.CreateTitle.Trim() + ".md");
                    if (safe == null)
                    {
                        ShowStatusMessage("'" + dialog.CreateTitle + "' is not a valid note name.");
                        return;
                    }
                    try
                    {
                        string path = UniquePath(root, Path.GetFileNameWithoutExtension(safe), ".md");
                        if (!PathSafety.IsWithin(root, path, false)) return;
                        SessionStore.WriteAtomic(path, "# " + Path.GetFileNameWithoutExtension(safe) + "\n\n");
                        RefreshTree();
                        OpenFile(path);
                    }
                    catch (Exception ex) { ShowStatusMessage("Could not create note: " + ex.Message); }
                }
            }
        }

        void ShowSettings()
        {
            using (var dialog = new SettingsDialog(settings, palette, StartupRegistrar.IsEnabled()))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                bool folderChanged = !string.Equals(dialog.NotesFolderValue ?? "", settings.NotesFolder ?? "", StringComparison.OrdinalIgnoreCase);
                settings.Theme = dialog.ThemeValue;
                settings.WordWrap = dialog.WordWrapValue;
                settings.ShowCounts = dialog.ShowCountsValue;
                settings.TypewriterMode = dialog.TypewriterModeValue;
                settings.AutoCorrect = dialog.AutoCorrectValue;
                settings.ShowToolbar = dialog.ShowToolbarValue;
                settings.CloseToTray = dialog.CloseToTrayValue;
                settings.RemindersEnabled = dialog.RemindersEnabledValue;
                settings.ReminderSound = dialog.ReminderSoundValue;
                settings.WordTarget = dialog.WordTargetValue;
                settings.SprintMinutes = SprintClock.ClampMinutes(dialog.SprintMinutesValue);
                settings.DailyWordGoal = Math.Max(0, Math.Min(100000, dialog.DailyWordGoalValue));
                settings.ChapterWordTarget = Math.Max(0, Math.Min(100000, dialog.ChapterWordTargetValue));
                RefreshWriterZoneActivity();
                if (!string.IsNullOrWhiteSpace(dialog.NotesFolderValue)) settings.NotesFolder = dialog.NotesFolderValue;
                if (dialog.SelectedFont != null)
                {
                    Font old = editor.Font;
                    editor.Font = dialog.SelectedFont;
                    dialog.ReleaseFont();
                    old.Dispose();
                }
                editor.WordWrap = settings.WordWrap;
                if (dialog.StartWithWindowsValue != StartupRegistrar.IsEnabled())
                    SetStartWithWindows(dialog.StartWithWindowsValue);
                if (folderChanged)
                {
                    try { Directory.CreateDirectory(settings.NotesFolder); } catch { }
                    RefreshTree();
                }
                ApplyTheme();
                UpdateStatus();
                sessionDirty = true;
            }
        }

        static string VersionText()
        {
            var version = typeof(NoteWindow).Assembly.GetName().Version;
            return version == null ? "2.18.0" : version.ToString();
        }
    }
}
