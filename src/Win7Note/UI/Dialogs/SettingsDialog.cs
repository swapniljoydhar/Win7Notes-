using System;
using System.Drawing;
using System.Windows.Forms;

namespace Win7Note
{
    // Themed settings form consolidating options that used to live only in menus.
    // The caller applies the edited values (see NoteWindow.ShowSettings); a newly
    // chosen editor font is transferred via SelectedFont/ReleaseFont ownership.
    public sealed class SettingsDialog : Form
    {
        static readonly int[] SprintOptions = { 10, 15, 20, 25, 30, 40, 45, 60 };

        readonly NotePalette palette;
        RadioButton themeLight;
        RadioButton themeDark;
        RadioButton themeSystem;
        Label fontNameLabel;
        Label fontPreview;
        Font previewFont;
        bool fontChosen;
        CheckBox wordWrapBox;
        CheckBox countsBox;
        CheckBox typewriterBox;
        CheckBox autoCorrectBox;
        CheckBox toolbarBox;
        CheckBox closeToTrayBox;
        CheckBox startupBox;
        CheckBox remindersBox;
        CheckBox reminderSoundBox;
        Label folderLabel;
        string notesFolder;
        NumericUpDown wordTargetBox;
        NumericUpDown dailyGoalBox;
        NumericUpDown chapterGoalBox;
        ComboBox sprintBox;

        public string ThemeValue { get; private set; }
        public Font SelectedFont { get { return fontChosen ? previewFont : null; } }
        public bool WordWrapValue { get; private set; }
        public bool ShowCountsValue { get; private set; }
        public bool TypewriterModeValue { get; private set; }
        public bool AutoCorrectValue { get; private set; }
        public bool ShowToolbarValue { get; private set; }
        public bool CloseToTrayValue { get; private set; }
        public bool StartWithWindowsValue { get; private set; }
        public bool RemindersEnabledValue { get; private set; }
        public bool ReminderSoundValue { get; private set; }
        public string NotesFolderValue { get; private set; }
        public int WordTargetValue { get; private set; }
        public int SprintMinutesValue { get; private set; }
        public int DailyWordGoalValue { get; private set; }
        public int ChapterWordTargetValue { get; private set; }

