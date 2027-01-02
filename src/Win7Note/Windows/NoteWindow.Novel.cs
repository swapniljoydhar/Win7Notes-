using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Media;
using System.Windows.Forms;

namespace Win7Note
{
    // Lean novel tools wired directly into the status bar and menus:
    // word target, 10–60 minute sprint timer, templates, revision checklist,
    // one-click backup, safe Markdown preview and the privacy-blur overlay.
    public sealed partial class NoteWindow
    {
        ToolStripStatusLabel statusTarget;
        ToolStripStatusLabel statusSprint;
        ContextMenuStrip sprintMenu;
        Timer sprintTimer;
        int sprintRemaining;
        int sprintTotalSeconds;
        int sprintStartWords;
        bool sprintRunning;
        string sprintResult;

        Panel privacyOverlay;
        Label privacyMessage;
        Bitmap privacySnapshot;
        bool privacyActive;
        bool themeRefreshPending;

        internal bool PrivacyActive { get { return privacyActive; } }
        internal string SprintStatusText { get { return statusSprint == null ? "" : statusSprint.Text; } }
        internal string TargetStatusText { get { return statusTarget == null ? "" : statusTarget.Text; } }

        void InitializeNovelTools()
        {
            sprintTimer = new Timer { Interval = 1000 };
            sprintTimer.Tick += delegate { SprintTimerTick(); };
            settings.SprintMinutes = SprintClock.ClampMinutes(settings.SprintMinutes);
            if (settings.WordTarget < 0 || settings.WordTarget > 10000000) settings.WordTarget = 50000;
            InitWritingActivity();
            EnsureReleaseLogLoaded();

            privacyOverlay = new Panel
            {
                Visible = false,
                Location = new Point(0, 0),
                Size = ClientSize,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                TabStop = false
            };
            privacyMessage = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.Transparent,
                Text = "Privacy blur is on\n\nPress H or Esc to return",
                Font = new Font("Segoe UI", 14f, FontStyle.Bold)
            };
            privacyOverlay.Controls.Add(privacyMessage);
            Controls.Add(privacyOverlay);
            privacyOverlay.BringToFront();
            UpdateSprintLabel();
            UpdateTargetStatus();
        }

        void BuildSprintMenu()
        {
            sprintMenu = new ContextMenuStrip();
            var startPause = new ToolStripMenuItem("Start / pause sprint");
            startPause.Click += delegate { ToggleSprint(); };
            sprintMenu.Items.Add(startPause);
            var reset = new ToolStripMenuItem("Reset sprint");
            reset.Click += delegate { ResetSprint(); };
            sprintMenu.Items.Add(reset);
            sprintMenu.Items.Add(new ToolStripSeparator());
            int[] lengths = { 10, 15, 20, 25, 30, 40, 45, 60 };
            foreach (int minutes in lengths)
            {
                var item = new ToolStripMenuItem(minutes + " minutes");
                item.Tag = minutes;
                item.Click += delegate(object sender, EventArgs e)
                {
                    var clicked = sender as ToolStripMenuItem;
                    if (clicked != null && clicked.Tag is int) SetSprintMinutes((int)clicked.Tag);
                };
                sprintMenu.Items.Add(item);
            }
            sprintMenu.Opening += delegate
            {
                foreach (ToolStripItem item in sprintMenu.Items)
                {
                    var menuItem = item as ToolStripMenuItem;
                    if (menuItem != null && menuItem.Tag is int) menuItem.Checked = (int)menuItem.Tag == settings.SprintMinutes;
                }
            };
        }

        void StyleSprintMenu()
        {
            if (sprintMenu == null || palette == null) return;
            sprintMenu.BackColor = palette.Panel;
            sprintMenu.ForeColor = palette.Text;
            sprintMenu.Renderer = ModernMenuRenderer.Create(palette);
            sprintMenu.Font = ThemedMenuFont();
            StyleMenuItems(sprintMenu.Items);
        }

