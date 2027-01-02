using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Win7Note
{
    public sealed class SpellCheckDialog : Form
    {
        readonly RichTextBox editor;
        readonly List<SpellingIssue> issues;
        readonly HashSet<string> ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Label wordLabel;
        readonly ListBox suggestions;
        readonly Button changeButton;
        int index;

        public SpellCheckDialog(RichTextBox editor, List<SpellingIssue> issues, NotePalette palette)
        {
            this.editor = editor;
            this.issues = issues;
            Text = "Spelling";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimumSize = new Size(430, 390);
            Size = new Size(460, 430);
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9f);

            var caption = new Label { Text = "Not in dictionary:", Dock = DockStyle.Top, Height = 28, Padding = new Padding(0, 8, 0, 0) };
            wordLabel = new Label { Dock = DockStyle.Top, Height = 30, Font = new Font(Font, FontStyle.Bold), ForeColor = palette.Accent };
            suggestions = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
            suggestions.DoubleClick += delegate { Change(); };

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 76, FlowDirection = FlowDirection.LeftToRight, WrapContents = true };
            changeButton = MakeSpellButton("Change", palette, delegate { Change(); });
            buttons.Controls.Add(changeButton);
            buttons.Controls.Add(MakeSpellButton("Ignore", palette, delegate { Next(); }));
            buttons.Controls.Add(MakeSpellButton("Ignore all", palette, delegate { IgnoreCurrent(true); }));
            buttons.Controls.Add(MakeSpellButton("Add to dictionary", palette, delegate { AddWord(); }));
            var closeButton = MakeSpellButton("Close", palette, delegate { Close(); });
            buttons.Controls.Add(closeButton);

            Controls.Add(suggestions);
            Controls.Add(wordLabel);
            Controls.Add(caption);
            Controls.Add(buttons);
            palette.StyleControls(this);
            wordLabel.ForeColor = palette.Accent;
            AcceptButton = changeButton;
            CancelButton = closeButton;
        }

        // The shared dialog-button factory (same styling as every other dialog);
        // the margin keeps the flow-panel rhythm this dialog has always used.
        static Button MakeSpellButton(string text, NotePalette palette, EventHandler action)
        {
            var button = UIHelpers.MakeDialogButton(text, palette, false, true);
            button.Margin = new Padding(4);
            button.Click += action;
            return button;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ShowCurrent();
        }

        void ShowCurrent()
        {
            while (index < issues.Count && ignored.Contains(issues[index].Word)) index++;
            if (index >= issues.Count)
            {
                Close();
                return;
            }
            SpellingIssue issue = issues[index];
            if (issue.Start < 0 || issue.Start + issue.Length > editor.TextLength) { Next(); return; }
            editor.Select(issue.Start, issue.Length);
            editor.ScrollToCaret();
            wordLabel.Text = issue.Word;
            suggestions.Items.Clear();
            if (!string.IsNullOrEmpty(issue.Replacement)) suggestions.Items.Add(issue.Replacement);
            try
            {
                foreach (string suggestion in NativeSpellChecker.Suggest(issue.Word))
                    if (!suggestions.Items.Contains(suggestion)) suggestions.Items.Add(suggestion);
            }
            catch { }
            if (suggestions.Items.Count > 0) suggestions.SelectedIndex = 0;
            changeButton.Enabled = suggestions.Items.Count > 0;
        }

        void Next()
        {
            index++;
            ShowCurrent();
        }

        void IgnoreCurrent(bool all)
        {
            if (all && index < issues.Count) ignored.Add(issues[index].Word);
            Next();
        }

        void AddWord()
        {
            if (index >= issues.Count) return;
            try { NativeSpellChecker.AddToDictionary(issues[index].Word); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Dictionary", MessageBoxButtons.OK, MessageBoxIcon.Information); }
            IgnoreCurrent(true);
        }

        void Change()
        {
            if (index >= issues.Count || suggestions.SelectedItem == null) return;
            SpellingIssue issue = issues[index];
            string replacement = suggestions.SelectedItem.ToString();
            editor.Select(issue.Start, issue.Length);
            editor.SelectedText = replacement;
            int delta = replacement.Length - issue.Length;
            for (int i = index + 1; i < issues.Count; i++) issues[i].Start += delta;
            Next();
        }
    }
}
