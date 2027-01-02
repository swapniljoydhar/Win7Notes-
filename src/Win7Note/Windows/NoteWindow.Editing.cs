using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Win7Note
{
    public sealed partial class NoteWindow
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        static extern IntPtr SendMessage(IntPtr hWnd, int message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")]
        static extern IntPtr SendMessageText(IntPtr hWnd, int message, IntPtr wParam, string lParam);

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        const int EM_GETFIRSTVISIBLELINE = 0x00CE;
        const int EM_LINESCROLL = 0x00B6;
        const int EM_SETCUEBANNER = 0x1501;

        void BuildFindPanel()
        {
            findPanel = new Panel { Dock = DockStyle.Top, Height = 76, Visible = false, Padding = new Padding(10, 5, 10, 5) };
            var findRow = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 32, WrapContents = false, FlowDirection = FlowDirection.LeftToRight };
            replaceRow = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 32, WrapContents = false, FlowDirection = FlowDirection.LeftToRight };
            findBox = new TextBox { Dock = DockStyle.Fill };
            replaceBox = new TextBox { Dock = DockStyle.Fill };
            Control findFrame = UIHelpers.FrameInput(findBox, palette, new Padding(6, 5, 4, 4));
            Control replaceFrame = UIHelpers.FrameInput(replaceBox, palette, new Padding(6, 5, 4, 4));
            findFrame.Size = new Size(262, 27); findFrame.Margin = new Padding(4, 2, 8, 2);
            replaceFrame.Size = new Size(262, 27); replaceFrame.Margin = new Padding(4, 2, 8, 2);
            matchCaseBox = new CheckBox { Text = "Match case", AutoSize = true, Margin = new Padding(8, 6, 8, 2) };
            findStatus = new Label { Text = "", AutoSize = true, Margin = new Padding(8, 6, 4, 2) };

            findRow.Controls.Add(new Label { Text = "Find", AutoSize = true, Margin = new Padding(2, 7, 4, 2) });
            findRow.Controls.Add(findFrame);
            findRow.Controls.Add(FindButton("Next", delegate { FindNext(false); }));
            findRow.Controls.Add(FindButton("Previous", delegate { FindNext(true); }));
            findRow.Controls.Add(matchCaseBox);
            findRow.Controls.Add(findStatus);
            findRow.Controls.Add(FindButton("Close", delegate { findPanel.Visible = false; editor.Focus(); }));

            replaceRow.Controls.Add(new Label { Text = "Replace", AutoSize = true, Margin = new Padding(2, 7, 4, 2) });
            replaceRow.Controls.Add(replaceFrame);
            replaceRow.Controls.Add(FindButton("Replace", delegate { ReplaceCurrent(); }));
            replaceRow.Controls.Add(FindButton("Replace all", delegate { ReplaceAll(); }));

            findPanel.Controls.Add(replaceRow);
            findPanel.Controls.Add(findRow);
            findBox.KeyDown += SearchKeyDown;
            replaceBox.KeyDown += SearchKeyDown;
            findBox.TextChanged += delegate { InvalidateSearchMatches(); };
            matchCaseBox.CheckedChanged += delegate { InvalidateSearchMatches(); };
        }

        void BuildTagEditor()
        {
            tagPanel = new Panel { Dock = DockStyle.Top, Height = 34, Visible = false, Padding = new Padding(0, 0, 0, 6) };
            tagLabel = new Label { Text = "Tags", AutoSize = true, Margin = new Padding(0, 6, 8, 0) };
            tagBox = new TextBox { Dock = DockStyle.Fill };
            tagBox.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.Handled = true; e.SuppressKeyPress = true; ApplyTags(tagBox.Text); }
            };
            tagBox.LostFocus += delegate { ApplyTags(tagBox.Text); };
            var tagLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0), Padding = new Padding(0) };
            tagLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tagLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tagLayout.Controls.Add(tagLabel, 0, 0);
            tagLayout.Controls.Add(UIHelpers.FrameInput(tagBox, palette, new Padding(6, 5, 4, 4)), 1, 0);
            tagPanel.Controls.Add(tagLayout);
        }

        void ApplyTags(string tagText)
        {
            if (tagOwner == null || documents.IndexOf(tagOwner) < 0) return;
            var tags = new List<string>();
            foreach (string t in tagText.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string trimmed = t.Trim();
                if (trimmed.Length > 0) tags.Add(trimmed);
            }
            tagOwner.Tags = tags;
            StoreTagsForDocument(tagOwner);
            UpdateTagDisplay();
            RefreshBacklinksFor(tagOwner);
            if (!string.IsNullOrEmpty(tagsFilter)) RefreshTree();
            sessionDirty = true;
        }

        void UpdateTagDisplay()
        {
            if (tagOwner == null || tagBox == null || tagBox.Focused) return;
            tagBox.Text = tagOwner.Tags != null ? string.Join(", ", tagOwner.Tags) : "";
        }

        void ShowTagEditor()
        {
            if (current == null || tagPanel == null) return;
            tagOwner = current;
            if (tagBox != null)
            {
                tagBox.Text = tagOwner.Tags != null ? string.Join(", ", tagOwner.Tags) : "";
            }
            tagPanel.Visible = true;
            if (tagBox != null) { tagBox.Focus(); tagBox.SelectAll(); }
        }

        void HideTagEditor()
        {
            if (tagOwner != null) ApplyTags(tagBox.Text);
            if (tagPanel != null) tagPanel.Visible = false;
            tagOwner = null;
        }

        Button FindButton(string text, EventHandler action)
        {
            var button = new Button { Text = text, AutoSize = true, Height = 27, Margin = new Padding(3, 2, 3, 2) };
            button.Click += action;
            return button;
        }

        void SearchKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                if (sender == replaceBox) ReplaceCurrent();
                else FindNext(e.Shift);
                e.SuppressKeyPress = true;
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                findPanel.Visible = false;
                editor.Focus();
                e.Handled = true;
            }
        }

        void ShowFind(bool replace)
        {
            replaceRow.Visible = replace;
            findPanel.Height = replace ? 76 : 40;
            findPanel.Visible = true;
            if (string.IsNullOrEmpty(findBox.Text) && editor.SelectionLength > 0 && editor.SelectionLength < 300 && !editor.SelectedText.Contains("\n"))
                findBox.Text = editor.SelectedText;
            findBox.Focus();
            findBox.SelectAll();
        }

        bool SelectionIsMatch()
        {
            if (string.IsNullOrEmpty(findBox.Text) || editor.SelectionLength != findBox.Text.Length) return false;
            return string.Equals(editor.SelectedText, findBox.Text,
                matchCaseBox.Checked ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
        }

        void ReplaceCurrent()
        {
            if (string.IsNullOrEmpty(findBox.Text)) return;
            if (!SelectionIsMatch()) FindNext(false);
            if (!SelectionIsMatch()) return;
            editor.SelectedText = replaceBox.Text;
            string query = findBox.Text;
            bool matchCase = matchCaseBox.Checked;
            int next = TextSearch.FindNext(editor.Text, query, editor.SelectionStart, matchCase, false);
            if (next < 0) next = TextSearch.FindNext(editor.Text, query, 0, matchCase, false);
            if (next < 0)
            {
                InvalidateSearchMatches();
                findStatus.Text = "Not found";
                return;
            }
            HighlightAllMatches(query, matchCase);
            currentSearchMatchIndex = searchMatchPositions.IndexOf(next);
            SelectCurrentMatch();
        }

        void ReplaceAll()
        {
            if (string.IsNullOrEmpty(findBox.Text)) return;
            int count;
            string result = TextSearch.ReplaceAll(editor.Text, findBox.Text, replaceBox.Text, matchCaseBox.Checked, out count);
            if (count == 0) { findStatus.Text = "Not found"; return; }
            int caret = Math.Min(editor.SelectionStart, result.Length);
            editor.Text = result;
            editor.Select(caret, 0);
            findStatus.Text = count + (count == 1 ? " replacement" : " replacements");
        }

        void RefreshToc()
        {
            if (tocList == null || editor == null) return;
            tocEntries = TocParser.Parse(editor.Text);
            if (current != null) current.ParseLinks();
            UpdateBacklinks();
            string filter = tocFilterBox == null ? "" : (tocFilterBox.Text ?? "").Trim();
            tocSync = true;
            tocList.BeginUpdate();
            tocList.Items.Clear();
            int shown = 0;
            foreach (TocEntry entry in tocEntries)
            {
                if (filter.Length == 0 || entry.Title.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    tocList.Items.Add(entry);
                    shown++;
                }
            }
            if (tocEntries.Count == 0) tocList.Items.Add("No headings yet — use # Title or Chapter lines");
            else if (shown == 0) tocList.Items.Add("No headings match \"" + filter + "\"");
            tocList.EndUpdate();
            tocSync = false;
            tocCurrentIndex = CurrentHeadingIndex(editor.SelectionStart);
            tocList.Invalidate();
        }

        void JumpToSelectedHeading()
        {
            if (tocSync || tocList.SelectedIndex < 0) return;
            TocEntry entry = tocList.SelectedItem as TocEntry;
            if (entry == null) return;
            int index = tocEntries.IndexOf(entry);
            if (index >= 0) JumpToHeading(index);
        }

        internal int TocCount { get { return tocEntries == null ? 0 : tocEntries.Count; } }

        // Jumps the caret to the heading and scrolls it near the top of the editor.
        // Called from TOC clicks, keyboard navigation and the stress test.
        internal bool JumpToHeading(int index)
        {
            if (editor == null || index < 0 || index >= tocEntries.Count) return false;
            TocEntry entry = tocEntries[index];
            if (entry.Start < 0 || entry.Start + entry.Length > editor.TextLength) return false;
            editor.Focus();
            int line = editor.GetLineFromCharIndex(entry.Start);
            editor.Select(entry.Start, entry.Length);
            int currentFirst = (int)SendMessage(editor.Handle, EM_GETFIRSTVISIBLELINE, IntPtr.Zero, IntPtr.Zero);
            int targetFirst = Math.Max(0, line - 2);
            SendMessage(editor.Handle, EM_LINESCROLL, IntPtr.Zero, (IntPtr)(targetFirst - currentFirst));
            return editor.SelectionStart == entry.Start;
        }

        void DrawTocItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= tocList.Items.Count || palette == null) return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (var brush = new SolidBrush(selected ? palette.Selected : palette.Editor)) e.Graphics.FillRectangle(brush, e.Bounds);
            TocEntry entry = tocList.Items[e.Index] as TocEntry;
            string text = entry != null ? entry.Title : tocList.Items[e.Index].ToString();
            int level = entry == null ? 1 : Math.Max(1, entry.Level);
            int indent = 10 + (level - 1) * 11;
            bool isCurrent = entry != null && tocCurrentIndex >= 0 && tocCurrentIndex < tocEntries.Count && object.ReferenceEquals(entry, tocEntries[tocCurrentIndex]);
            TextRenderer.DrawText(e.Graphics, text, isCurrent ? TocBoldFont() : tocList.Font,
                new Rectangle(e.Bounds.X + indent, e.Bounds.Y, Math.Max(0, e.Bounds.Width - indent - 8), e.Bounds.Height),
                palette.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (selected || isCurrent)
            {
                using (var pen = new Pen(palette.Accent, 2f))
                    e.Graphics.DrawLine(pen, e.Bounds.Left + 1, e.Bounds.Top + 5, e.Bounds.Left + 1, e.Bounds.Bottom - 6);
            }
        }

        void SetTreeHoverNode(TreeNode node)
        {
            if (node == treeHoverNode) return;
            TreeNode old = treeHoverNode;
            treeHoverNode = node;
            if (old != null && old.Bounds.Width > 0) filesTree.Invalidate(Rectangle.Inflate(old.Bounds, 2, 2));
            if (node != null && node.Bounds.Width > 0) filesTree.Invalidate(Rectangle.Inflate(node.Bounds, 2, 2));
        }

        // RichTextBox has no "default selection colour" API: the back colour only
        // sticks when set on a live selection, so tint it as selections are made.
        void TintEditorSelection()
        {
            if (loadingEditor || palette == null) return;
            if (editor.SelectionLength > 0 && editor.SelectionBackColor != palette.AccentSoft)
                editor.SelectionBackColor = palette.AccentSoft;
        }

        static GraphicsPath RoundedRow(Rectangle bounds)
        {
            var path = new GraphicsPath();
            float d = 10f;
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        void DrawTreeNode(object sender, DrawTreeNodeEventArgs e)
        {
            if (palette == null || e.Node == null) return;
            bool selected = (e.State & TreeNodeStates.Selected) != 0 || e.Node == filesTree.SelectedNode;
            Rectangle text = e.Bounds;
            if (text.Width <= 0 || text.Height <= 0) return;
            bool hovered = !selected && e.Node == treeHoverNode;
            int left = Math.Max(2, text.Left - 5);
            Rectangle row = new Rectangle(left, text.Top + 1, Math.Max(0, filesTree.ClientSize.Width - left - 4), Math.Max(1, text.Height - 2));
            if (selected || hovered)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = RoundedRow(row))
                using (var brush = new SolidBrush(selected ? palette.Selected : palette.Hover))
                    e.Graphics.FillPath(brush, path);
            }
            // OwnerDrawText skips the node's image, so draw the tree icon ourselves and indent the text past it.
            int textX = text.Left;
            if (filesTree.ImageList != null && e.Node.ImageIndex >= 0 && e.Node.ImageIndex < filesTree.ImageList.Images.Count)
            {
                Image icon = filesTree.ImageList.Images[e.Node.ImageIndex];
                if (icon != null)
                {
                    e.Graphics.DrawImage(icon, new Rectangle(text.Left, text.Top + Math.Max(0, (text.Height - icon.Height) / 2), icon.Width, icon.Height));
                    textX = text.Left + icon.Width + 3;
                }
            }
            TextRenderer.DrawText(e.Graphics, e.Node.Text, filesTree.Font,
                new Rectangle(textX, text.Top, Math.Max(0, row.Right - textX - 4), text.Height),
                palette.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        void UpdateSavedIndicator()
        {
            if (statusSaved == null) return;
            if (current == null) { statusSaved.Text = ""; return; }
            if (current.Dirty)
            {
                statusSaved.Text = "● Unsaved";
                if (palette != null) statusSaved.ForeColor = palette.Fault;
            }
            else if (!string.IsNullOrEmpty(current.FilePath))
            {
                statusSaved.Text = current.LastSavedUtc == DateTime.MinValue
                    ? "Saved"
                    : "Saved " + current.LastSavedUtc.ToString("HH:mm");
                if (palette != null) statusSaved.ForeColor = palette.Muted;
            }
            else statusSaved.Text = "";
        }

        // Transient status-bar message: shows for a few seconds, then the normal
        // path/saved readout returns (instead of being overwritten by the next keystroke).
        void ShowStatusMessage(string message)
        {
            if (statusPath == null) return;
            statusPath.Text = message;
            if (statusMessageTimer != null) { statusMessageTimer.Stop(); statusMessageTimer.Start(); }
        }

        void CenterCaretLine()
        {
            if (editor == null || !editor.Focused) return;
            int line = editor.GetLineFromCharIndex(editor.SelectionStart);
            int first = (int)SendMessage(editor.Handle, EM_GETFIRSTVISIBLELINE, IntPtr.Zero, IntPtr.Zero);
            int visible = Math.Max(1, editor.ClientSize.Height / Math.Max(1, editor.Font.Height));
            int target = Math.Max(0, line - visible / 2);
            int delta = target - first;
            if (delta != 0) SendMessage(editor.Handle, EM_LINESCROLL, IntPtr.Zero, (IntPtr)delta);
        }

        void UpdateTitleAndStatus()
        {
            if (current == null)
            {
                Text = "Win7Note";
                statusPath.Text = "";
                statusPath.ToolTipText = "";
            }
            else
            {
                Text = (current.Dirty ? "*" : "") + current.Title + " - Win7Note";
                if (string.IsNullOrEmpty(current.FilePath))
                {
                    statusPath.Text = "Scratchpad — automatic recovery on";
                    statusPath.ToolTipText = "This tab is not saved to a file yet; it is restored on restart.";
                }
                else
                {
                    string full = Path.GetFullPath(current.FilePath);
                    string root = PathSafety.NormalizeRoot(settings.NotesFolder);
                    if (root.Length > 0 && PathSafety.IsWithin(root, full, false))
                    {
                        string relative = full.Substring(root.Length).TrimStart('\\', '/').Replace("\\", " / ");
                        statusPath.Text = "Notebooks / " + relative;
                    }
                    else
                    {
                        statusPath.Text = full;
                    }
                    statusPath.ToolTipText = full;
                }
            }
            UpdateStatus();
        }

        void SyncBarState()
        {
            if (floatingBar == null || !floatingBar.Visible) return;
            NoteDocument doc = CurrentDocument;
            floatingBar.SetState(doc == null ? "Win7Note" : doc.Title, doc != null && doc.Dirty, doc == null ? "" : doc.WordCount.ToString("N0") + " words");
        }

        void UpdateStatus()
        {
            if (statusCounts == null || editor == null) return;
            SyncBarState();
            UpdateTargetStatus();
            UpdateSavedIndicator();
            if (statusNext != null)
            {
                string nextText = UpdateNextRoutineStatus(false);
                statusNext.Text = nextText;
                statusNext.Visible = nextText.Length > 0;
            }
            statusCounts.Visible = settings.ShowCounts;
            if (!settings.ShowCounts) return;
            int selStart = editor.SelectionStart;
            int line = editor.GetLineFromCharIndex(selStart) + 1;
            int lineStart = editor.GetFirstCharIndexFromLine(line - 1);
            if (lineStart < 0) lineStart = 0;
            int words = current == null ? WordCounter.Count(editor.Text) : current.WordCount;
            string counts = "Ln " + line + ", Col " + (selStart - lineStart + 1) + "  ·  " + editor.TextLength.ToString("N0") + " chars  ·  " +
                editor.SelectionLength.ToString("N0") + " selected";
            // When a word target is active the accent target readout already leads with the word count.
            if (settings == null || settings.WordTarget <= 0) counts += "  ·  " + words.ToString("N0") + " words";
            statusCounts.Text = counts;
        }

        void ChooseFont()
        {
            using (var dialog = new FontDialog())
            {
                dialog.Font = editor.Font;
                dialog.FontMustExist = true;
                dialog.ShowEffects = false;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    Font old = editor.Font;
                    editor.Font = dialog.Font;
                    old.Dispose();
                    sessionDirty = true;
                }
            }
        }

        void AdjustFont(float delta) { SetFontSize(editor.Font.Size + delta); }

        void SetFontSize(float size)
        {
            size = Math.Max(6f, Math.Min(72f, size));
            Font old = editor.Font;
            editor.Font = new Font(old.FontFamily, size, old.Style);
            old.Dispose();
            sessionDirty = true;
        }

        void SetTheme(string theme)
        {
            settings.Theme = theme;
            ApplyTheme();
            sessionDirty = true;
        }

        bool UseDarkTheme()
        {
            if (settings.Theme == "Dark") return true;
            if (settings.Theme == "Light") return false;
            try
            {
                object value = Microsoft.Win32.Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
                return value != null && Convert.ToInt32(value) == 0;
            }
            catch { return false; }
        }

        // Creates the palette early so UI building methods can use it for themed controls.
        void InitializePalette()
        {
            palette = NotePalette.Create(UseDarkTheme());
        }

        // Applies the palette to all created controls. Must be called after BuildLayout().
        void ApplyTheme()
        {
            BackColor = palette.Window;
            ForeColor = palette.Text;
            mainSplit.BackColor = palette.Panel;
            sideSplit.BackColor = palette.Panel;
            mainSplit.Panel1.BackColor = palette.Panel;
            mainSplit.Panel2.BackColor = palette.Editor;
            sideSplit.Panel1.BackColor = palette.Panel;
            sideSplit.Panel2.BackColor = palette.Panel;
            editorHost.BackColor = palette.Editor;
            editor.BackColor = palette.Editor;
            editor.ForeColor = palette.Text;
            filesTree.BackColor = palette.Editor;
            filesTree.ForeColor = palette.Text;
            filesTree.LineColor = palette.Border;
            tocList.BackColor = palette.Editor;
            tocList.ForeColor = palette.Text;
            tocList.ItemHeight = TextRenderer.MeasureText("Ag", Font).Height + 8;
            mainSplit.Invalidate();
            sideSplit.Invalidate();
            tabs.BackColor = palette.Panel;
            tabs.ForeColor = palette.Text;
            menu.BackColor = palette.Panel;
            menu.ForeColor = palette.Text;
            menu.Renderer = ModernMenuRenderer.Create(palette);
            menu.Font = ThemedMenuFont();
            status.BackColor = palette.Panel;
            status.ForeColor = palette.Text;
            status.SizingGrip = false;
            status.Renderer = ModernMenuRenderer.Create(palette);
            if (tabStrip != null) tabStrip.Palette = palette;
            treeMenu.BackColor = palette.Panel;
            treeMenu.ForeColor = palette.Text;
            treeMenu.Renderer = ModernMenuRenderer.Create(palette);
            treeMenu.Font = ThemedMenuFont();
            StyleMenuItems(menu.Items);
            StyleMenuItems(treeMenu.Items);
            palette.StyleControls(findPanel);
            findStatus.ForeColor = palette.Accent;
            StyleSidebarLabels(sideSplit.Panel1.Controls);
            StyleSidebarLabels(sideSplit.Panel2.Controls);
            if (tagPanel != null) palette.StyleControls(tagPanel);
            if (tagsFilterPanel != null) palette.StyleControls(tagsFilterPanel);
            if (globalSearchPanel != null) palette.StyleControls(globalSearchPanel);
            if (backlinksPanel != null)
            {
                palette.StyleControls(backlinksPanel);
                backlinksPanel.BackColor = palette.Editor;
            }
            if (backlinksList != null) { backlinksList.BackColor = palette.Editor; backlinksList.ForeColor = palette.Text; }
            if (backlinksLabel != null) backlinksLabel.ApplyPalette(palette);
            if (docView != null) { docView.BackColor = palette.Editor; docView.ForeColor = palette.Text; }
            if (docOutline != null) { docOutline.BackColor = palette.Editor; docOutline.ForeColor = palette.Text; docOutline.Invalidate(); }
            if (tocFilterBox != null) { tocFilterBox.BackColor = palette.Editor; tocFilterBox.ForeColor = palette.Text; }
            if (statusNext != null) statusNext.ForeColor = palette.Muted;
            if (documentViewOn) RenderDocumentView();
            ApplyPaletteToStickies();
            if (writerZonePanel != null) BuildWriterZoneContent();
            if (tagsFilterBox != null) { tagsFilterBox.BackColor = palette.Editor; tagsFilterBox.ForeColor = palette.Text; }
            if (globalSearchBox != null) { globalSearchBox.BackColor = palette.Editor; globalSearchBox.ForeColor = palette.Text; }
            if (tagBox != null) { tagBox.BackColor = palette.Editor; tagBox.ForeColor = palette.Text; }
            if (statusPath != null) statusPath.ForeColor = palette.Muted;
            if (statusCounts != null) statusCounts.ForeColor = palette.Muted;
            if (statusTarget != null) { statusTarget.LinkColor = palette.Accent; statusTarget.ActiveLinkColor = palette.Accent; }
            if (statusSprint != null) { statusSprint.ActiveLinkColor = palette.Accent; }
            UpdateSprintLabel();
            if (privacyOverlay != null) privacyOverlay.BackColor = palette.Panel;
            if (privacyMessage != null) privacyMessage.ForeColor = palette.Text;
            StyleSprintMenu();
            lightThemeItem.Checked = settings.Theme == "Light";
            darkThemeItem.Checked = settings.Theme == "Dark";
            systemThemeItem.Checked = settings.Theme == "System";
            wordWrapItem.Checked = settings.WordWrap;
            countsItem.Checked = settings.ShowCounts;
            TopMost = settings.AlwaysOnTop;
            if (alwaysOnTopItem != null) alwaysOnTopItem.Checked = settings.AlwaysOnTop;
            if (closeToTrayItem != null) closeToTrayItem.Checked = settings.CloseToTray;
            sidebarItem.Checked = settings.ShowSidebar;
            autoCorrectItem.Checked = settings.AutoCorrect;
            if (toolbarItem != null) toolbarItem.Checked = settings.ShowToolbar;
            if (typewriterItem != null) typewriterItem.Checked = settings.TypewriterMode;
            if (toolbar != null)
            {
                toolbar.Renderer = ModernMenuRenderer.Create(palette);
                toolbar.Font = ThemedMenuFont();
                toolbar.Visible = settings.ShowToolbar && !settings.ZenMode;
                StyleMenuItems(toolbar.Items);
            }
            if (toolbarZenButton != null) toolbarZenButton.Checked = settings.ZenMode;
            editor.WordWrap = settings.WordWrap;
            if (trayMenu != null)
            {
                trayMenu.Renderer = ModernMenuRenderer.Create(palette);
                trayMenu.Font = ThemedMenuFont();
                StyleMenuItems(trayMenu.Items);
            }
            if (floatingBar != null) floatingBar.ApplyPalette(palette);
            SyncBarState();
            ApplyTitleBarTheme();
            Invalidate(true);
        }

        void StyleSidebarLabels(Control.ControlCollection controls)
        {
            foreach (Control control in controls)
                if (control is Label)
                {
                    control.BackColor = palette.Panel;
                    control.ForeColor = palette.Muted;
                }
        }

        // One menu font per window lifetime: assigned to this window's strips
        // only and disposed in Dispose. Never shared across windows or menus
        // that are created/disposed on demand (see ModernMenuRenderer).
        Font ThemedMenuFont()
        {
            if (themedMenuFont == null) themedMenuFont = new Font("Segoe UI", 9.5f);
            return themedMenuFont;
        }

        static void StopAndDisposeTimer(Timer timer)
        {
            if (timer == null) return;
            timer.Stop();
            timer.Dispose();
        }

        void StyleMenuItems(ToolStripItemCollection items)
        {
            StyleMenuItems(items, 0);
        }

        void StyleMenuItems(ToolStripItemCollection items, int depth)
        {
            foreach (ToolStripItem item in items)
            {
                item.BackColor = palette.Panel;
                item.ForeColor = palette.Text;
                // Roomier hit targets: a touch more air on the menu strip, more in dropdowns.
                item.Padding = depth == 0 ? new Padding(7, 3, 7, 3) : new Padding(10, 4, 10, 4);
                ToolStripDropDownItem dropDown = item as ToolStripDropDownItem;
                if (dropDown != null && dropDown.DropDownItems.Count > 0) StyleMenuItems(dropDown.DropDownItems, depth + 1);
            }
        }

        void ApplyTitleBarTheme()
        {
            if (!IsHandleCreated || palette == null) return;
            try
            {
                int dark = palette.Dark ? 1 : 0;
                if (DwmSetWindowAttribute(Handle, 20, ref dark, Marshal.SizeOf(dark)) != 0)
                    DwmSetWindowAttribute(Handle, 19, ref dark, Marshal.SizeOf(dark));
            }
            catch { }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyTitleBarTheme();
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x001A && settings != null && settings.Theme == "System" && !themeRefreshPending && IsHandleCreated)
            {
                themeRefreshPending = true;
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        themeRefreshPending = false;
                        if (!IsDisposed) ApplyTheme();
                    });
                }
                catch { themeRefreshPending = false; }
            }
        }

        void CheckSpelling()
        {
            SaveEditorState();
            int offset = editor.SelectionLength > 0 ? editor.SelectionStart : 0;
            string text = editor.SelectionLength > 0 ? editor.SelectedText : editor.Text;
            if (string.IsNullOrWhiteSpace(text)) return;
            Cursor previous = Cursor;
            try
            {
                Cursor = Cursors.WaitCursor;
                var issues = NativeSpellChecker.Check(text);
                foreach (SpellingIssue issue in issues) issue.Start += offset;
                Cursor = previous;
                if (issues.Count == 0)
                {
                    MessageBox.Show(this, "No spelling issues found.", "Spelling", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                using (var dialog = new SpellCheckDialog(editor, issues, palette)) dialog.ShowDialog(this);
                editor.Focus();
            }
            catch (Exception ex)
            {
                Cursor = previous;
                MessageBox.Show(this, "Windows spellcheck is unavailable for this text or language.\n\n" + ex.Message,
                    "Spelling", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        void EditorKeyPress(object sender, KeyPressEventArgs e)
        {
            if (!settings.AutoCorrect || loadingEditor || editor.SelectionLength != 0) return;
            if (" \t\r.,;:!?".IndexOf(e.KeyChar) < 0) return;
            int end = editor.SelectionStart;
            string text = editor.Text;
            int start = end;
            while (start > 0 && (char.IsLetter(text[start - 1]) || text[start - 1] == '\'')) start--;
            if (start == end) return;
            string correction = AutoCorrector.Correct(text.Substring(start, end - start));
            if (string.IsNullOrEmpty(correction)) return;
            editor.Select(start, end - start);
            editor.SelectedText = correction;
            editor.Select(start + correction.Length, 0);
        }

        void EditorMouseDoubleClick(object sender, MouseEventArgs e)
        {
            int charIndex = editor.GetCharIndexFromPosition(e.Location);
            if (charIndex < 0) return;
            string text = editor.Text;
            foreach (Match m in WikiLinks.Pattern.Matches(text))
            {
                if (charIndex >= m.Index && charIndex < m.Index + m.Length)
                {
                    FollowWikiLink(m.Groups[1].Value);
                    return;
                }
            }
        }

        // Resolves [[Target]] in this order: open tabs, notes on disk under the notebooks
        // folder (including nested folders), then creates a new note with a sanitized file name.
        void FollowWikiLink(string rawTarget)
        {
            string target = WikiLinks.NormalizeTarget(rawTarget);
            if (target.Length == 0) return;
            NoteDocument targetDoc = FindOpenDocumentByTitle(target);
            if (targetDoc != null)
            {
                SelectTab(documents.IndexOf(targetDoc));
                return;
            }
            string root = PathSafety.NormalizeRoot(settings.NotesFolder);
            string onDisk = WikiLinks.ResolveOnDisk(root, target);
            if (!string.IsNullOrEmpty(onDisk) && PathSafety.IsWithin(root, onDisk, false))
            {
                OpenFile(onDisk);
                return;
            }
            if (!WikiLinks.IsSafeTitle(target))
            {
                ShowStatusMessage("Cannot create note: \"" + target + "\" is not a valid note name.");
                return;
            }
            try
            {
                Directory.CreateDirectory(root);
                string path = UniquePath(root, target, ".md");
                if (!PathSafety.IsWithin(root, path, false)) return;
                SessionStore.WriteAtomic(path, "# " + target + "\n\n");
                RefreshTree();
                OpenFile(path);
            }
            catch (Exception ex)
            {
                ShowStatusMessage("Could not create note: " + ex.Message);
            }
        }

        internal NoteDocument FindOpenDocumentByTitle(string target)
        {
            string normalized = WikiLinks.NormalizeTarget(target);
            if (normalized.Length == 0) return null;
            foreach (NoteDocument d in documents)
            {
                if (string.Equals(d.ScratchTitle, normalized, StringComparison.OrdinalIgnoreCase)) return d;
                if (!string.IsNullOrEmpty(d.FilePath))
                {
                    string name = Path.GetFileName(d.FilePath);
                    string withoutExtension = Path.GetFileNameWithoutExtension(d.FilePath);
                    if (string.Equals(name, normalized, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(withoutExtension, normalized, StringComparison.OrdinalIgnoreCase)) return d;
                }
            }
            return null;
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
    }
}

