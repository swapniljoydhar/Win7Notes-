using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Win7Note
{
    public sealed partial class NoteWindow
    {
        sealed class NodeInfo
        {
            public string Path;
            public bool Directory;
            public bool Root;

            public NodeInfo(string path, bool directory, bool root)
            {
                Path = path;
                Directory = directory;
                Root = root;
            }
        }

        void NewScratch(string text)
        {
            NoteDocument document = NewDocument(text);
            document.SavedText = "";
            document.Dirty = !string.IsNullOrEmpty(text);
            AddDocument(document, true);
            sessionDirty = true;
            editor.Focus();
        }

        void OpenFilesDialog()
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = "Open notes";
                dialog.Filter = "Notes (*.md;*.txt;*.markdown)|*.md;*.txt;*.markdown|All files (*.*)|*.*";
                dialog.Multiselect = true;
                dialog.InitialDirectory = settings.NotesFolder;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    foreach (string path in dialog.FileNames) OpenFile(path);
            }
        }

        void OpenDroppedFiles(string[] paths)
        {
            if (paths == null) return;
            foreach (string path in paths)
            {
                try
                {
                if (Directory.Exists(path))
                {
                    foreach (string file in Directory.GetFiles(path, "*.md")) OpenFile(file);
                    foreach (string file in Directory.GetFiles(path, "*.markdown")) OpenFile(file);
                    foreach (string file in Directory.GetFiles(path, "*.txt")) OpenFile(file);
                }
                else OpenFile(path);
                }
                catch { }
            }
        }

        void OpenFile(string path)
        {
            try
            {
                path = Path.GetFullPath(path);
                foreach (NoteDocument existing in documents)
                {
                    if (string.Equals(existing.FilePath, path, StringComparison.OrdinalIgnoreCase))
                    {
                        SelectTab(documents.IndexOf(existing));
                        AddToRecentFiles(path);
                        return;
                    }
                }
                if (new FileInfo(path).Length > 32 * 1024 * 1024)
                {
                    MessageBox.Show(this, "That file is larger than 32 MB \u2014 too big to open as a note safely.", "Open", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                string text = File.ReadAllText(path);
                var document = new NoteDocument
                {
                    Id = Guid.NewGuid().ToString("N"),
                    FilePath = path,
                    ScratchTitle = "",
                    Text = text,
                    SavedText = text,
                    Dirty = false
                };
                AddDocument(document, true);
                AddToRecentFiles(path);
                sessionDirty = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not open the note.\n\n" + ex.Message, "Open", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // Entry point for files handed over by a second instance (named pipe in Program.cs).
        internal void OpenFileFromCommandLine(string path)
        {
            try { if (!string.IsNullOrEmpty(path) && File.Exists(path)) OpenFile(path); } catch { }
        }

        bool SaveDocument(NoteDocument document, bool saveAs)
        {
            if (document == null) return false;
            if (current == document) SaveEditorState();
            string path = document.FilePath;
            if (saveAs || string.IsNullOrEmpty(path))
            {
                using (var dialog = new SaveFileDialog())
                {
                    dialog.Title = "Save note";
                    dialog.Filter = "Markdown note (*.md)|*.md|Text file (*.txt)|*.txt|All files (*.*)|*.*";
                    dialog.DefaultExt = "md";
                    dialog.AddExtension = true;
                    dialog.OverwritePrompt = true;
                    dialog.FileName = string.IsNullOrEmpty(path) ? document.Title + ".md" : Path.GetFileName(path);
                    try { dialog.InitialDirectory = string.IsNullOrEmpty(path) ? settings.NotesFolder : Path.GetDirectoryName(path); } catch { }
                    if (dialog.ShowDialog(this) != DialogResult.OK) return false;
                    path = dialog.FileName;
                }
            }
            try
            {
                foreach (NoteDocument other in documents)
                {
                    if (other != document && !string.IsNullOrEmpty(other.FilePath) &&
                        string.Equals(Path.GetFullPath(other.FilePath), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
                    {
                        MessageBox.Show(this, "That file is already open in another tab. Close that tab first or choose a different filename.",
                            "Save As", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return false;
                    }
                }
                SessionStore.WriteAtomic(path, document.Text ?? "");
                document.FilePath = path;
                document.ScratchTitle = "";
                document.SavedText = document.Text ?? "";
                document.Dirty = false;
                document.LastSavedUtc = DateTime.Now;
                zoneStatsAt = DateTime.MinValue;
                zoneProjectCacheAt = DateTime.MinValue;
                UpdateTabTitle(document);
                if (IsUnderNotesRoot(path)) RefreshTree();
                sessionDirty = true;
                StoreTagsForDocument(document);
                AddToRecentFiles(path);
                UpdateBacklinks();
                UpdateTitleAndStatus();
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not save the note. Your tab and recovery session are still intact.\n\n" + ex.Message,
                    "Save", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        void SaveAllDocuments()
        {
            foreach (NoteDocument document in new List<NoteDocument>(documents))
                if (!SaveDocument(document, false)) break;
        }

        void ChooseNotesFolder()
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Choose the real folder that contains your notebooks and notes.";
                dialog.SelectedPath = settings.NotesFolder;
                dialog.ShowNewFolderButton = true;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    settings.NotesFolder = dialog.SelectedPath;
                    RefreshTree();
                    sessionDirty = true;
                }
            }
        }

        void BuildTreeContextMenu()
        {
            treeMenu = new ContextMenuStrip();
            treeMenu.Items.Add(Item("New note here", Keys.None, delegate { NewNoteInSelectedFolder(); }));
            treeMenu.Items.Add(Item("New folder", Keys.None, delegate { NewFolderInSelectedFolder(); }));
            treeMenu.Items.Add(new ToolStripSeparator());
            treeMenu.Items.Add(Item("Rename", Keys.None, delegate { RenameSelectedNode(); }));
            treeMenu.Items.Add(Item("Delete (to Recycle Bin)", Keys.None, delegate { DeleteSelectedNode(); }));
            treeMenu.Items.Add(new ToolStripSeparator());
            treeMenu.Items.Add(Item("Open in Explorer", Keys.None, delegate { OpenSelectedInExplorer(); }));
            treeMenu.Items.Add(Item("Refresh", Keys.None, delegate { RefreshTree(); }));
            filesTree.ContextMenuStrip = treeMenu;
            RefreshTree();
        }

        void BuildTagsFilter()
        {
            tagsFilterPanel = new Panel { Dock = DockStyle.Top, Height = 34, Padding = new Padding(10, 2, 10, 3) };
            tagsFilterLabel = new Label { Text = "Tag", AutoSize = true, Margin = new Padding(0, 6, 8, 0), AccessibleName = "Filter notes by tag" };
            tagsFilterBox = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Tag filter" };
            tagsFilterBox.HandleCreated += delegate { SendMessageText(tagsFilterBox.Handle, EM_SETCUEBANNER, (IntPtr)1, "Filter by #tag"); };
            tagsFilterBox.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.Handled = true; e.SuppressKeyPress = true; ApplyTagsFilter(tagsFilterBox.Text); }
            };
            var tagsLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0), Padding = new Padding(0) };
            tagsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tagsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tagsLayout.Controls.Add(tagsFilterLabel, 0, 0);
            tagsLayout.Controls.Add(UIHelpers.FrameInput(tagsFilterBox, palette, new Padding(6, 5, 4, 4)), 1, 0);
            tagsFilterPanel.Controls.Add(tagsLayout);
        }

        void ApplyTagsFilter(string filterText)
        {
            if (filesTree == null) return;
            tagsFilter = string.IsNullOrWhiteSpace(filterText) ? null : filterText.Trim().TrimStart('#').ToLowerInvariant();
            RefreshTree();
        }

        bool MatchesTagsFilter(string path)
        {
            if (string.IsNullOrEmpty(tagsFilter)) return true;
            return TagParser.Matches(TagsForPath(path), tagsFilter);
        }

        TaggedFileState FindTaggedFile(string path)
        {
            if (settings.TaggedFiles == null) settings.TaggedFiles = new List<TaggedFileState>();
            foreach (TaggedFileState state in settings.TaggedFiles)
                if (state != null && string.Equals(state.FilePath, path, StringComparison.OrdinalIgnoreCase)) return state;
            return null;
        }

        // Tags for tree filtering: manual tags + inline #tags. Open tabs use their live text;
        // closed files are read lazily (capped at 2 MB) only while a tag filter is active.
        List<string> TagsForPath(string path)
        {
            foreach (NoteDocument document in documents)
                if (string.Equals(document.FilePath, path, StringComparison.OrdinalIgnoreCase))
                    return document.AllTags();
            TaggedFileState state = FindTaggedFile(path);
            List<string> manual = state == null || state.Tags == null ? null : state.Tags;
            if (string.IsNullOrEmpty(tagsFilter)) return manual ?? new List<string>();
            string text = null;
            try
            {
                var info = new FileInfo(path);
                if (info.Exists && info.Length <= 2 * 1024 * 1024) text = File.ReadAllText(path);
            }
            catch { }
            return TagParser.Merge(manual, text);
        }

        void StoreTagsForDocument(NoteDocument document)
        {
            if (document == null || string.IsNullOrEmpty(document.FilePath)) return;
            TaggedFileState state = FindTaggedFile(document.FilePath);
            if (state == null)
            {
                state = new TaggedFileState { FilePath = document.FilePath };
                settings.TaggedFiles.Add(state);
            }
            state.Tags = document.Tags == null ? new List<string>() : new List<string>(document.Tags);
        }

        void RestoreTagsForDocument(NoteDocument document)
        {
            if (document == null || string.IsNullOrEmpty(document.FilePath)) return;
            TaggedFileState state = FindTaggedFile(document.FilePath);
            if (state != null && state.Tags != null && (document.Tags == null || document.Tags.Count == 0))
                document.Tags = new List<string>(state.Tags);
            StoreTagsForDocument(document);
        }

        void MoveTagPaths(string oldPath, string newPath, bool directory)
        {
            if (settings.TaggedFiles == null) return;
            string prefix = directory ? oldPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar : null;
            foreach (TaggedFileState state in settings.TaggedFiles)
            {
                if (state == null) continue;
                if (string.Equals(state.FilePath, oldPath, StringComparison.OrdinalIgnoreCase)) state.FilePath = newPath;
                else if (directory && state.FilePath != null && state.FilePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    state.FilePath = newPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + state.FilePath.Substring(oldPath.Length);
            }
        }

        TreeNode CreateDirectoryNode(string path, bool root)
        {
            string normalized = PathSafety.NormalizeRoot(path);
            string name = Path.GetFileName(root ? normalized : path);
            if (string.IsNullOrEmpty(name)) name = root ? "Notebooks" : path;
            var node = new TreeNode(name) { Tag = new NodeInfo(path, true, root), ToolTipText = path };
            node.ImageIndex = TreeIcons.FolderClosed;
            node.SelectedImageIndex = TreeIcons.FolderClosed;
            node.Nodes.Add(new TreeNode());
            return node;
        }

        void PopulateNode(TreeNode node)
        {
            NodeInfo info = node == null ? null : node.Tag as NodeInfo;
            if (info == null || !info.Directory) return;
            node.Nodes.Clear();
            try
            {
                string[] directories = Directory.GetDirectories(info.Path);
                Array.Sort(directories, StringComparer.OrdinalIgnoreCase);
                foreach (string directory in directories)
                {
                    try
                    {
                        if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) continue;
                        string dirName = Path.GetFileName(directory);
                        if (string.Equals(dirName, "node_modules", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(dirName, ".git", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(dirName, ".svn", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(dirName, ".vs", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(dirName, ".idea", StringComparison.OrdinalIgnoreCase) || string.Equals(dirName, ".snapshots", StringComparison.OrdinalIgnoreCase)) continue;
                        node.Nodes.Add(CreateDirectoryNode(directory, false));
                    }
                    catch { }
                }
                var files = new List<string>();
                foreach (string path in Directory.GetFiles(info.Path))
                {
                    string extension = Path.GetExtension(path);
                    if ((extension.Equals(".md", StringComparison.OrdinalIgnoreCase) ||
                        extension.Equals(".markdown", StringComparison.OrdinalIgnoreCase) ||
                        extension.Equals(".txt", StringComparison.OrdinalIgnoreCase)) && MatchesTagsFilter(path)) files.Add(path);
                }
                files.Sort(StringComparer.OrdinalIgnoreCase);
                foreach (string path in files)
                {
                    var fileNode = new TreeNode(Path.GetFileName(path)) { Tag = new NodeInfo(path, false, false), ToolTipText = path };
                    fileNode.ImageIndex = fileNode.SelectedImageIndex =
                        Path.GetExtension(path).Equals(".txt", StringComparison.OrdinalIgnoreCase) ? TreeIcons.TextFile : TreeIcons.MarkdownFile;
                    node.Nodes.Add(fileNode);
                }
            }
            catch (Exception ex)
            {
                node.Nodes.Add(new TreeNode("Unavailable: " + ex.Message) { ForeColor = palette == null ? System.Drawing.Color.Gray : palette.Muted });
            }
        }

        void RefreshTree()
        {
            if (filesTree == null) return;
            var expanded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            CollectExpanded(filesTree.Nodes, expanded);
            string selected = SelectedNodePath();
            filesTree.BeginUpdate();
            filesTree.Nodes.Clear();
            TreeNode root = CreateDirectoryNode(settings.NotesFolder, true);
            filesTree.Nodes.Add(root);
            PopulateNode(root);
            RestoreExpanded(root, expanded);
            root.Expand();
            if (!string.IsNullOrEmpty(selected)) SelectNodeByPath(root, selected);
            filesTree.EndUpdate();
            if (filesTree.SelectedNode == null) filesTree.SelectedNode = root;
        }

        void CollectExpanded(TreeNodeCollection nodes, HashSet<string> paths)
        {
            foreach (TreeNode node in nodes)
            {
                NodeInfo info = node.Tag as NodeInfo;
                if (info != null && info.Directory && node.IsExpanded) paths.Add(info.Path);
                CollectExpanded(node.Nodes, paths);
            }
        }

        void RestoreExpanded(TreeNode node, HashSet<string> paths)
        {
            NodeInfo info = node.Tag as NodeInfo;
            if (info == null || !info.Directory || !paths.Contains(info.Path)) return;
            PopulateNode(node);
            foreach (TreeNode child in node.Nodes) RestoreExpanded(child, paths);
            if (!info.Root) node.Expand();
        }

        bool SelectNodeByPath(TreeNode node, string path)
        {
            foreach (TreeNode child in node.Nodes)
            {
                NodeInfo info = child.Tag as NodeInfo;
                if (info != null && string.Equals(info.Path, path, StringComparison.OrdinalIgnoreCase))
                {
                    filesTree.SelectedNode = child;
                    child.EnsureVisible();
                    return true;
                }
                if (child.IsExpanded && SelectNodeByPath(child, path)) return true;
            }
            return false;
        }

        string SelectedNodePath()
        {
            NodeInfo info = filesTree.SelectedNode == null ? null : filesTree.SelectedNode.Tag as NodeInfo;
            return info == null ? "" : info.Path;
        }

        string SelectedDirectory()
        {
            string root = PathSafety.NormalizeRoot(settings.NotesFolder);
            if (root.Length == 0) return settings.NotesFolder;
            NodeInfo info = filesTree.SelectedNode == null ? null : filesTree.SelectedNode.Tag as NodeInfo;
            string candidate = root;
            if (info != null)
            {
                if (info.Directory) candidate = info.Path;
                else
                {
                    try { candidate = Path.GetDirectoryName(info.Path); }
                    catch { candidate = root; }
                }
            }
            if (candidate == null || !PathSafety.IsWithin(root, candidate, true) || !Directory.Exists(candidate)) return root;
            return Path.GetFullPath(candidate);
        }

        void OpenSelectedFile()
        {
            NodeInfo info = filesTree.SelectedNode == null ? null : filesTree.SelectedNode.Tag as NodeInfo;
            if (info != null && !info.Directory) OpenFile(info.Path);
        }

        static string UniquePath(string directory, string baseName, string extension)
        {
            string path = Path.Combine(directory, baseName + extension);
            int number = 2;
            while (File.Exists(path) || Directory.Exists(path)) path = Path.Combine(directory, baseName + " " + number++ + extension);
            return path;
        }

        void NewNoteInSelectedFolder()
        {
            try
            {
                string root = PathSafety.NormalizeRoot(settings.NotesFolder);
                string directory = SelectedDirectory();
                if (root.Length == 0 || !PathSafety.IsWithin(root, directory, true)) return;
                string path = UniquePath(directory, "Untitled", ".md");
                if (!PathSafety.IsWithin(root, path, false)) return;
                SessionStore.WriteAtomic(path, "# Untitled\n\n");
                RefreshTree();
                OpenFile(path);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "New note", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        void NewFolderInSelectedFolder()
        {
            try
            {
                string root = PathSafety.NormalizeRoot(settings.NotesFolder);
                string directory = SelectedDirectory();
                if (root.Length == 0 || !PathSafety.IsWithin(root, directory, true)) return;
                string path = UniquePath(directory, "New notebook", "");
                if (!PathSafety.IsWithin(root, path, false)) return;
                Directory.CreateDirectory(path);
                RefreshTree();
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "New folder", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        void RenameSelectedNode()
        {
            NodeInfo info = filesTree.SelectedNode == null ? null : filesTree.SelectedNode.Tag as NodeInfo;
            if (info == null || info.Root) return;
            string root = PathSafety.NormalizeRoot(settings.NotesFolder);
            if (root.Length == 0 || !PathSafety.IsWithin(root, info.Path, false) || PathSafety.IsReparsePoint(info.Path)) return;
            try
            {
                string oldName = Path.GetFileName(info.Path);
                string name = InputPromptDialog.Ask(this, "Rename", "New name:", oldName, palette);
                if (string.IsNullOrWhiteSpace(name) || name == oldName) return;
                name = name.Trim();
                if (!info.Directory && string.IsNullOrEmpty(Path.GetExtension(name))) name += Path.GetExtension(info.Path);
                name = PathSafety.SafeFileName(name);
                if (name == null) throw new IOException("The name is empty, reserved, or contains invalid file-name characters.");
                string parent = Path.GetDirectoryName(info.Path);
                if (!PathSafety.IsWithin(root, parent, true)) throw new IOException("The item is outside the notebooks folder.");
                string destination = Path.Combine(parent, name);
                if (!PathSafety.IsWithin(root, destination, false) ||
                    !string.Equals(PathSafety.NormalizeRoot(Path.GetDirectoryName(destination)), PathSafety.NormalizeRoot(parent), StringComparison.OrdinalIgnoreCase))
                    throw new IOException("The destination is outside the notebooks folder.");
                if (string.Equals(Path.GetFullPath(info.Path), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase)) return;
                if (File.Exists(destination) || Directory.Exists(destination))
                    throw new IOException("An item with that name already exists.");
                string oldPath = info.Path;
                if (info.Directory) Directory.Move(oldPath, destination);
                else File.Move(oldPath, destination);
                UpdateOpenPaths(oldPath, destination, info.Directory);
                RefreshTree();
                sessionDirty = true;
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Rename", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        void UpdateOpenPaths(string oldPath, string newPath, bool directory)
        {
            string prefix = oldPath.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            foreach (NoteDocument document in documents)
            {
                if (string.IsNullOrEmpty(document.FilePath)) continue;
                if (string.Equals(document.FilePath, oldPath, StringComparison.OrdinalIgnoreCase)) document.FilePath = newPath;
                else if (directory && document.FilePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    document.FilePath = newPath.TrimEnd(Path.DirectorySeparatorChar) + document.FilePath.Substring(oldPath.Length);
                UpdateTabTitle(document);
            }
            MoveTagPaths(oldPath, newPath, directory);
            if (tabStrip != null) tabStrip.Invalidate();
            UpdateBacklinks();
            UpdateTitleAndStatus();
        }

        void DeleteSelectedNode()
        {
            NodeInfo info = filesTree.SelectedNode == null ? null : filesTree.SelectedNode.Tag as NodeInfo;
            if (info == null || info.Root) return;
            if (!IsUnderNotesRoot(info.Path) || PathSafety.IsReparsePoint(info.Path)) return;
            if (!Directory.Exists(info.Path) && !File.Exists(info.Path)) return;
            DialogResult answer = MessageBox.Show(this,
                "Move " + Path.GetFileName(info.Path) + " and its contents to the Recycle Bin?\n\nOpen copies of affected notes will be kept as unsaved tabs.",
                "Delete note or notebook", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes) return;
            try
            {
                if (info.Directory)
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(info.Path,
                        Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                        Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                else
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(info.Path,
                        Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                        Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                DetachDeletedDocuments(info.Path, info.Directory);
                UpdateTitleAndStatus();
                RefreshTree();
                sessionDirty = true;
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Delete", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        void DetachDeletedDocuments(string path, bool directory)
        {
            string prefix = path.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            foreach (NoteDocument document in documents)
            {
                if (string.IsNullOrEmpty(document.FilePath)) continue;
                bool affected = string.Equals(document.FilePath, path, StringComparison.OrdinalIgnoreCase) ||
                    (directory && document.FilePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
                if (!affected) continue;
                document.ScratchTitle = document.Title + " (recovered)";
                document.FilePath = "";
                document.SavedText = "";
                document.Dirty = true;
                UpdateTabTitle(document);
            }
            UpdateBacklinks();
        }

        void SetTreeNodeImage(TreeNode node, bool expanded)
        {
            NodeInfo info = node == null ? null : node.Tag as NodeInfo;
            if (info == null || !info.Directory) return;
            int icon = expanded ? TreeIcons.FolderOpen : TreeIcons.FolderClosed;
            node.ImageIndex = icon;
            node.SelectedImageIndex = icon;
        }

        void OpenFolderInExplorer()
        {
            try { Process.Start("explorer.exe", "\"" + settings.NotesFolder + "\""); }
            catch (Exception ex) { ShowStatusMessage("Could not open Explorer: " + ex.Message); }
        }

        void OpenCurrentInExplorer()
        {
            try
            {
                if (current != null && !string.IsNullOrEmpty(current.FilePath))
                    Process.Start("explorer.exe", "/select,\"" + current.FilePath + "\"");
                else
                    OpenFolderInExplorer();
            }
            catch (Exception ex) { ShowStatusMessage("Could not open Explorer: " + ex.Message); }
        }

        void OpenSelectedInExplorer()
        {
            try
            {
                NodeInfo info = filesTree.SelectedNode == null ? null : filesTree.SelectedNode.Tag as NodeInfo;
                if (info == null) Process.Start("explorer.exe", "\"" + settings.NotesFolder + "\"");
                else if (info.Directory) Process.Start("explorer.exe", "\"" + info.Path + "\"");
                else Process.Start("explorer.exe", "/select,\"" + info.Path + "\"");
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Explorer", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        void BuildBacklinksPanel()
        {
            // Collapses to its header when nothing links here, so the outline keeps the space.
            backlinksPanel = new Panel { Dock = DockStyle.Bottom, Height = 32 };
            backlinksLabel = new SectionHeader(palette) { Text = "Backlinks", Dock = DockStyle.Top };
            backlinksList = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.None, Visible = false };
            backlinksList.MouseDoubleClick += delegate { OpenSelectedBacklink(); };
            backlinksPanel.Controls.Add(backlinksList);
            backlinksPanel.Controls.Add(backlinksLabel);
        }

        void BuildGlobalSearch()
        {
            globalSearchPanel = new Panel { Dock = DockStyle.Top, Height = 34, Padding = new Padding(10, 2, 10, 3) };
            globalSearchLabel = new Label { Text = "Search", AutoSize = true, Margin = new Padding(0, 6, 8, 0), AccessibleName = "Search open notes" };
            globalSearchBox = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Search open notes" };
            globalSearchBox.HandleCreated += delegate { SendMessageText(globalSearchBox.Handle, EM_SETCUEBANNER, (IntPtr)1, "Search open notes"); };
            globalSearchBox.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.Handled = true; e.SuppressKeyPress = true; PerformGlobalSearch(globalSearchBox.Text); }
            };
            var searchLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0), Padding = new Padding(0) };
            searchLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            searchLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            searchLayout.Controls.Add(globalSearchLabel, 0, 0);
            searchLayout.Controls.Add(UIHelpers.FrameInput(globalSearchBox, palette, new Padding(6, 5, 4, 4)), 1, 0);
            globalSearchPanel.Controls.Add(searchLayout);
        }

        void PerformGlobalSearch(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return;
            string trimmedQuery = query.Trim();
            var results = new List<SearchResult>();
            foreach (NoteDocument doc in documents)
            {
                if (doc.Text == null) continue;
                int idx = doc.Text.IndexOf(trimmedQuery, StringComparison.OrdinalIgnoreCase);
                if (idx >= 0)
                {
                    int start = Math.Max(0, idx - 40);
                    int len = Math.Min(120, doc.Text.Length - start);
                    string snippet = doc.Text.Substring(start, len).Replace("\n", " ").Replace("\r", "");
                    results.Add(new SearchResult { Document = doc, Snippet = snippet, MatchIndex = idx, QueryLength = trimmedQuery.Length });
                }
            }
            ShowGlobalSearchResults(results);
        }

        void ShowGlobalSearchResults(List<SearchResult> results)
        {
            if (results.Count == 0)
            {
                MessageBox.Show(this, "No matches found for: " + globalSearchBox.Text, "Search", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Form form = new Form { Text = "Search Results", Size = new System.Drawing.Size(600, 400), StartPosition = FormStartPosition.CenterParent };
            ListBox list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
            foreach (SearchResult r in results) list.Items.Add(r);
            list.MouseDoubleClick += delegate
            {
                SearchResult sel = list.SelectedItem as SearchResult;
                if (sel != null)
                {
                    SelectTab(documents.IndexOf(sel.Document));
                    int start = Math.Max(0, Math.Min(editor.TextLength, sel.MatchIndex));
                    editor.Select(start, Math.Min(sel.QueryLength, editor.TextLength - start));
                    editor.ScrollToCaret();
                    form.Close();
                }
            };
            form.Controls.Add(list);
            form.ShowDialog(this);
            form.Dispose();
        }

        sealed class SearchResult
        {
            public NoteDocument Document;
            public string Snippet;
            public int MatchIndex;
            public int QueryLength;

            public override string ToString()
            {
                return Document.Title + " — " + Snippet;
            }
        }

        void OpenSelectedBacklink()
        {
            NoteDocument doc = backlinksList.SelectedItem as NoteDocument;
            if (doc != null) SelectTab(documents.IndexOf(doc));
        }

        bool IsUnderNotesRoot(string path)
        {
            return PathSafety.IsWithin(settings.NotesFolder, path, false);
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
    }
}