        public SettingsDialog(AppSettings current, NotePalette palette, bool startWithWindows)
        {
            this.palette = palette ?? NotePalette.Create(false);
            previewFont = new Font(current.FontFamily, current.FontSize, (FontStyle)current.FontStyle);
            notesFolder = current.NotesFolder ?? "";

            Text = "Settings";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            ShowInTaskbar = false;
            ClientSize = new Size(600, 640);
            MinimumSize = new Size(560, 460);
            BackColor = this.palette.Panel;
            ForeColor = this.palette.Text;
            Font = new Font("Segoe UI", 9f);

            var header = new Panel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(18, 12, 18, 4), BackColor = this.palette.Panel };
            header.Controls.Add(new Label { Text = "Settings", Font = new Font("Georgia", 16f), ForeColor = this.palette.Text, AutoSize = true, Location = new Point(16, 8) });
            header.Controls.Add(new Label { Text = "Appearance, editing, window and notes. Saving applies everything immediately.", ForeColor = this.palette.Muted, AutoSize = true, Location = new Point(18, 38) });
            Controls.Add(header);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = this.palette.Panel };
            var saveButton = MakeButton("Save settings", this.palette, true);
            saveButton.Size = new Size(126, 30);
            saveButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            saveButton.Location = new Point(ClientSize.Width - 142, 14);
            saveButton.Click += delegate { ReadControls(); DialogResult = DialogResult.OK; Close(); };
            var cancelButton = MakeButton("Cancel", this.palette, false);
            cancelButton.Size = new Size(116, 30);
            cancelButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            cancelButton.Location = new Point(ClientSize.Width - 266, 14);
            cancelButton.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            footer.Controls.Add(saveButton);
            footer.Controls.Add(cancelButton);
            Controls.Add(footer);
            AcceptButton = saveButton;
            CancelButton = cancelButton;

            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(16, 8, 16, 8), BackColor = this.palette.Panel };
            var stack = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top,
                BackColor = this.palette.Panel
            };
            scroll.Controls.Add(stack);
            Controls.Add(scroll);

            // --- Appearance ---
            var appearance = MakeCard();
            var appearanceBody = MakeBody(appearance);
            appearanceBody.Controls.Add(MakeSectionTitle("Theme"));
            var themeRow = MakeRow();
            themeLight = MakeRadio("Win7 light", current.Theme == "Light");
            themeDark = MakeRadio("Dark", current.Theme == "Dark");
            themeSystem = MakeRadio("Use Windows setting", current.Theme != "Light" && current.Theme != "Dark");
            themeRow.Controls.Add(themeLight);
            themeRow.Controls.Add(themeDark);
            themeRow.Controls.Add(themeSystem);
            appearanceBody.Controls.Add(themeRow);
            appearanceBody.Controls.Add(MakeSectionTitle("Editor font"));
            fontNameLabel = new Label { ForeColor = this.palette.Muted, AutoSize = true, Margin = new Padding(0, 4, 8, 0) };
            fontPreview = new Label
            {
                Text = "The quick brown fox jumps over the lazy dog · 0123456789",
                ForeColor = this.palette.Text,
                AutoSize = false,
                Width = 360,
                Height = 28,
                Margin = new Padding(0, 0, 8, 0)
            };
            var chooseFont = MakeButton("Choose font…", this.palette, false);
            chooseFont.Size = new Size(110, 28);
            chooseFont.Click += delegate { ChooseEditorFont(); };
            var fontRow = MakeRow();
            fontRow.Controls.Add(fontPreview);
            fontRow.Controls.Add(chooseFont);
            appearanceBody.Controls.Add(fontNameLabel);
            appearanceBody.Controls.Add(fontRow);
            UpdateFontPreview();
            stack.Controls.Add(appearance);

            // --- Editing ---
            var editing = MakeCard();
            var editingBody = MakeBody(editing);
            editingBody.Controls.Add(MakeSectionTitle("Editing"));
            wordWrapBox = MakeCheck("Word wrap", current.WordWrap);
            countsBox = MakeCheck("Show character and selection counts in the status bar", current.ShowCounts);
            typewriterBox = MakeCheck("Typewriter mode — keep the current line centred while writing", current.TypewriterMode);
            autoCorrectBox = MakeCheck("Autocorrect common typos as you type", current.AutoCorrect);
            editingBody.Controls.Add(wordWrapBox);
            editingBody.Controls.Add(countsBox);
            editingBody.Controls.Add(typewriterBox);
            editingBody.Controls.Add(autoCorrectBox);
            stack.Controls.Add(editing);

            // --- Window ---
            var windowCard = MakeCard();
            var windowBody = MakeBody(windowCard);
            windowBody.Controls.Add(MakeSectionTitle("Window"));
            toolbarBox = MakeCheck("Show toolbar under the menu", current.ShowToolbar);
            closeToTrayBox = MakeCheck("Close button minimizes to the tray (instead of exiting)", current.CloseToTray);
            startupBox = MakeCheck("Start Win7Note with Windows (into the tray)", startWithWindows);
            windowBody.Controls.Add(toolbarBox);
            windowBody.Controls.Add(closeToTrayBox);
            windowBody.Controls.Add(startupBox);
            stack.Controls.Add(windowCard);

            // --- Schedule & alarms ---
            var scheduleCard = MakeCard();
            var scheduleBody = MakeBody(scheduleCard);
            scheduleBody.Controls.Add(MakeSectionTitle("Schedule & alarms"));
            remindersBox = MakeCheck("Writing routine reminders (calendar alarms, even from the tray)", current.RemindersEnabled);
            reminderSoundBox = MakeCheck("Play a sound with reminders", current.ReminderSound);
            scheduleBody.Controls.Add(remindersBox);
            scheduleBody.Controls.Add(reminderSoundBox);
            stack.Controls.Add(scheduleCard);

            // --- Notes ---
            var notesCard = MakeCard();
            var notesBody = MakeBody(notesCard);
            notesBody.Controls.Add(MakeSectionTitle("Notes & writing goals"));
            folderLabel = new Label { Text = notesFolder, ForeColor = this.palette.Muted, AutoSize = false, Width = 400, Height = 20, Margin = new Padding(0, 2, 8, 0) };
            var browseButton = MakeButton("Browse…", this.palette, false);
            browseButton.Size = new Size(92, 28);
            browseButton.Click += delegate { BrowseNotesFolder(); };
            var folderRow = MakeRow();
            folderRow.Controls.Add(folderLabel);
            folderRow.Controls.Add(browseButton);
            notesBody.Controls.Add(new Label { Text = "Notebooks folder (real .md/.txt files live here):", ForeColor = this.palette.Text, AutoSize = true, Margin = new Padding(0, 0, 0, 2) });
            notesBody.Controls.Add(folderRow);
            wordTargetBox = new NumericUpDown
            {
                Minimum = 0,
                Maximum = 10000000,
                Increment = 1000,
                ThousandsSeparator = true,
                Width = 150,
                BackColor = this.palette.Editor,
                ForeColor = this.palette.Text,
                Value = Math.Max(0, Math.Min(10000000, current.WordTarget))
            };
            var targetRow = MakeRow();
            targetRow.Controls.Add(new Label { Text = "Word target (0 = off):", ForeColor = this.palette.Text, AutoSize = true, Margin = new Padding(0, 5, 8, 0) });
            targetRow.Controls.Add(wordTargetBox);
            notesBody.Controls.Add(targetRow);
            sprintBox = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 150,
                BackColor = this.palette.Editor,
                ForeColor = this.palette.Text,
                FlatStyle = FlatStyle.Flat
            };
            int sprintIndex = 0;
            for (int i = 0; i < SprintOptions.Length; i++)
            {
                sprintBox.Items.Add(SprintOptions[i] + " minutes");
                if (SprintOptions[i] == SprintClock.ClampMinutes(current.SprintMinutes)) sprintIndex = i;
            }
            sprintBox.SelectedIndex = sprintIndex;
            var sprintRow = MakeRow();
            sprintRow.Controls.Add(new Label { Text = "Sprint length:", ForeColor = this.palette.Text, AutoSize = true, Margin = new Padding(0, 5, 8, 0) });
            sprintRow.Controls.Add(sprintBox);
            notesBody.Controls.Add(sprintRow);
            dailyGoalBox = new NumericUpDown
            {
                Minimum = 0,
                Maximum = 100000,
                Increment = 100,
                ThousandsSeparator = true,
                Width = 150,
                BackColor = this.palette.Editor,
                ForeColor = this.palette.Text,
                Value = Math.Max(0, Math.Min(100000, current.DailyWordGoal))
            };
            var dailyRow = MakeRow();
            dailyRow.Controls.Add(new Label { Text = "Daily word goal (0 = any writing counts):", ForeColor = this.palette.Text, AutoSize = true, Margin = new Padding(0, 5, 8, 0) });
            dailyRow.Controls.Add(dailyGoalBox);
            notesBody.Controls.Add(dailyRow);
            chapterGoalBox = new NumericUpDown
            {
                Minimum = 0,
                Maximum = 100000,
                Increment = 100,
                ThousandsSeparator = true,
                Width = 150,
                BackColor = this.palette.Editor,
                ForeColor = this.palette.Text,
                Value = Math.Max(0, Math.Min(100000, current.ChapterWordTarget))
            };
            var chapterRow = MakeRow();
            chapterRow.Controls.Add(new Label { Text = "Chapter target for new chapters (0 = none):", ForeColor = this.palette.Text, AutoSize = true, Margin = new Padding(0, 5, 8, 0) });
            chapterRow.Controls.Add(chapterGoalBox);
            notesBody.Controls.Add(chapterRow);
            stack.Controls.Add(notesCard);
            FixCardHeights(stack);
        }

        void FixCardHeights(FlowLayoutPanel stack)
        {
            foreach (Control card in stack.Controls)
                if (card.Controls.Count > 0)
                    card.Height = Math.Max(10, card.Controls[0].GetPreferredSize(new Size(548, 0)).Height);
        }

        public void ReleaseFont()
        {
            previewFont = null;
            fontChosen = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && previewFont != null) previewFont.Dispose();
            base.Dispose(disposing);
        }

        void ReadControls()
        {
            ThemeValue = themeDark.Checked ? "Dark" : (themeLight.Checked ? "Light" : "System");
            WordWrapValue = wordWrapBox.Checked;
            ShowCountsValue = countsBox.Checked;
            TypewriterModeValue = typewriterBox.Checked;
            AutoCorrectValue = autoCorrectBox.Checked;
            ShowToolbarValue = toolbarBox.Checked;
            CloseToTrayValue = closeToTrayBox.Checked;
            StartWithWindowsValue = startupBox.Checked;
            RemindersEnabledValue = remindersBox.Checked;
            ReminderSoundValue = reminderSoundBox.Checked;
            NotesFolderValue = notesFolder;
            WordTargetValue = (int)wordTargetBox.Value;
            SprintMinutesValue = SprintOptions[Math.Max(0, sprintBox.SelectedIndex)];
            DailyWordGoalValue = (int)dailyGoalBox.Value;
            ChapterWordTargetValue = (int)chapterGoalBox.Value;
        }

        void ChooseEditorFont()
        {
            using (var dialog = new FontDialog())
            {
                dialog.Font = previewFont;
                dialog.FontMustExist = true;
                dialog.ShowEffects = false;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    Font chosen = new Font(dialog.Font.FontFamily.Name, dialog.Font.Size, dialog.Font.Style);
                    if (previewFont != null) previewFont.Dispose();
                    previewFont = chosen;
                    fontChosen = true;
                    UpdateFontPreview();
                }
            }
        }

        void UpdateFontPreview()
        {
            fontPreview.Font = previewFont;
            fontNameLabel.Text = previewFont.FontFamily.Name + "  ·  " + previewFont.Size.ToString("0.#") + " pt" +
                (previewFont.Bold ? "  ·  Bold" : "") + (previewFont.Italic ? "  ·  Italic" : "");
        }

        void BrowseNotesFolder()
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Choose the folder that contains your notebooks and notes.";
                dialog.SelectedPath = notesFolder;
                dialog.ShowNewFolderButton = true;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    notesFolder = dialog.SelectedPath;
                    folderLabel.Text = notesFolder;
                }
            }
        }

        Panel MakeCard()
        {
            return new Panel
            {
                Width = 548,
                Height = 10,
                BackColor = palette.Editor,
                Margin = new Padding(0, 0, 0, 10),
                Padding = new Padding(0)
            };
        }

        FlowLayoutPanel MakeBody(Panel card)
        {
            var body = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(14),
                BackColor = palette.Editor
            };
            card.Controls.Add(body);
            return body;
        }

        FlowLayoutPanel MakeRow()
        {
            return new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Height = 30,
                Margin = new Padding(0, 2, 0, 4),
                BackColor = palette.Editor
            };
        }

        Label MakeSectionTitle(string text)
        {
            return new Label
            {
                Text = text,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = palette.Accent,
                AutoSize = true,
                Margin = new Padding(0, 2, 0, 6)
            };
        }

        RadioButton MakeRadio(string text, bool isChecked)
        {
            return new RadioButton
            {
                Text = text,
                Checked = isChecked,
                AutoSize = true,
                ForeColor = palette.Text,
                BackColor = palette.Editor,
                Margin = new Padding(0, 2, 14, 2)
            };
        }

        CheckBox MakeCheck(string text, bool isChecked)
        {
            return new CheckBox
            {
                Text = text,
                Checked = isChecked,
                AutoSize = false,
                Width = 500,
                Height = 22,
                ForeColor = palette.Text,
                BackColor = palette.Editor,
                Margin = new Padding(0, 1, 0, 1)
            };
        }

        static Button MakeButton(string text, NotePalette p, bool primary)
        {
            var button = new Button { Text = text, FlatStyle = FlatStyle.Flat, Height = 30 };
            button.FlatAppearance.BorderColor = p.Border;
            button.FlatAppearance.MouseOverBackColor = p.Hover;
            button.FlatAppearance.MouseDownBackColor = p.Selected;
            if (primary)
            {
                button.BackColor = p.Accent;
                button.ForeColor = p.Dark ? Color.FromArgb(25, 24, 23) : Color.FromArgb(252, 250, 244);
                button.FlatAppearance.BorderColor = p.Accent;
            }
            else
            {
                button.BackColor = p.Panel;
                button.ForeColor = p.Text;
            }
            return button;
        }
    }
}
