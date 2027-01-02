using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Win7Note
{
    public sealed class RevisionChecklistDialog : Form
    {
        readonly string dataDirectory;
        readonly string documentKey;
        readonly RevisionChecklist checklist;
        readonly NotePalette palette;
        readonly List<CheckBox> checks = new List<CheckBox>();
        readonly List<TextBox> noteBoxes = new List<TextBox>();
        readonly Label progress;
        string lastSaveError;
        public string InsertMarkdown;

        public RevisionChecklistDialog(string dataDirectory, string documentKey, string documentTitle, NotePalette palette)
        {
            this.dataDirectory = dataDirectory;
            this.documentKey = documentKey ?? "";
            this.palette = palette ?? NotePalette.Create(false);
            checklist = RevisionStore.LoadFor(dataDirectory, this.documentKey);

            Text = string.IsNullOrWhiteSpace(documentTitle) ? "Five-pass revision checklist" : "Revision checklist — " + documentTitle;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            ShowInTaskbar = false;
            ClientSize = new Size(620, 610);
            MinimumSize = new Size(520, 480);
            BackColor = this.palette.Panel;
            ForeColor = this.palette.Text;
            Font = new Font("Segoe UI", 9f);

            // Header
            var header = new Panel { Dock = DockStyle.Top, Height = 72, Padding = new Padding(18, 14, 18, 6), BackColor = this.palette.Panel };
            var title = new Label { Text = "Five-pass revision checklist", Font = new Font("Georgia", 16f), ForeColor = this.palette.Text, AutoSize = true, Location = new Point(16, 10) };
            var subtitle = new Label { Text = (string.IsNullOrWhiteSpace(documentTitle) ? "Big picture to final proofread. Notes save automatically, one pass at a time." : "For " + documentTitle + " — big picture to final proofread. Progress is saved per manuscript."), ForeColor = this.palette.Muted, AutoSize = true, Location = new Point(18, 42) };
            header.Controls.Add(title);
            header.Controls.Add(subtitle);

            // Footer with primary/secondary button distinction
            var footer = new Panel { Dock = DockStyle.Bottom, Height = 58, Padding = new Padding(16, 10, 16, 10), BackColor = this.palette.Panel };
            progress = new Label { AutoSize = true, ForeColor = this.palette.Muted, Location = new Point(18, 18) };
            var insert = UIHelpers.MakeDialogButton("Insert into note", this.palette, true);
            insert.Size = new Size(126, 30);
            insert.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            insert.Location = new Point(footer.Width - 142, 12);
            insert.Click += delegate
            {
                SaveAll();
                InsertMarkdown = "\n" + checklist.ToMarkdown();
                DialogResult = DialogResult.OK;
                Close();
            };
            var close = UIHelpers.MakeDialogButton("Save & close", this.palette, false);
            close.Size = new Size(116, 30);
            close.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            close.Location = new Point(footer.Width - 266, 12);
            close.Click += delegate { SaveAll(); DialogResult = DialogResult.OK; Close(); };
            footer.Controls.Add(progress);
            footer.Controls.Add(insert);
            footer.Controls.Add(close);

            // Scrollable card list
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(16, 4, 16, 8), BackColor = this.palette.Panel };
            var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top, BackColor = this.palette.Panel };
            for (int i = 0; i < checklist.Passes.Count; i++)
            {
                RevisionPass pass = checklist.Passes[i];
                var card = new Panel { Width = 556, Height = 86, BackColor = this.palette.Editor, Margin = new Padding(0, 0, 0, 8), Padding = new Padding(12, 8, 12, 8) };
                var check = new CheckBox { Text = pass.Title, Checked = pass.Done, AutoSize = false, Width = 520, Height = 24, ForeColor = this.palette.Text, Location = new Point(10, 4), Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
                check.FlatStyle = FlatStyle.Flat;
                var notes = new TextBox { Text = pass.Notes ?? "", Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Bottom, Height = 44, Font = new Font("Segoe UI", 9f) };
                var notesFrame = UIHelpers.FrameInput(notes, this.palette, new Padding(6, 5, 4, 4));
                notesFrame.Bounds = new Rectangle(10, 30, 532, 46);
                RevisionPass captured = pass;
                check.CheckedChanged += delegate { captured.Done = check.Checked; SaveQuietly(); UpdateProgress(); };
                notes.Leave += delegate { captured.Notes = notes.Text; SaveQuietly(); };
                card.Controls.Add(check);
                card.Controls.Add(notesFrame);
                stack.Controls.Add(card);
                checks.Add(check);
                noteBoxes.Add(notes);
            }
            scroll.Controls.Add(stack);
            Controls.Add(scroll);
            Controls.Add(header);
            Controls.Add(footer);
            UpdateProgress();
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                SaveAll();
                if (lastSaveError != null)
                {
                    DialogResult answer = MessageBox.Show(this,
                        "Failed to save the revision checklist:\n\n" + lastSaveError +
                        "\n\nClose anyway and lose these changes?",
                        "Save failed", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                    if (answer != DialogResult.Yes) e.Cancel = true;
                }
            };
        }

        void UpdateProgress()
        {
            progress.Text = checklist.Completed + " of " + checklist.Passes.Count + " passes complete";
            progress.ForeColor = checklist.Completed == checklist.Passes.Count ? palette.Accent : palette.Muted;
            if (lastSaveError != null)
            {
                progress.Text += "  ·  last save failed — changes are at risk";
                progress.ForeColor = palette.Accent;
            }
        }

        void SaveAll()
        {
            for (int i = 0; i < checklist.Passes.Count && i < checks.Count && i < noteBoxes.Count; i++)
            {
                checklist.Passes[i].Done = checks[i].Checked;
                checklist.Passes[i].Notes = noteBoxes[i].Text;
            }
            SaveQuietly();
        }

        // Autosave stays silent while it works, but a failure is recorded and shown —
        // a checklist that cannot be saved must never disappear without the writer knowing.
        void SaveQuietly()
        {
            try
            {
                RevisionStore.SaveFor(dataDirectory, documentKey, checklist);
                lastSaveError = null;
            }
            catch (Exception ex) { lastSaveError = ex.Message; }
            UpdateProgress();
        }
    }
}
