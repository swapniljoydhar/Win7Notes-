using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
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
        TreeNode treeHoverNode;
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
        ToolStripStatusLabel statusSaved;
        ToolStripStatusLabel statusNext;
        TextBox tocFilterBox;
        int tocCurrentIndex = -1;
        ContextMenuStrip treeMenu;
        Font themedMenuFont;
        Timer sessionTimer;
        Timer tocTimer;
        Timer statusTimer;
        Timer statusMessageTimer;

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
        SectionHeader backlinksLabel;
        ListBox backlinksList;
        NoteDocument tagOwner;

        ToolStripMenuItem lightThemeItem;
        ToolStripMenuItem darkThemeItem;
        ToolStripMenuItem systemThemeItem;
        ToolStripMenuItem wordWrapItem;
        ToolStripMenuItem countsItem;
        ToolStripMenuItem sidebarItem;
        ToolStripMenuItem alwaysOnTopItem;
        ToolStripMenuItem fadeItem;
        ToolStripMenuItem stickyMenu;
        ToolStripMenuItem autoCorrectItem;
        ToolStripMenuItem startWithWindowsItem;
        ToolStripMenuItem floatingBarItem;
        ToolStripMenuItem zenModeItem;
        ToolStripMenuItem focusModeItem;
        ToolStripMenuItem pinnedTabItem;
        ToolStripMenuItem closeToTrayItem;
        ToolStripMenuItem toolbarItem;
        ToolStripMenuItem typewriterItem;
        ToolStripMenuItem documentViewItem;
        ToolStripMenuItem writerZoneItem;

        ToolStrip toolbar;
        ToolStripButton toolbarZenButton;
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
            // Start-with-Windows is strictly opt-in (tray menu toggle). If it was enabled
            // previously, refresh the stored command in case the exe moved or --data-dir changed.
            if (!Program.SuppressStartupRegistration && StartupRegistrar.IsEnabled())
            {
                try { StartupRegistrar.Enable(Application.ExecutablePath, dataDirectory); } catch { }
            }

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
            statusMessageTimer = new Timer { Interval = 4000 };
            statusMessageTimer.Tick += delegate { statusMessageTimer.Stop(); UpdateTitleAndStatus(); };
            InitRoutines();
            InitStickies();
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
                if (dropped != null) HandleFileDrop(dropped);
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
            if (string.IsNullOrEmpty(settings.FontFamily)) settings.FontFamily = "Georgia";
            if (settings.WordTarget < 0 || settings.WordTarget > 10000000) settings.WordTarget = 50000;
            if (settings.DailyWordGoal < 0 || settings.DailyWordGoal > 100000) settings.DailyWordGoal = 500;
            if (settings.ChapterWordTarget < 0 || settings.ChapterWordTarget > 100000) settings.ChapterWordTarget = 2000;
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
            BuildToolbar();
            status = new StatusStrip { Padding = new Padding(8, 0, 10, 0) };
            statusPath = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft, AutoToolTip = true, Padding = new Padding(2, 0, 8, 0) };
            statusSaved = new ToolStripStatusLabel { AutoToolTip = true, Padding = new Padding(0, 0, 12, 0), Text = "" };
            statusCounts = new ToolStripStatusLabel { AutoToolTip = true, Padding = new Padding(0, 0, 12, 0) };
            statusTarget = new ToolStripStatusLabel { IsLink = true, Text = "", AutoToolTip = true, Padding = new Padding(0, 0, 12, 0) };
            statusTarget.Click += delegate { PromptWordTarget(); };
            statusSprint = new ToolStripStatusLabel { IsLink = true, Text = "", AutoToolTip = true, Padding = new Padding(0, 0, 2, 0) };
            statusSprint.Click += delegate { ToggleSprint(); };
            statusNext = new ToolStripStatusLabel { IsLink = true, Text = "", AutoToolTip = true, Padding = new Padding(0, 0, 12, 0), Visible = false };
            statusNext.Click += delegate { OpenCalendar(); };
            status.Items.AddRange(new ToolStripItem[] { statusPath, statusSaved, statusCounts, statusTarget, statusNext, statusSprint });
            statusPath.Click += delegate { OpenCurrentInExplorer(); };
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
                ItemHeight = 26,
                BorderStyle = BorderStyle.None,
                DrawMode = TreeViewDrawMode.OwnerDrawText
            };
            filesTree.DrawNode += DrawTreeNode;
            filesTree.MouseMove += delegate(object sender, MouseEventArgs e) { SetTreeHoverNode(filesTree.GetNodeAt(e.Location)); };
            filesTree.MouseLeave += delegate { SetTreeHoverNode(null); };
            filesTree.ImageList = TreeIcons.Create();
            filesTree.BeforeExpand += delegate(object sender, TreeViewCancelEventArgs e) { PopulateNode(e.Node); };
            filesTree.AfterExpand += delegate(object sender, TreeViewEventArgs e) { SetTreeNodeImage(e.Node, true); };
            filesTree.AfterCollapse += delegate(object sender, TreeViewEventArgs e) { SetTreeNodeImage(e.Node, false); };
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
                if (index >= 0 && index == tocList.SelectedIndex)
                {
                    TocEntry clicked = tocList.Items[index] as TocEntry;
                    if (clicked != null) { int at = tocEntries.IndexOf(clicked); if (at >= 0) JumpToHeading(at); }
                }
            };

            // Sidebar: Panel1 = files tree with search + tag filter on top
            sideSplit.Panel1.Controls.Add(filesTree);
            sideSplit.Panel1.Controls.Add(tagsFilterPanel);
            sideSplit.Panel1.Controls.Add(globalSearchPanel);
            sideSplit.Panel1.Controls.Add(new SectionHeader(palette) { Text = "Notebooks", Dock = DockStyle.Top });
            // Sidebar: Panel2 = TOC + backlinks
            sideSplit.Panel2.Controls.Add(backlinksPanel);
            sideSplit.Panel2.Controls.Add(tocList);
            var tocFilterPanel = new Panel { Dock = DockStyle.Top, Height = 34, Padding = new Padding(10, 4, 10, 5) };
            tocFilterBox = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Filter headings" };
            tocFilterBox.HandleCreated += delegate { SendMessageText(tocFilterBox.Handle, EM_SETCUEBANNER, (IntPtr)1, "Filter headings…"); };
            tocFilterBox.TextChanged += delegate { RefreshToc(); };
            tocFilterPanel.Controls.Add(UIHelpers.FrameInput(tocFilterBox, palette, new Padding(6, 4, 4, 4)));
            sideSplit.Panel2.Controls.Add(tocFilterPanel);
            sideSplit.Panel2.Controls.Add(new SectionHeader(palette) { Text = "Document outline", Dock = DockStyle.Top });
            mainSplit.Panel1.Controls.Add(sideSplit);
            mainSplit.Paint += delegate(object sender, PaintEventArgs e) { PaintSplitter(mainSplit, e); };
            sideSplit.Paint += delegate(object sender, PaintEventArgs e) { PaintSplitter(sideSplit, e); };

            tabs = new TabControl();
            tabStrip = new NoteTabStrip(this);

            editorHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(22, 16, 14, 12) };
            editorHost.Paint += delegate(object sender, PaintEventArgs e)
            {
                if (palette == null) return;
                using (var brush = new SolidBrush(palette.AccentSoft)) e.Graphics.FillRectangle(brush, 0, 0, 4, editorHost.Height);
                using (var pen = new Pen(palette.Border, 1f)) e.Graphics.DrawLine(pen, 4, 0, 4, editorHost.Height);
            };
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
                TintEditorSelection();
                if (current != null && !loadingEditor)
                {
                    current.SelectionStart = editor.SelectionStart;
                    current.SelectionLength = editor.SelectionLength;
                    sessionDirty = true;
                }
                if (settings.TypewriterMode && !loadingEditor) CenterCaretLine();
                if (!loadingEditor) UpdateTocCurrent();
                RestartTimer(statusTimer);
            };
            editor.KeyPress += EditorKeyPress;
            editor.KeyDown += EditorKeyDown;
            editor.MouseClick += EditorMouseClick;
            editor.MouseMove += EditorMouseMove;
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
            BuildDocumentView();
            editorHost.Controls.Add(documentHost);

            mainSplit.Panel2.Controls.Add(editorHost);
            mainSplit.Panel2.Controls.Add(findPanel);
            mainSplit.Panel2.Controls.Add(tabStrip);
            BuildWriterZone();
            mainSplit.Panel2.Controls.Add(writerZonePanel);
            Controls.Add(mainSplit);
            Controls.Add(status);
            Controls.Add(toolbar);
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

        // Seeded once, as a real file in the notebooks folder, on the very first run.
        const string WelcomeNoteText =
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
            "## Finding things\n" +
            "Ctrl+P quick-opens any note in your notebooks by fuzzy name — type a few letters, Enter opens, a new name creates the note. The toolbar under the menu holds New / Open / Save / Quick Open / Find / Templates / Preview / Zen / Settings. View > Typewriter mode keeps the current line centred while you write.\n\n" +
            "## Outline, document view and schedule\n" +
            "The sidebar outline recognises # headings, underlined titles, and standalone Chapter/Part lines — click any entry (or press Ctrl+J) to jump there, and the entry you are writing under stays highlighted. Press F9 for a rendered document view, like a word processor, with its own clickable outline. Novel > Calendar & routine (Ctrl+Shift+C) keeps your writing appointments — set a time and how early to be reminded, and alarms ring even while Win7Note sits in the tray.\n\n" +
            "Writer's Zone (Novel menu or toolbar) gathers your sprint timer, word target, today's schedule and the novel tools into one panel beside the editor, updating live as you write. The Writing rhythm card credits net words written each day toward a daily goal and streak, and routines can carry a session word goal and sprint length, open (or create) a linked chapter note, and offer Start writing from their alarm. For serialized webnovel work, the Writer's Zone tracks chapter words and averages, its Next chapter button continues your numbering in the folder your chapters already live in, Update chapter index builds a linked Table of Contents, and Novel > Copy for Webnovel puts a body-only rich-text chapter (HTML/RTF/plain in one clipboard, title copied separately) ready to paste into Inkstone. Tick Posted in a chapter's before-posting checklist (then save) to log the release and grow your release streak, and a routine can be set in Inkstone time (GMT+8) so its alarm rings at the matching local time. The Novel planner (Novel menu) opens your binder — parts, chapters and scenes with word counts and posting status — plus a corkboard of chapter cards; snapshots protect a chapter before risky edits and restore with an auto-snapshot safety copy; Export manuscript compiles the serial to Markdown, HTML or plain text. Patreon early-access chapters get their own Posted tick and copy button, with your patron lead (+N chapters) tracked beside the public release streak, and document view can fade every paragraph but the one you're writing. Google Calendar comes along too: export it as .ics (Settings → Import & export → Export, then unzip) and use Import .ics in the calendar to merge every event and recurrence into your local calendar — re-importing updates by event ID instead of duplicating. Draggable sticky notes (Tools → Sticky notes, Ctrl+Alt+S) pin always-on-top reminders anywhere on your desktop, attach to the current chapter, and schedule into the calendar — planner, calendar, snapshots, stickies and export all stay connected through your files. The v2.13 coat of paint brings neutral modern light & dark themes with flat blue accents — menus, tabs, the notebooks tree and stickies all follow the theme. Images belong mid-thought too: paste, drag-drop or Insert image (Ctrl+Shift+I) files the picture under attachments beside your notes, renders it in the reading view (F9), and carries it along in backups, and Ctrl+clicking any link or image reference in the editor opens it.\n\n" +
            "## Editing and privacy\n" +
            "Ctrl+F finds, Ctrl+H replaces, F7 checks spelling, F9 previews Markdown. Ctrl+Shift+H blurs the screen (or press H when the editor is not focused); press H or Esc to return.\n";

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
                    string welcomePath = Path.Combine(settings.NotesFolder, "Getting Started.md");
                    try
                    {
                        if (!File.Exists(welcomePath))
                            SessionStore.WriteAtomic(welcomePath, WelcomeNoteText);
                        OpenFile(welcomePath);
                    }
                    catch
                    {
                        NewScratch("");
                    }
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
            SeedActivityBaseline(document);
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
                backlinksPanel.Height = none ? 28 : 118;
                backlinksList.Visible = !none;
            }
        }

        void EditorTextChanged(object sender, EventArgs e)
        {
            if (loadingEditor || current == null) return;
            InvalidateSearchMatches();
            hoverLinkIndex = -1;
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
            TrackWritingActivity(document);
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
                foreach (NoteDocument document in documents) TrackWritingActivity(document);
                SaveWritingActivityIfDirty();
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
            if (!exitRequested && settings != null && settings.CloseToTray && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                if (!settings.TrayHintShown)
                {
                    settings.TrayHintShown = true;
                    sessionDirty = true;
                    try
                    {
                        if (trayIcon != null)
                            trayIcon.ShowBalloonTip(4000, "Win7Note is still running",
                                "Use the tray icon to open or exit Win7Note. Change this under View > Close button minimizes to tray.",
                                ToolTipIcon.Info);
                    }
                    catch { }
                }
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

        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr hIcon);

        static Icon CreateNoteIcon()
        {
            // Flat accent rounded square with white note lines — matches the .ico asset.
            using (var bitmap = new Bitmap(32, 32))
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = new GraphicsPath())
                {
                    float r = 7f;
                    path.AddArc(1, 1, 2 * r, 2 * r, 180, 90);
                    path.AddArc(30 - 2 * r, 1, 2 * r, 2 * r, 270, 90);
                    path.AddArc(30 - 2 * r, 30 - 2 * r, 2 * r, 2 * r, 0, 90);
                    path.AddArc(1, 30 - 2 * r, 2 * r, 2 * r, 90, 90);
                    path.CloseFigure();
                    using (var brush = new SolidBrush(Color.FromArgb(0, 95, 184)))
                        graphics.FillPath(brush, path);
                }
                using (var pen = new Pen(Color.White, 2f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    graphics.DrawLine(pen, 9, 11, 23, 11);
                    graphics.DrawLine(pen, 9, 16, 23, 16);
                    graphics.DrawLine(pen, 9, 21, 18, 21);
                }
                // Clone into an owned icon and destroy the temporary handle:
                // Icon.FromHandle does not own the HICON it was handed.
                IntPtr handle = bitmap.GetHicon();
                try
                {
                    using (var icon = Icon.FromHandle(handle)) return (Icon)icon.Clone();
                }
                finally { DestroyIcon(handle); }
            }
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

        // The real disposal path (the tests go through it too): stop every timer
        // and release the window-owned native resources that are not part of the
        // control tree — tray icon, context menus, floating bar, sticky windows,
        // cached document fonts, the privacy snapshot and the menu font. Left
        // alone, each would leak handles for the life of the process (and, in
        // the test host, accumulate across window instances).
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Program.EmergencySave = null;
                StopAndDisposeTimer(sessionTimer);
                StopAndDisposeTimer(tocTimer);
                StopAndDisposeTimer(statusTimer);
                StopAndDisposeTimer(statusMessageTimer);
                StopAndDisposeTimer(sprintTimer);
                StopAndDisposeTimer(routineTimer);
                if (activeReminder != null) { activeReminder.Close(); activeReminder = null; }
                // Close fires FormClosed, which removes the form from stickyForms —
                // iterating the live list there would throw. Detach a copy first.
                List<StickyNoteForm> formsToClose = new List<StickyNoteForm>(stickyForms);
                stickyForms.Clear();
                foreach (StickyNoteForm form in formsToClose)
                {
                    try { form.AllowClose = true; form.Close(); form.Dispose(); } catch { }
                }
                DisposeDocumentViewFonts();
                if (trayIcon != null) { trayIcon.Visible = false; trayIcon.Dispose(); trayIcon = null; }
                if (floatingBar != null) { floatingBar.Dispose(); floatingBar = null; }
                if (treeMenu != null) treeMenu.Dispose();
                if (trayMenu != null) trayMenu.Dispose();
                if (sprintMenu != null) sprintMenu.Dispose();
                if (privacySnapshot != null) { privacySnapshot.Dispose(); privacySnapshot = null; }
                if (themedMenuFont != null) { themedMenuFont.Dispose(); themedMenuFont = null; }
                exitRequested = true;
            }
            base.Dispose(disposing);
        }

        internal void DisposeForTests()
        {
            Dispose(true);
        }
    }
}
