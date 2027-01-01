using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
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
            recentFilesMenu = new ToolStripMenuItem("&Recent files");
            UpdateRecentFilesMenu();
            file.DropDownItems.Add(recentFilesMenu);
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
            novel.DropDownItems.Add(templates);
            novel.DropDownItems.Add(new ToolStripSeparator());
            novel.DropDownItems.Add(Item("&Revision checklist (5 passes)...", Keys.None, delegate { OpenRevisionChecklist(); }));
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
            view.DropDownItems.Add(Item("Markdown &preview", Keys.F9, delegate { ShowMarkdownPreview(); }));
            view.DropDownItems.Add(Item("&Privacy blur", Keys.Control | Keys.Shift | Keys.H, delegate { TogglePrivacyBlur(); }));

            var window = new ToolStripMenuItem("&Window");
            window.DropDownItems.Add(Item("&Next tab", Keys.Control | Keys.Tab, delegate { CycleTab(1); }));
            window.DropDownItems.Add(Item("&Previous tab", Keys.Control | Keys.Shift | Keys.Tab, delegate { CycleTab(-1); }));
            window.DropDownItems.Add(new ToolStripSeparator());
            pinnedTabItem = Item("&Pin current tab", Keys.Control | Keys.Shift | Keys.P, delegate { TogglePinCurrentTab(); });
            window.DropDownItems.Add(pinnedTabItem);

            var help = new ToolStripMenuItem("&Help");
            help.DropDownItems.Add(Item("&Keyboard shortcuts", Keys.F1, delegate { ShowShortcuts(); }));
            help.DropDownItems.Add(Item("&About", Keys.None, delegate { ShowAbout(); }));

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
            }
            ApplyZenFocusMode();
            sessionDirty = true;
        }

        void ApplyZenFocusMode()
        {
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

        void ShowShortcuts()
        {
            MessageBox.Show(this,
                "Win7Note Keyboard Shortcuts\n\n" +
                "Tabs & Files:\n" +
                "  Ctrl+N         New scratchpad\n" +
                "  Ctrl+O         Open note\n" +
                "  Ctrl+S         Save\n" +
                "  Ctrl+Shift+S   Save as\n" +
                "  Ctrl+Shift+A   Save all\n" +
                "  Ctrl+W         Close tab\n" +
                "  Ctrl+Tab       Next tab\n" +
                "  Ctrl+Shift+Tab Previous tab\n" +
                "  Ctrl+Shift+P   Pin/unpin tab\n\n" +
                "Editing:\n" +
                "  Ctrl+Z / Ctrl+Y  Undo / Redo\n" +
                "  Ctrl+X / C / V   Cut / Copy / Paste\n" +
                "  Ctrl+A           Select all\n" +
                "  Ctrl+Plus/Minus  Font size\n" +
                "  Ctrl+0           Reset font size\n\n" +
                "Search:\n" +
                "  Ctrl+F           Find\n" +
                "  Ctrl+H           Replace\n" +
                "  F3 / Shift+F3    Next / Previous match\n" +
                "  Ctrl+G           Global search\n" +
                "  F7               Spell check\n" +
                "  F9               Markdown preview (safe rendered view)\n\n" +
                "Navigation:\n" +
                "  Ctrl+B           Toggle sidebar\n" +
                "  Ctrl+Shift+F     Focus mode (hide sidebar)\n" +
                "  Ctrl+Shift+Z     Zen mode (fullscreen)\n" +
                "  F5               Refresh notebooks\n" +
                "  Ctrl+T           Tags editor\n\n" +
                "Novel tools:\n" +
                "  Novel menu       Beat-sheet templates, character sheets, revision checklist\n" +
                "  Ctrl+Shift+B     One-click backup of the notebooks folder\n" +
                "  Status bar       Click word target to change it; click Sprint to start/pause,\n" +
                "                   right-click Sprint to pick 10–60 minutes\n" +
                "  Ctrl+Shift+H     Privacy blur (or press H when the editor is not focused)\n" +
                "  H / Esc          Return from privacy blur\n\n" +
                "Other:\n" +
                "  F1               This help\n" +
                "  Esc              Close dialogs/find\n" +
                "  Double-click [[link]] to follow or create a wiki link",
                "Keyboard Shortcuts", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        static string VersionText()
        {
            var version = typeof(NoteWindow).Assembly.GetName().Version;
            return version == null ? "2.0.0" : version.ToString();
        }

        void ShowAbout()
        {
            MessageBox.Show(this,
                "Win7Note — lean desktop writing gadget and TOC notepad for novelists\n\n" +
                "Version " + VersionText() + "\n\n" +
                "Features:\n" +
                "• Frameless desktop gadget bar with snapping, topmost toggle and tray docking\n" +
                "• Tabs with atomic session recovery\n" +
                "• Markdown TOC with instant click-to-jump\n" +
                "• Real nested folders, [[wiki links]], #tags, backlinks, global search\n" +
                "• Beat-sheet templates, character sheets, 5-pass revision checklist\n" +
                "• Word target and 10–60 minute sprint timer in the status bar\n" +
                "• One-click backup, privacy blur, safe Markdown preview\n" +
                "• Light/Dark/System themes, native spellcheck, focus & zen modes\n\n" +
                "Built with .NET Framework — fully offline, no telemetry\n" +
                "© 2026",
                "About Win7Note", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