        void UpdateTargetStatus()
        {
            TrackWritingActivity();
            if (statusTarget == null) return;
            int words = current == null ? 0 : current.WordCount;
            int target = settings == null ? 0 : settings.WordTarget;
            if (target <= 0)
            {
                statusTarget.Text = "Target off";
                statusTarget.ToolTipText = "Word target is off. Click to set one.";
            }
            else
            {
                int percent = (int)Math.Min(999, Math.Round(100.0 * words / target));
                statusTarget.Text = words.ToString("N0") + " / " + target.ToString("N0") + " words · " + percent + "%";
                statusTarget.ToolTipText = "Progress toward your " + target.ToString("N0") + "-word target. Click to change it.";
            }
            RefreshWriterZoneTarget();
            RefreshWriterZoneProject(false);
        }

        void UpdateSprintLabel()
        {
            if (statusSprint == null) return;
            if (sprintRunning) statusSprint.Text = "Sprint " + SprintClock.Format(sprintRemaining);
            else if (sprintRemaining > 0) statusSprint.Text = "Sprint paused " + SprintClock.Format(sprintRemaining);
            else if (!string.IsNullOrEmpty(sprintResult)) statusSprint.Text = sprintResult;
            else statusSprint.Text = "Sprint " + SprintClock.Format(SprintClock.ClampMinutes(settings == null ? 25 : settings.SprintMinutes) * 60);
            statusSprint.ToolTipText = "Click to start or pause. Right-click to choose 10–60 minutes.";
            if (palette != null) statusSprint.LinkColor = sprintRunning ? palette.Accent : palette.Text;
            RefreshWriterZoneSprint();
        }

        bool ToggleSprint()
        {
            if (sprintRunning)
            {
                sprintRunning = false;
                sprintTimer.Stop();
            }
            else
            {
                if (sprintRemaining <= 0)
                {
                    sprintRemaining = SprintClock.ClampMinutes(settings.SprintMinutes) * 60;
                    sprintTotalSeconds = sprintRemaining;
                    sprintStartWords = current == null ? 0 : current.WordCount;
                    sprintResult = null;
                }
                sprintRunning = true;
                sprintTimer.Start();
            }
            UpdateSprintLabel();
            return sprintRunning;
        }

        void ResetSprint()
        {
            sprintRunning = false;
            sprintRemaining = 0;
            sprintResult = null;
            if (sprintTimer != null) sprintTimer.Stop();
            UpdateSprintLabel();
        }

        void SetSprintMinutes(int minutes)
        {
            settings.SprintMinutes = SprintClock.ClampMinutes(minutes);
            sessionDirty = true;
            if (!sprintRunning && sprintRemaining <= 0)
            {
                sprintResult = null;
                UpdateSprintLabel();
            }
            ShowStatusMessage("Sprint length set to " + settings.SprintMinutes + " minutes.");
        }

        void SprintTimerTick()
        {
            if (!sprintRunning) return;
            sprintRemaining = Math.Max(0, sprintRemaining - 1);
            if (sprintRemaining > 0)
            {
                UpdateSprintLabel();
                return;
            }
            sprintRunning = false;
            sprintTimer.Stop();
            int wordsNow = current == null ? 0 : current.WordCount;
            int delta = wordsNow - sprintStartWords;
            sprintResult = "Sprint done · " + (delta >= 0 ? "+" : "") + delta.ToString("N0") + " words";
            if (routineSessionGoalWords > 0 && routineSessionDocument != null && current == routineSessionDocument)
            {
                int sessionDelta = current.WordCount - routineSessionStartWords;
                if (sessionDelta >= routineSessionGoalWords)
                {
                    sprintResult += " · session goal reached ✓";
                    routineSessionCelebrated = true;
                }
                else
                    sprintResult += " · " + Math.Max(0, sessionDelta).ToString("N0") + " of " + routineSessionGoalWords.ToString("N0") + " session goal";
            }
            UpdateSprintLabel();
            ShowStatusMessage("Sprint complete (" + Math.Max(1, sprintTotalSeconds / 60) + " min) — " + (delta >= 0 ? "+" : "") + delta.ToString("N0") + " words.");
            try { SystemSounds.Asterisk.Play(); } catch { }
        }

