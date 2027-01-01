using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Win7Note
{
    // Scrivener-style snapshots for the current chapter: take a point-in-time
    // copy before risky edits, restore any older copy (restoring auto-snapshots
    // the current text first). The caller performs the chosen action.
    public sealed class SnapshotsDialog : Form
    {
        readonly NotePalette palette;
        readonly ListBox list;

        public string ActionType { get; private set; }
        public string SelectedSnapshotPath { get; private set; }

        public SnapshotsDialog(string chapterTitle, IList<SnapshotEntry> snapshots, NotePalette palette)
        {
            this.palette = palette ?? NotePalette.Create(false);

            Text = "Chapter snapshots";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(520, 420);
            BackColor = this.palette.Panel;
            ForeColor = this.palette.Text;
            Font = new Font("Segoe UI", 9f);

            var header = new Panel { Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Location = new Point(0, 0), Size = new Size(520, 64), BackColor = this.palette.Panel };
            header.Controls.Add(new Label { Text = "Snapshots — " + (chapterTitle ?? ""), Font = new Font("Georgia", 15f), ForeColor = this.palette.Text, AutoSize = true, Location = new Point(16, 6) });
            header.Controls.Add(new Label { Text = "Point-in-time copies of this chapter. Restoring auto-snapshots the current text first.", ForeColor = this.palette.Muted, AutoSize = true, Location = new Point(18, 38) });
            Controls.Add(header);

            list = new ListBox
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                Location = new Point(0, 64),
                Size = new Size(520, 298),
                BorderStyle = BorderStyle.None,
                BackColor = this.palette.Editor,
                ForeColor = this.palette.Text,
                IntegralHeight = false
            };
            list.DoubleClick += delegate { ChooseRestore(); };
            if (snapshots != null)
            {
                foreach (SnapshotEntry entry in snapshots)
                {
                    var item = new ListBoxItem(entry);
                    list.Items.Add(item);
                }
            }
            if (list.Items.Count == 0)
            {
                list.Items.Add("(no snapshots yet — take one before a risky edit)");
            }
            else
            {
                list.SelectedIndex = 0;
            }
            Controls.Add(list);

            var footer = new Panel { Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right, Location = new Point(0, 362), Size = new Size(520, 58), BackColor = this.palette.Panel };
            var snapshotButton = MakeButton("Snapshot current chapter", this.palette, false);
            snapshotButton.Size = new Size(168, 30);
            snapshotButton.Location = new Point(16, 13);
            snapshotButton.Click += delegate
            {
                ActionType = "snapshot";
                DialogResult = DialogResult.OK;
                Close();
            };
            var restoreButton = MakeButton("Restore selected…", this.palette, true);
            restoreButton.Size = new Size(132, 30);
            restoreButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            restoreButton.Location = new Point(ClientSize.Width - 242, 13);
            restoreButton.Click += delegate { ChooseRestore(); };
            var closeButton = MakeButton("Close", this.palette, false);
            closeButton.Size = new Size(96, 30);
            closeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            closeButton.Location = new Point(ClientSize.Width - 102, 13);
            closeButton.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            footer.Controls.Add(snapshotButton);
            footer.Controls.Add(restoreButton);
            footer.Controls.Add(closeButton);
            Controls.Add(footer);
            CancelButton = closeButton;
        }

        sealed class ListBoxItem
        {
            readonly SnapshotEntry entry;
            public ListBoxItem(SnapshotEntry entry) { this.entry = entry; }
            public SnapshotEntry Entry { get { return entry; } }
            public override string ToString()
            {
                return entry.Timestamp.ToString("MMM d, yyyy HH:mm") + "  ·  " + entry.Words.ToString("N0") + " words";
            }
        }

        void ChooseRestore()
        {
            var item = list.SelectedItem as ListBoxItem;
            if (item == null || item.Entry == null)
            {
                MessageBox.Show(this, "Select a snapshot first — or take a fresh snapshot of the current chapter.", "Chapter snapshots", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            ActionType = "restore";
            SelectedSnapshotPath = item.Entry.FullPath;
            DialogResult = DialogResult.OK;
            Close();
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
