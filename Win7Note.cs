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
    public sealed partial class NoteWindow : Form
    {
        readonly string dataDirectory;
        readonly List<NoteDocument> documents = new List<NoteDocument>();

        MenuStrip menu;
        TabControl tabs;
        NoteTabStrip tabStrip;

        internal List<NoteDocument> DocumentsList { get { return documents; } }
        internal NoteDocument CurrentDocument { get { return current; } }
        RichTextBox editor;
        Panel editorHost;
        TreeView filesTree;
        ListBox tocList;
        SplitContainer mainSplit;
        SplitContainer sideSplit;
        Panel findPanel;
        FlowLayoutPanel replaceRow;
        TextBox findBox;
        TextBox replaceBox;
        CheckBox matchCaseBox;
        Label findStatus;
        StatusStrip status;
        ToolStripStatusLabel statusPath;
        ToolStripStatusLabel statusCounts;
        ContextMenuStrip treeMenu;
        Timer sessionTimer;
        Timer tocTimer;
        Timer statusTimer;

        Panel tagPanel;
        Label tagLabel;
        TextBox tagBox;
        Panel tagsFilterPanel;
        Label tagsFilterLabel;
        TextBox tagsFilterBox;
        string tagsFilter;
        Panel globalSearchPanel;
        Label globalSearchLabel;
        TextBox globalSearchBox;
        Panel backlinksPanel;
        Label backlinksLabel;
        ListBox backlinksList;
        NoteDocument tagOwner;

        ToolStripMenuItem lightThemeItem;
        ToolStripMenuItem darkThemeItem;
        ToolStripMenuItem systemThemeItem;
        ToolStripMenuItem wordWrapItem;
        ToolStripMenuItem countsItem;
        ToolStripMenuItem sidebarItem;
        ToolStripMenuItem alwaysOnTopItem;
        ToolStripMenuItem autoCorrectItem;
        ToolStripMenuItem startWithWindowsItem;
        ToolStripMenuItem floatingBarItem;
        ToolStripMenuItem zenModeItem;
        ToolStripMenuItem focusModeItem;
        ToolStripMenuItem pinnedTabItem;

        NotifyIcon trayIcon;
        ContextMenuStrip trayMenu;
        FloatingBar floatingBar;

        AppSettings settings;
        NotePalette palette;
        NoteDocument current;
        List<TocEntry> tocEntries = new List<TocEntry>();
        bool loadingEditor;
        bool sessionDirty;
        bool tocSync;
        bool suppressShow;
        bool exitRequested;
        int untitledCounter = 1;

        // Polish features
        List<int> searchMatchPositions = new List<int>();
        int currentSearchMatchIndex = -1;
        ToolStripMenuItem recentFilesMenu;
        ToolStripMenuItem exportMenu;
        FormWindowState preZenWindowState = FormWindowState.Normal;

        public NoteWindow(string dataDirectory, string[] openFiles, bool startInTray)
        {
            this.dataDirectory = dataDirectory;
            Directory.CreateDirectory(dataDirectory);
            SessionData session = SessionStore.Load(dataDirectory);
            settings = session == null || session.Settings == null ? new AppSettings() : session.Settings;
            NormalizeSettings();
            // Avro-style: start with Windows out of the box, once, without asking every boot.
            bool shouldRegisterStartup = !Program.SuppressStartupRegistration && (!settings.StartupDecided || StartupRegistrar.IsEnabled());
            if (!settings.StartupDecided)
            {
                settings.StartupDecided = true;
                sessionDirty = true;
            }
            // Refresh an existing registration too, so moving the exe or changing --data-dir never strands startup on an old path.
            try { if (shouldRegisterStartup) StartupRegistrar.Enable(Application.ExecutablePath, dataDirectory); } catch { }

            Text = "Win7Note";
            StartPosition = FormStartPosition.Manual;
            if (settings.IsMaximized) WindowState = FormWindowState.Maximized;
            else SetBounds(settings.X, settings.Y, settings.Width, settings.Height);
            MinimumSize = new Size(760, 480);
            AutoScaleMode = AutoScaleMode.Dpi;
            KeyPreview = true;
            Font = new Font("Segoe UI", 9f);
            Icon = CreateNoteIcon();

            suppressShow = startInTray;
            InitializePalette();
            BuildFindPanel();
            BuildMenus();
            BuildLayout();
            BuildSprintMenu();
            InitializeNovelTools();
            BuildTreeContextMenu();
            BuildTray();
            if (settings.ShowBar && !Program.SuppressTray) ShowFloatingBar();
            ApplyTheme();
            RestoreDocuments(session, openFiles);

            // Apply saved window state
            if (settings.IsMaximized) WindowState = FormWindowState.Maximized;
            if (settings.SplitterDistanceMain > 0)
                mainSplit.SplitterDistance = Math.Max(mainSplit.Panel1MinSize, Math.Min(settings.SplitterDistanceMain, mainSplit.Width - mainSplit.Panel2MinSize - mainSplit.SplitterWidth));
            if (settings.SplitterDistanceSide > 0)
                sideSplit.SplitterDistance = Math.Max(sideSplit.Panel1MinSize, Math.Min(settings.SplitterDistanceSide, sideSplit.Height - sideSplit.Panel2MinSize - sideSplit.SplitterWidth));
            if (focusModeItem != null) focusModeItem.Checked = settings.FocusMode;
            if (zenModeItem != null) zenModeItem.Checked = settings.ZenMode;
            ApplyZenFocusMode();

            sessionTimer = new Timer { Interval = 1500 };
            sessionTimer.Tick += delegate { if (sessionDirty) SaveSessionSafely(); };
            sessionTimer.Start();
            tocTimer = new Timer { Interval = 350 };
            tocTimer.Tick += delegate { tocTimer.Stop(); RefreshToc(); };
            statusTimer = new Timer { Interval = 250 };
            statusTimer.Tick += delegate { statusTimer.Stop(); UpdateStatus(); };
            statusTimer.Start();
            Program.EmergencySave = () => SaveSessionSafely();
            UpdateTitleAndStatus();

            AllowDrop = true;
            DragEnter += delegate(object sender, DragEventArgs e)
            {
                if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            };
            DragDrop += delegate(object sender, DragEventArgs e)
            {
                var dropped = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (dropped != null) OpenDroppedFiles(dropped);
            };
        }

        void NormalizeSettings()
        {
            settings.Width = Math.Max(760, settings.Width);
            settings.Height = Math.Max(480, settings.Height);
            settings.SidebarWidth = Math.Max(190, Math.Min(420, settings.SidebarWidth));
            settings.FilesHeight = Math.Max(130, Math.Min(450, settings.FilesHeight));
            if (float.IsNaN(settings.FontSize) || float.IsInfinity(settings.FontSize) || settings.FontSize < 6 || settings.FontSize > 72) settings.FontSize = 11f;
            if ((settings.FontStyle & ~31) != 0) settings.FontStyle = 0;
            if (string.IsNullOrEmpty(settings.FontFamily)) settings.FontFamily = "Consolas";
            if (settings.WordTarget < 0 || settings.WordTarget > 10000000) settings.WordTarget = 50000;
            settings.SprintMinutes = SprintClock.ClampMinutes(settings.SprintMinutes);
            if (string.IsNullOrEmpty(settings.NotesFolder))
                settings.NotesFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Win7Notes");
            try { Directory.CreateDirectory(settings.NotesFolder); }
            catch
            {
                settings.NotesFolder = Path.Combine(dataDirectory, "Notes");
                Directory.CreateDirectory(settings.NotesFolder);
            }
            if (WindowState != FormWindowState.Maximized)
            {
                Rectangle area = Screen.PrimaryScreen.WorkingArea;
                settings.Width = Math.Min(settings.Width, area.Width - 40);
                settings.Height = Math.Min(settings.Height, area.Height - 40);
                settings.X = Math.Min(Math.Max(settings.X, area.Left), area.Right - settings.Width);
                settings.Y = Math.Min(Math.Max(settings.Y, area.Top), area.Bottom - settings.Height);
                SetBounds(settings.X, settings.Y, settings.Width, settings.Height);
            }
        }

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

        Label MakeSectionHeader(string text, int height)
        {
            return new Label
            {
                Text = text,
                Dock = DockStyle.Top,
                Height = height,
                Padding = new Padding(12, 8, 8, 2),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                TextAlign = ContentAlignment.TopLeft
            };
        }

        void PaintSplitter(SplitContainer split, PaintEventArgs e)
        {
            if (palette == null) return;
            using (var brush = new SolidBrush(palette.Panel)) e.Graphics.FillRectangle(brush, e.ClipRectangle);
            using (var pen = new Pen(palette.Border, 1f))
            {
                if (split.Orientation == Orientation.Vertical)
                {
                    int x = split.SplitterDistance + split.SplitterWidth / 2;
                    e.Graphics.DrawLine(pen, x, 0, x, split.Height);
                }
                else
                {
                    int y = split.SplitterDistance + split.SplitterWidth / 2;
                    e.Graphics.DrawLine(pen, 0, y, split.Width, y);
                }
            }
        }

        void BuildLayout()
        {
            status = new StatusStrip { Padding = new Padding(8, 0, 10, 0) };
            statusPath = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft, AutoToolTip = true, Padding = new Padding(2, 0, 8, 0) };
            statusCounts = new ToolStripStatusLabel { AutoToolTip = true, Padding = new Padding(0, 0, 12, 0) };
            statusTarget = new ToolStripStatusLabel { IsLink = true, Text = "", AutoToolTip = true, Padding = new Padding(0, 0, 12, 0) };
            statusTarget.Click += delegate { PromptWordTarget(); };
            statusSprint = new ToolStripStatusLabel { IsLink = true, Text = "", AutoToolTip = true, Padding = new Padding(0, 0, 2, 0) };
            statusSprint.Click += delegate { ToggleSprint(); };
            status.Items.AddRange(new ToolStripItem[] { statusPath, statusCounts, statusTarget, statusSprint });
            status.MouseUp += delegate(object sender, MouseEventArgs e)
            {
                ToolStripItem item = status.GetItemAt(e.X, e.Y);
                if (e.Button == MouseButtons.Right && item == statusSprint && sprintMenu != null)
                    sprintMenu.Show(Cursor.Position);
            };

            mainSplit = new SplitContainer
            {
                Dock = DockStyle.Fill,
                FixedPanel = FixedPanel.Panel1,
                SplitterWidth = 5
            };
            sideSplit = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                FixedPanel = FixedPanel.Panel1,
                SplitterWidth = 5
            };

            filesTree = new TreeView
            {
                Dock = DockStyle.Fill,
                HideSelection = false,
                ShowNodeToolTips = true,
                ShowLines = false,
                Indent = 16,
                ItemHeight = 23,
                BorderStyle = BorderStyle.None,
                DrawMode = TreeViewDrawMode.OwnerDrawText
            };
            filesTree.DrawNode += DrawTreeNode;
            filesTree.BeforeExpand += delegate(object sender, TreeViewCancelEventArgs e) { PopulateNode(e.Node); };
            filesTree.DoubleClick += delegate { OpenSelectedFile(); };
            filesTree.NodeMouseClick += delegate(object sender, TreeNodeMouseClickEventArgs e)
            {
                if (e.Button == MouseButtons.Right) filesTree.SelectedNode = e.Node;
            };
            filesTree.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { OpenSelectedFile(); e.Handled = true; }
                else if (e.KeyCode == Keys.F2) { RenameSelectedNode(); e.Handled = true; }
            };

            BuildTagsFilter();
            BuildGlobalSearch();
            BuildBacklinksPanel();

            tocList = new ListBox
            {
                Dock = DockStyle.Fill,
                IntegralHeight = false,
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed
            };
            tocList.DrawItem += DrawTocItem;
            tocList.SelectedIndexChanged += delegate { JumpToSelectedHeading(); };
            tocList.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                int index = tocList.IndexFromPoint(e.Location);
                // Re-clicking the already selected heading jumps again (e.g. after scrolling away).
                if (index >= 0 && index == tocList.SelectedIndex) JumpToHeading(index);
            };

            // Sidebar: Panel1 = files tree with search + tag filter on top
            sideSplit.Panel1.Controls.Add(filesTree);
            sideSplit.Panel1.Controls.Add(tagsFilterPanel);
            sideSplit.Panel1.Controls.Add(globalSearchPanel);
            sideSplit.Panel1.Controls.Add(MakeSectionHeader("Notebooks", 32));
            // Sidebar: Panel2 = TOC + backlinks
            sideSplit.Panel2.Controls.Add(backlinksPanel);
            sideSplit.Panel2.Controls.Add(tocList);
            sideSplit.Panel2.Controls.Add(MakeSectionHeader("Document outline", 32));
            mainSplit.Panel1.Controls.Add(sideSplit);
            mainSplit.Paint += delegate(object sender, PaintEventArgs e) { PaintSplitter(mainSplit, e); };
            sideSplit.Paint += delegate(object sender, PaintEventArgs e) { PaintSplitter(sideSplit, e); };

            tabs = new TabControl();
            tabStrip = new NoteTabStrip(this);

            editorHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(22, 16, 14, 12) };
            BuildTagEditor();
            editorHost.Controls.Add(tagPanel);
            editor = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                AcceptsTab = true,
                WordWrap = settings.WordWrap,
                HideSelection = false,
                DetectUrls = false,
                ScrollBars = RichTextBoxScrollBars.Both,
                ShortcutsEnabled = true
            };
            editor.Font = new Font(settings.FontFamily, settings.FontSize, (FontStyle)settings.FontStyle);
            editor.TextChanged += EditorTextChanged;
            editor.SelectionChanged += delegate
            {
                if (current != null && !loadingEditor)
                {
                    current.SelectionStart = editor.SelectionStart;
                    current.SelectionLength = editor.SelectionLength;
                    sessionDirty = true;
                }
                RestartTimer(statusTimer);
            };
            editor.KeyPress += EditorKeyPress;
            editor.MouseWheel += delegate(object sender, MouseEventArgs e)
            {
                if ((ModifierKeys & Keys.Control) != 0)
                {
                    SetFontSize(editor.Font.Size + (e.Delta > 0 ? 1f : -1f));
                    sessionDirty = true;
                }
            };
            editor.MouseDoubleClick += EditorMouseDoubleClick;
            editorHost.Controls.Add(editor);

            mainSplit.Panel2.Controls.Add(editorHost);
            mainSplit.Panel2.Controls.Add(findPanel);
            mainSplit.Panel2.Controls.Add(tabStrip);
            Controls.Add(mainSplit);
            Controls.Add(status);
            Controls.Add(menu);

            // Min sizes need real bounds; a fresh SplitContainer is 150px wide and throws if both panels cannot fit.
            mainSplit.Panel1MinSize = 180;
            mainSplit.Panel2MinSize = 340;
            sideSplit.Panel1MinSize = 120;
            sideSplit.Panel2MinSize = 120;

            mainSplit.SplitterDistance = Math.Min(settings.SidebarWidth, Math.Max(190, Width - 500));
            sideSplit.SplitterDistance = Math.Min(settings.FilesHeight, Math.Max(130, Height - 360));
            mainSplit.Panel1Collapsed = !settings.ShowSidebar;
        }

        void RestoreDocuments(SessionData session, string[] openFiles)
        {
            if (session != null && session.Tabs.Count > 0)
            {
                foreach (TabState state in session.Tabs) AddDocument(NoteDocument.FromState(state, true), false);
                int active = Math.Max(0, Math.Min(tabs.TabPages.Count - 1, session.ActiveIndex));
                tabs.SelectedIndex = active;
                if (tabs.SelectedTab == null) tabs.SelectedIndex = 0;
            }
            else
            {
                string legacy = Path.Combine(dataDirectory, "note.txt");
                if (File.Exists(legacy))
                {
                    var recovered = NewDocument(File.ReadAllText(legacy));
                    recovered.ScratchTitle = "Recovered gadget note";
                    recovered.Dirty = true;
                    AddDocument(recovered, false);
                }
                else
                {
                    var welcome = NewDocument(
                        "# Win7Note — Getting Started\n\n" +
                        "A lean Windows notepad for novelists: portable Markdown or text files, real folders, zero clutter.\n\n" +
                        "## Document TOC\n" +
                        "Write headings like # Title or ## Section. Click any heading in Document outline to jump straight to it.\n\n" +
                        "## Tabs and recovery\n" +
                        "Ctrl+N opens a scratchpad. Unsaved tabs and layout are restored automatically after closing or restarting.\n\n" +
                        "## Notebooks and links\n" +
                        "The left tree shows real nested folders. Write [[Character Name]] to link story-bible notes and double-click the link to follow or create it. Add #tags in the text or with Ctrl+T.\n\n" +
                        "## Novel tools\n" +
                        "Open the Novel menu for beat-sheet templates (3-Act, Save the Cat, 7-Point, Hero's Journey, Romance, Mystery), character sheets, the 5-pass revision checklist, and one-click backup. Set a word target and run a 10–60 minute sprint from the status bar.\n\n" +
                        "## Editing and privacy\n" +
                        "Ctrl+F finds, Ctrl+H replaces, F7 checks spelling, F9 previews Markdown. Ctrl+Shift+H blurs the screen (or press H when the editor is not focused); press H or Esc to return.\n");
                    welcome.ScratchTitle = "Getting Started";
                    welcome.Dirty = true;
                    AddDocument(welcome, false);
                }
                tabs.SelectedIndex = 0;
            }
            foreach (string file in openFiles ?? new string[0])
            {
                try { if (File.Exists(file)) OpenFile(Path.GetFullPath(file)); } catch { }
            }
            if (tabs.SelectedTab == null && tabs.TabPages.Count > 0) tabs.SelectedIndex = 0;
            LoadCurrentDocument();
        }

        NoteDocument NewDocument(string text)
        {
            return new NoteDocument
            {
                Id = Guid.NewGuid().ToString("N"),
                FilePath = "",
                ScratchTitle = "Untitled " + untitledCounter++,
                Text = text ?? "",
                SavedText = text ?? "",
                Dirty = false
            };
        }

        void AddDocument(NoteDocument document, bool select)
        {
            if (document == null) return;
            if (select) SaveEditorState();
            if (string.IsNullOrEmpty(document.Id)) document.Id = Guid.NewGuid().ToString("N");
            if (document.Tags == null) document.Tags = new List<string>();
            RestoreTagsForDocument(document);
            document.ParseLinks();
            documents.Add(document);
            var page = new TabPage(document.Title) { Tag = document, ToolTipText = document.FilePath };
            tabs.TabPages.Add(page);
            UpdateTabTitle(document);
            if (select)
            {
                tabs.SelectedTab = page;
                LoadCurrentDocument();
            }
        }

        internal void SelectTab(int index)
        {
            if (index < 0 || index >= tabs.TabPages.Count) return;
            SaveEditorState();
            tabs.SelectedIndex = index;
            LoadCurrentDocument();
        }

        internal void NewScratchTab()
        {
            NewScratch("");
        }

        void SaveEditorState()
        {
            if (current == null || loadingEditor) return;
            current.Text = editor.Text;
            current.SelectionStart = editor.SelectionStart;
            current.SelectionLength = editor.SelectionLength;
        }

        void LoadCurrentDocument()
        {
            InvalidateSearchMatches();
            current = tabs.SelectedTab == null ? null : tabs.SelectedTab.Tag as NoteDocument;
            if (pinnedTabItem != null) pinnedTabItem.Checked = IsDocumentPinned(current);
            if (current == null)
            {
                loadingEditor = true;
                editor.Text = "";
                loadingEditor = false;
                if (tagOwner != null) HideTagEditor();
                if (tagPanel != null) tagPanel.Visible = false;
                UpdateBacklinks();
                return;
            }
            loadingEditor = true;
            editor.Text = current.Text ?? "";
            int start = Math.Max(0, Math.Min(editor.TextLength, current.SelectionStart));
            int length = Math.Max(0, Math.Min(editor.TextLength - start, current.SelectionLength));
            editor.Select(start, length);
            loadingEditor = false;
            RefreshToc();
            UpdateTitleAndStatus();
            editor.ScrollToCaret();
            if (tabStrip != null) tabStrip.EnsureSelectedVisible();
            if (tagOwner != null) HideTagEditor();
            UpdateBacklinks();
        }

        void RefreshBacklinksFor(NoteDocument doc)
        {
            if (doc != null) doc.ParseLinks();
            UpdateBacklinks();
        }

        void UpdateBacklinks()
        {
            if (backlinksList == null) return;
            backlinksList.BeginUpdate();
            backlinksList.Items.Clear();
            if (current != null)
            {
                foreach (NoteDocument doc in documents)
                {
                    if (doc == current) continue;
                    if (doc.OutgoingLinks != null)
                    {
                        foreach (var link in doc.OutgoingLinks)
                        {
                            if (string.Equals(link.Target, current.Title, StringComparison.OrdinalIgnoreCase) ||
                                (!string.IsNullOrEmpty(current.FilePath) && string.Equals(link.Target, Path.GetFileNameWithoutExtension(current.FilePath), StringComparison.OrdinalIgnoreCase)))
                            {
                                backlinksList.Items.Add(doc);
                                break;
                            }
                        }
                    }
                }
            }
            backlinksList.EndUpdate();
            if (backlinksPanel != null && backlinksList != null)
            {
                bool none = backlinksList.Items.Count == 0;
                backlinksPanel.Height = none ? 32 : 118;
                backlinksList.Visible = !none;
            }
        }

        void EditorTextChanged(object sender, EventArgs e)
        {
            if (loadingEditor || current == null) return;
            InvalidateSearchMatches();
            current.Text = editor.Text;
            bool dirty;
            if (current.SavedText == null)
            {
                dirty = true;
            }
            else
            {
                dirty = current.Text != current.SavedText;
            }
            if (dirty != current.Dirty)
            {
                current.Dirty = dirty;
                UpdateTabTitle(current);
            }
            sessionDirty = true;
            RestartTimer(tocTimer);
            RestartTimer(statusTimer);
            UpdateTitleAndStatus();
        }

        static void RestartTimer(Timer timer)
        {
            if (timer == null) return;
            timer.Stop();
            timer.Start();
        }

        void UpdateTabTitle(NoteDocument document)
        {
            int index = documents.IndexOf(document);
            if (index < 0 || index >= tabs.TabPages.Count) return;
            tabs.TabPages[index].Text = (document.Dirty ? "* " : "") + document.Title;
            tabs.TabPages[index].ToolTipText = string.IsNullOrEmpty(document.FilePath) ? "Unsaved scratchpad" : document.FilePath;
            if (tabStrip != null) tabStrip.Invalidate();
        }

        internal void CloseDocument(NoteDocument document)
        {
            if (document == null) return;
            if (IsDocumentPinned(document))
            {
                if (statusPath != null) statusPath.Text = "Unpin this tab before closing it.";
                return;
            }
            if (document.Dirty)
            {
                DialogResult answer = MessageBox.Show(this,
                    "Save changes to " + document.Title + " before closing this tab?",
                    "Win7Note", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (answer == DialogResult.Cancel) return;
                if (answer == DialogResult.Yes && !SaveDocument(document, false)) return;
            }
            int index = documents.IndexOf(document);
            if (index < 0) return;
            NoteDocument selectedBefore = current;
            bool wasCurrent = selectedBefore == document;
            documents.RemoveAt(index);
            TabPage page = tabs.TabPages[index];
            tabs.TabPages.RemoveAt(index);
            page.Dispose();
            if (documents.Count == 0) NewScratch("");
            else if (wasCurrent) SelectTab(Math.Min(index, documents.Count - 1));
            else
            {
                int selectedIndex = documents.IndexOf(selectedBefore);
                if (selectedIndex >= 0) tabs.SelectedIndex = selectedIndex;
                if (tabStrip != null) tabStrip.Invalidate();
            }
            UpdateBacklinks();
            sessionDirty = true;
        }

        void CycleTab(int direction)
        {
            if (tabs.TabPages.Count < 2) return;
            int next = (tabs.SelectedIndex + direction + tabs.TabPages.Count) % tabs.TabPages.Count;
            SelectTab(next);
        }

        bool SaveSessionSafely()
        {
            try
            {
                SaveEditorState();
                var data = new SessionData();
                foreach (NoteDocument document in documents) data.Tabs.Add(document.ToState());
                data.ActiveIndex = Math.Max(0, tabs.SelectedIndex);
                Rectangle bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                data.Settings = settings;
                settings.X = bounds.X;
                settings.Y = bounds.Y;
                settings.Width = bounds.Width;
                settings.Height = bounds.Height;
                settings.SidebarWidth = mainSplit.SplitterDistance;
                settings.FilesHeight = sideSplit.SplitterDistance;
                settings.SplitterDistanceMain = mainSplit.SplitterDistance;
                settings.SplitterDistanceSide = sideSplit.SplitterDistance;
                settings.IsMaximized = WindowState == FormWindowState.Maximized;
                settings.FontFamily = editor.Font.FontFamily.Name;
                settings.FontSize = editor.Font.Size;
                settings.FontStyle = (int)editor.Font.Style;
                SessionStore.Save(dataDirectory, data);
                sessionDirty = false;
                return true;
            }
            catch (Exception ex)
            {
                if (statusPath != null) statusPath.Text = "Recovery save failed: " + ex.Message;
                return false;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // The X button hides to the tray, Avro-style; only the tray Exit or Windows shutdown really exits.
            if (!exitRequested && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            if (trayIcon != null)
            {
                trayIcon.Visible = false;
                trayIcon.Dispose();
                trayIcon = null;
            }
            if (floatingBar != null)
            {
                floatingBar.Dispose();
                floatingBar = null;
            }
            if (!SaveSessionSafely())
            {
                // If save fails, show error and cancel the close
                DialogResult result = MessageBox.Show(this,
                    "Failed to save session data. Exit anyway and lose unsaved changes?",
                    "Save Failed", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (result == DialogResult.No)
                {
                    e.Cancel = true;
                    return;
                }
            }
            Program.EmergencySave = null;
            base.OnFormClosing(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (privacyActive && (keyData == Keys.H || keyData == Keys.Escape))
            {
                SetPrivacy(false);
                return true;
            }
            if (keyData == (Keys.Control | Keys.Shift | Keys.H)) { TogglePrivacyBlur(); return true; }
            if (keyData == Keys.H && !(ActiveControl is TextBoxBase)) { TogglePrivacyBlur(); return true; }
            if (keyData == Keys.Escape && findPanel != null && findPanel.Visible)
            {
                findPanel.Visible = false;
                editor.Focus();
                return true;
            }
            if (keyData == (Keys.Control | Keys.Tab)) { CycleTab(1); return true; }
            if (keyData == (Keys.Control | Keys.Shift | Keys.Tab)) { CycleTab(-1); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void BuildTray()
        {
            trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add(Item("&Open Win7Note", Keys.None, delegate { ShowMainWindow(); }));
            trayMenu.Items.Add(Item("&New scratchpad", Keys.None, delegate { ShowNewScratch(); }));
            trayMenu.Items.Add(new ToolStripSeparator());
            startWithWindowsItem = Item("Start with &Windows", Keys.None, delegate { ToggleStartWithWindows(); });
            startWithWindowsItem.Checked = StartupRegistrar.IsEnabled();
            trayMenu.Items.Add(startWithWindowsItem);
            floatingBarItem = Item("&Restore floating bar", Keys.None, delegate { ToggleFloatingBar(); });
            UpdateBarMenuItem();
            trayMenu.Items.Add(floatingBarItem);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add(Item("E&xit", Keys.None, delegate { ExitApplication(); }));
            if (Program.SuppressTray) return;

            trayIcon = new NotifyIcon();
            trayIcon.Icon = CreateNoteIcon();
            trayIcon.Text = "Win7Note";
            trayIcon.ContextMenuStrip = trayMenu;
            trayIcon.DoubleClick += delegate { ToggleMainWindow(); };
            trayIcon.Visible = true;
        }

        void ToggleStartWithWindows()
        {
            try
            {
                if (startWithWindowsItem.Checked)
                {
                    if (!StartupRegistrar.Disable()) throw new IOException("Windows refused to remove the startup entry.");
                }
                else StartupRegistrar.Enable(Application.ExecutablePath, dataDirectory);
                startWithWindowsItem.Checked = !startWithWindowsItem.Checked;
                settings.StartupDecided = true;
                sessionDirty = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not update the Windows startup entry.\n\n" + ex.Message, "Startup", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void UpdateBarMenuItem()
        {
            if (floatingBarItem != null)
                floatingBarItem.Text = settings.ShowBar ? "&Hide floating bar" : "&Restore floating bar";
        }

        void ToggleFloatingBar()
        {
            settings.ShowBar = !settings.ShowBar;
            if (settings.ShowBar) ShowFloatingBar();
            else if (floatingBar != null) floatingBar.Hide();
            UpdateBarMenuItem();
            sessionDirty = true;
        }

        void HideBarToTray()
        {
            settings.ShowBar = false;
            if (floatingBar != null) floatingBar.Hide();
            UpdateBarMenuItem();
            sessionDirty = true;
        }

        void ShowFloatingBar()
        {
            if (floatingBar == null) CreateFloatingBar();
            PositionBar();
            floatingBar.Show();
        }

        void CreateFloatingBar()
        {
            floatingBar = new FloatingBar();
            floatingBar.NewNoteClicked = delegate { ShowNewScratch(); };
            floatingBar.ToggleWindowClicked = delegate { ToggleMainWindow(); };
            floatingBar.MenuRequested = delegate { trayMenu.Show(Cursor.Position); };
            floatingBar.HideBarClicked = delegate { HideBarToTray(); };
            floatingBar.ThemeToggleClicked = delegate { SetTheme(UseDarkTheme() ? "Light" : "Dark"); };
            floatingBar.PositionCommitted = delegate
            {
                settings.BarX = floatingBar.Left;
                settings.BarY = floatingBar.Top;
                sessionDirty = true;
            };
            floatingBar.TopMostToggleClicked = delegate
            {
                settings.BarAlwaysOnTop = !settings.BarAlwaysOnTop;
                floatingBar.SetTopMost(settings.BarAlwaysOnTop);
                sessionDirty = true;
            };
            floatingBar.SetTopMost(settings.BarAlwaysOnTop);
        }

        void PositionBar()
        {
            bool hasSavedPosition = !(settings.BarX == -1 && settings.BarY == -1);
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            if (hasSavedPosition)
                area = Screen.FromPoint(new Point(settings.BarX, settings.BarY)).WorkingArea;
            int x = hasSavedPosition ? settings.BarX : area.X + Math.Max(0, (area.Width - floatingBar.Width) / 2);
            int y = hasSavedPosition ? settings.BarY : area.Top + 8;
            x = Math.Max(area.Left, Math.Min(x, area.Right - floatingBar.Width));
            y = Math.Max(area.Top, Math.Min(y, area.Bottom - floatingBar.Height));
            floatingBar.SetBounds(x, y, floatingBar.Width, floatingBar.Height);
        }

        public void ShowMainWindow()
        {
            suppressShow = false;
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Show();
            Activate();
        }

        void ToggleMainWindow()
        {
            if (Visible) Hide();
            else ShowMainWindow();
        }

        public void ShowNewScratch()
        {
            ShowMainWindow();
            NewScratch("");
        }

        void ExitApplication()
        {
            exitRequested = true;
            Close();
        }

        protected override void SetVisibleCore(bool value)
        {
            if (suppressShow && value)
            {
                value = false;
                if (!IsHandleCreated) CreateHandle();
            }
            base.SetVisibleCore(value);
        }

        static Icon CreateNoteIcon()
        {
            using (var bitmap = new Bitmap(32, 32))
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.FromArgb(255, 246, 188));
                using (var pen = new Pen(Color.FromArgb(146, 94, 0), 2f))
                {
                    graphics.DrawRectangle(pen, 2, 2, 27, 27);
                    graphics.DrawLine(pen, 8, 10, 24, 10);
                    graphics.DrawLine(pen, 8, 16, 24, 16);
                    graphics.DrawLine(pen, 8, 22, 19, 22);
                }
                return Icon.FromHandle(bitmap.GetHicon());
            }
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

        void ExportCurrentAsMarkdown()
        {
            if (current == null) return;
            using (var dialog = new SaveFileDialog())
            {
                dialog.Title = "Export as Markdown";
                dialog.Filter = "Markdown (*.md)|*.md|All files (*.*)|*.*";
                dialog.DefaultExt = "md";
                dialog.FileName = Path.GetFileNameWithoutExtension(current.Title) + ".md";
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    try { SessionStore.WriteAtomic(dialog.FileName, current.Text ?? ""); }
                    catch (Exception ex) { MessageBox.Show(this, ex.Message, "Export", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                }
            }
        }

        void ExportCurrentAsHtml()
        {
            if (current == null) return;
            using (var dialog = new SaveFileDialog())
            {
                dialog.Title = "Export as HTML";
                dialog.Filter = "HTML (*.html)|*.html|All files (*.*)|*.*";
                dialog.DefaultExt = "html";
                dialog.FileName = Path.GetFileNameWithoutExtension(current.Title) + ".html";
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        string html = SafeMarkdown.ToHtml(current.Text ?? "", current.Title);
                        SessionStore.WriteAtomic(dialog.FileName, html);
                    }
                    catch (Exception ex) { MessageBox.Show(this, ex.Message, "Export", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                }
            }
        }

        void ExportAllAsMarkdown()
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Choose folder to export all notes as Markdown";
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        foreach (NoteDocument doc in documents)
                        {
                            string safeTitle = string.Join("_", doc.Title.Split(Path.GetInvalidFileNameChars()));
                            string path = UniquePath(dialog.SelectedPath, safeTitle, ".md");
                            SessionStore.WriteAtomic(path, doc.Text ?? "");
                        }
                        MessageBox.Show(this, "Exported " + documents.Count + " notes to " + dialog.SelectedPath, "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex) { MessageBox.Show(this, ex.Message, "Export", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                }
            }
        }

        void UpdateRecentFilesMenu()
        {
            if (recentFilesMenu == null) return;
            recentFilesMenu.DropDownItems.Clear();
            if (settings.RecentFiles == null) settings.RecentFiles = new List<string>();
            settings.RecentFiles = settings.RecentFiles.FindAll(path => !string.IsNullOrWhiteSpace(path));
            if (settings.RecentFiles.Count == 0)
            {
                recentFilesMenu.DropDownItems.Add("(No recent files)");
                return;
            }
            foreach (string path in settings.RecentFiles)
            {
                string display = path.Length > 60 ? "..." + path.Substring(path.Length - 57) : path;
                var item = new ToolStripMenuItem(display);
                string capturedPath = path;
                item.Click += delegate { OpenFile(capturedPath); };
                recentFilesMenu.DropDownItems.Add(item);
            }
        }

        void AddToRecentFiles(string path)
        {
            if (settings.RecentFiles == null) settings.RecentFiles = new List<string>();
            string fullPath = Path.GetFullPath(path);
            settings.RecentFiles.RemoveAll(p => string.Equals(p, fullPath, StringComparison.OrdinalIgnoreCase));
            settings.RecentFiles.Insert(0, fullPath);
            if (settings.RecentFiles.Count > 15) settings.RecentFiles.RemoveAt(15);
            UpdateRecentFilesMenu();
            sessionDirty = true;
        }

        internal void ReorderTab(int fromIndex, int toIndex)
        {
            if (fromIndex == toIndex || fromIndex < 0 || toIndex < 0) return;
            if (fromIndex >= tabs.TabPages.Count || toIndex >= tabs.TabPages.Count) return;

            var doc = documents[fromIndex];
            var page = tabs.TabPages[fromIndex];
            documents.RemoveAt(fromIndex);
            tabs.TabPages.RemoveAt(fromIndex);
            documents.Insert(toIndex, doc);
            tabs.TabPages.Insert(toIndex, page);
            tabs.SelectedIndex = toIndex;
            SelectTab(toIndex);
            sessionDirty = true;
        }

        void InvalidateSearchMatches()
        {
            searchMatchPositions.Clear();
            currentSearchMatchIndex = -1;
        }

        void HighlightAllMatches(string query, bool matchCase)
        {
            searchMatchPositions.Clear();
            if (string.IsNullOrEmpty(query) || editor.TextLength == 0)
            {
                findStatus.Text = "";
                currentSearchMatchIndex = -1;
                return;
            }
            StringComparison comp = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            int pos = 0;
            while ((pos = editor.Text.IndexOf(query, pos, comp)) >= 0)
            {
                searchMatchPositions.Add(pos);
                pos += query.Length;
            }
            if (searchMatchPositions.Count > 0)
            {
                findStatus.Text = searchMatchPositions.Count + " matches";
            }
            else
            {
                findStatus.Text = "No matches";
            }
        }

        void SelectCurrentMatch()
        {
            if (currentSearchMatchIndex < 0 || currentSearchMatchIndex >= searchMatchPositions.Count) return;
            int pos = searchMatchPositions[currentSearchMatchIndex];
            int len = findBox != null ? findBox.Text.Length : 0;
            editor.Select(pos, len);
            editor.ScrollToCaret();
        }

        void FindNext(bool backwards)
        {
            if (findBox == null || string.IsNullOrEmpty(findBox.Text)) { ShowFind(false); return; }
            string query = findBox.Text;
            bool rebuilt = searchMatchPositions.Count == 0;
            if (rebuilt) HighlightAllMatches(query, matchCaseBox != null && matchCaseBox.Checked);
            if (searchMatchPositions.Count == 0) { findStatus.Text = "Not found"; return; }
            currentSearchMatchIndex = AdvanceMatchIndex(currentSearchMatchIndex, searchMatchPositions.Count, backwards, rebuilt);
            SelectCurrentMatch();
        }

        internal static int AdvanceMatchIndex(int current, int count, bool backwards, bool rebuilt)
        {
            if (count <= 0) return -1;
            if (rebuilt) current = backwards ? 0 : -1;
            return backwards ? (current - 1 + count) % count : (current + 1) % count;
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

        internal void DisposeForTests()
        {
            Program.EmergencySave = null;
            if (sessionTimer != null) { sessionTimer.Stop(); sessionTimer.Dispose(); }
            if (tocTimer != null) { tocTimer.Stop(); tocTimer.Dispose(); }
            if (statusTimer != null) { statusTimer.Stop(); statusTimer.Dispose(); }
            if (sprintTimer != null) { sprintTimer.Stop(); sprintTimer.Dispose(); }
            if (trayIcon != null) { trayIcon.Visible = false; trayIcon.Dispose(); trayIcon = null; }
            if (floatingBar != null) { floatingBar.Dispose(); floatingBar = null; }
            if (privacySnapshot != null) { privacySnapshot.Dispose(); privacySnapshot = null; }
            exitRequested = true;
            base.Dispose(true);
        }

        void ShowAbout()
        {
            MessageBox.Show(this,
                "Win7Note — lean desktop writing gadget and TOC notepad for novelists\n\n" +
                "Version 2.0\n\n" +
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