        void PromptWordTarget()
        {
            string currentValue = settings.WordTarget > 0 ? settings.WordTarget.ToString() : "0";
            string input = InputPromptDialog.Ask(this, "Word target", "Word target for the current note (enter 0 to turn the target off):", currentValue, palette);
            if (input == null) return;
            string cleaned = input.Trim().Replace(",", "").Replace(" ", "").Replace("_", "");
            int value;
            if (!int.TryParse(cleaned, out value) || value < 0 || value > 10000000)
            {
                MessageBox.Show(this, "Enter a whole number between 0 and 10,000,000.", "Word target", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            settings.WordTarget = value;
            sessionDirty = true;
            UpdateStatus();
        }

        void CreateFromTemplate(NoteTemplate template)
        {
            if (template == null) return;
            string root = PathSafety.NormalizeRoot(settings.NotesFolder);
            if (root.Length == 0) return;
            try
            {
                Directory.CreateDirectory(root);
                string directory = SelectedDirectory();
                if (!PathSafety.IsWithin(root, directory, true) || !Directory.Exists(directory)) directory = root;
                string characterName = null;
                string baseName = template.FileName;
                if (template.AsksForCharacterName)
                {
                    characterName = InputPromptDialog.Ask(this, "Character sheet", "Character name (also used as the file name and [[wiki-link]] target):", "New Character", palette);
                    if (characterName == null) return;
                    string safeCharacter = PathSafety.SafeFileName(characterName + ".md");
                    if (safeCharacter == null)
                    {
                        MessageBox.Show(this, "That character name cannot be used as a Windows file name. Avoid \\ / : * ? \" < > | and reserved names.", "Character sheet", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                    baseName = Path.GetFileNameWithoutExtension(safeCharacter);
                    characterName = baseName;
                }
                string fileName = PathSafety.SafeFileName(baseName + ".md");
                if (fileName == null) return;
                string path = UniquePath(directory, Path.GetFileNameWithoutExtension(fileName), ".md");
                if (!PathSafety.IsWithin(root, path, false)) return;
                string content = NoteTemplates.WithProjectLink(template.Build(characterName), template.Key);
                SessionStore.WriteAtomic(path, content);
                if (template.Key == "character-sheet" && !string.IsNullOrEmpty(characterName))
                    LinkCharacterInStoryBible(root, characterName);
                RefreshTree();
                OpenFile(path);
                ShowStatusMessage("Created " + Path.GetFileName(path));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not create the note from template.\n\n" + ex.Message, "Template", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void OpenRevisionChecklist()
        {
            string key = RevisionStore.KeyFor(current == null ? null : current.FilePath);
            string docTitle = current == null ? null : Path.GetFileNameWithoutExtension(current.Title ?? "");
            using (var dialog = new RevisionChecklistDialog(dataDirectory, key, docTitle, palette))
            {
                dialog.ShowDialog(this);
                RefreshWriterZoneProject(true);
                if (!string.IsNullOrEmpty(dialog.InsertMarkdown) && editor != null)
                {
                    editor.SelectedText = dialog.InsertMarkdown;
                    editor.Focus();
                }
            }
        }

        // Registers a new character in the Story Bible's cast list (when one exists and
        // is not currently open with unsaved changes), so the project graph stays connected.
        void LinkCharacterInStoryBible(string root, string characterName)
        {
            try
            {
                string bible = WikiLinks.ResolveOnDisk(root, "Story Bible");
                if (string.IsNullOrEmpty(bible) || !System.IO.File.Exists(bible)) return;
                string bibleFull = Path.GetFullPath(bible);
                foreach (NoteDocument doc in documents)
                {
                    if (doc != null && !string.IsNullOrEmpty(doc.FilePath) &&
                        string.Equals(Path.GetFullPath(doc.FilePath), bibleFull, StringComparison.OrdinalIgnoreCase))
                        return; // open in a tab — never fight the editor over the file
                }
                string text = System.IO.File.ReadAllText(bible);
                string link = "[[" + characterName + "]]";
                if (text.IndexOf(link, StringComparison.OrdinalIgnoreCase) >= 0) return;
                SessionStore.WriteAtomic(bible, text.TrimEnd() + "\n- " + link + " — \n");
            }
            catch { }
        }

        void RunBackupNow()
        {
            Cursor previous = Cursor;
            try
            {
                Cursor = Cursors.WaitCursor;
                int fileCount;
                string path = BackupService.CreateBackup(settings.NotesFolder, dataDirectory, null, out fileCount);
                Cursor = previous;
                ShowStatusMessage("Backup saved: " + path);
                DialogResult answer = MessageBox.Show(this,
                    "Backed up " + fileCount + " files to:\n\n" + path + "\n\nOpen the backup folder?",
                    "Backup complete", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (answer == DialogResult.Yes)
                {
                    try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = true }); }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                Cursor = previous;
                MessageBox.Show(this, "Backup failed.\n\n" + ex.Message, "Backup", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void TogglePrivacyBlur()
        {
            SetPrivacy(!privacyActive);
        }

        void SetPrivacy(bool on)
        {
            if (privacyOverlay == null) return;
            if (on == privacyActive) return;
            privacyActive = on;
            if (on)
            {
                CapturePrivacySnapshot();
                privacyOverlay.Bounds = ClientRectangle;
                privacyOverlay.Visible = true;
                privacyOverlay.BringToFront();
                if (privacyMessage != null) privacyMessage.ForeColor = (palette != null) ? palette.Text : Color.Black;
            }
            else
            {
                privacyOverlay.Visible = false;
                privacyOverlay.BackgroundImage = null;
                if (privacySnapshot != null)
                {
                    privacySnapshot.Dispose();
                    privacySnapshot = null;
                }
                if (editor != null && editor.CanFocus) editor.Focus();
            }
        }

        // Takes a screenshot of the window area, heavily downscales and re-upscales it so no
        // words remain readable, then shades it and shows that as the overlay background.
        void CapturePrivacySnapshot()
        {
            bool isDark = (palette != null) && palette.Dark;
            int alpha = isDark ? 150 : 130;
            Color panelColor = (palette != null) ? palette.Panel : Color.FromArgb(245, 245, 245);
            Color shade = isDark ? Color.FromArgb(18, 19, 23) : panelColor;

            try
            {
                Rectangle bounds = Bounds;
                if (!Visible || bounds.Width < 8 || bounds.Height < 8) { privacyOverlay.BackgroundImage = null; return; }
                using (var screen = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb))
                {
                    using (Graphics graphics = Graphics.FromImage(screen))
                        graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size, CopyPixelOperation.SourceCopy);
                    int smallWidth = Math.Max(1, bounds.Width / 30);
                    int smallHeight = Math.Max(1, bounds.Height / 30);
                    using (var tiny = new Bitmap(smallWidth, smallHeight, PixelFormat.Format32bppArgb))
                    {
                        using (Graphics small = Graphics.FromImage(tiny))
                        {
                            small.InterpolationMode = InterpolationMode.Bilinear;
                            small.PixelOffsetMode = PixelOffsetMode.Half;
                            small.DrawImage(screen, new Rectangle(0, 0, smallWidth, smallHeight), 0, 0, bounds.Width, bounds.Height, GraphicsUnit.Pixel);
                        }
                        var blurred = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
                        using (Graphics large = Graphics.FromImage(blurred))
                        {
                            large.InterpolationMode = InterpolationMode.HighQualityBilinear;
                            large.PixelOffsetMode = PixelOffsetMode.Half;
                            large.DrawImage(tiny, new Rectangle(0, 0, bounds.Width, bounds.Height), 0, 0, smallWidth, smallHeight, GraphicsUnit.Pixel);
                            using (var brush = new SolidBrush(Color.FromArgb(alpha, shade))) large.FillRectangle(brush, 0, 0, bounds.Width, bounds.Height);
                        }
                        if (privacySnapshot != null) privacySnapshot.Dispose();
                        privacySnapshot = blurred;
                        privacyOverlay.BackgroundImage = privacySnapshot;
                        privacyOverlay.BackgroundImageLayout = ImageLayout.Stretch;
                        privacyOverlay.BackColor = isDark ? Color.FromArgb(24, 24, 24) : panelColor;
                    }
                }
            }
            catch
            {
                privacyOverlay.BackgroundImage = null;
                privacyOverlay.BackColor = isDark ? Color.FromArgb(24, 24, 24) : panelColor;
            }
        }
    }
}
