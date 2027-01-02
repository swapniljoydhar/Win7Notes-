using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Win7Note
{
    // Scrivener-style snapshots for the current chapter: take a point-in-time
    // copy before risky edits, restore any older copy (restoring auto-snapshots
    // the current text first). The caller performs the chosen action.
    // Form scaffolding comes from ThemedDialog.
    public sealed class SnapshotsDialog : ThemedDialog
    {
        readonly ListBox list;

        public string ActionType { get; private set; }
        public string SelectedSnapshotPath { get; private set; }

        public SnapshotsDialog(string chapterTitle, IList<SnapshotEntry> snapshots, NotePalette palette)
            : base(palette, "Chapter snapshots", new Size(520, 420), FormBorderStyle.FixedDialog)
        {
            MaximizeBox = false;
            MinimizeBox = false;

            var header = new Panel { Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Location = new Point(0, 0), Size = new Size(520, 64), BackColor = this.palette.Panel };
            header.Controls.Add(UIHelpers.MakeDialogTitle(this.palette, "Snapshots — " + (chapterTitle ?? ""), 15f));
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
                IntegralHeight = false,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 30
            };
            list.DrawItem += DrawItem;
            list.DoubleClick += delegate { ChooseRestore(); };
            if (snapshots != null)
            {
                foreach (SnapshotEntry entry in snapshots)
                {
                    var item = new ListBoxItem(entry);
                    list.Items.Add(item);
                }
            }
            if (list.Items.Count > 0) list.SelectedIndex = 0;
            Controls.Add(list);

            if (list.Items.Count == 0)
            {
                var empty = new Label
                {
                    Text = "No snapshots yet — take one before a risky edit",
                    ForeColor = this.palette.Muted,
                    BackColor = this.palette.Editor,
                    AutoSize = false,
                    Location = new Point(16, 80),
                    Size = new Size(486, 22),
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
                };
                Controls.Add(empty);
                empty.BringToFront();
            }

            var footer = new Panel { Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right, Location = new Point(0, 362), Size = new Size(520, 58), BackColor = this.palette.Panel };
            var snapshotButton = UIHelpers.MakeDialogButton("Snapshot current chapter", this.palette, false);
            snapshotButton.Size = new Size(168, 30);
            snapshotButton.Location = new Point(16, 13);
            snapshotButton.Click += delegate
            {
                ActionType = "snapshot";
                DialogResult = DialogResult.OK;
                Close();
            };
            var restoreButton = UIHelpers.MakeDialogButton("Restore selected…", this.palette, true);
            restoreButton.Size = new Size(132, 30);
            restoreButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            restoreButton.Location = new Point(ClientSize.Width - 242, 13);
            restoreButton.Click += delegate { ChooseRestore(); };
            restoreButton.Visible = list.Items.Count > 0;
            var closeButton = UIHelpers.MakeDialogButton("Close", this.palette, false);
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

        void DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= list.Items.Count) return;
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            using (var brush = new SolidBrush(selected ? palette.Selected : palette.Editor))
                e.Graphics.FillRectangle(brush, e.Bounds);
            if (selected)
            {
                using (var pen = new Pen(palette.Accent, 2f))
                    e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Top + 5, e.Bounds.Left, e.Bounds.Bottom - 5);
            }
            var textBounds = new Rectangle(e.Bounds.Left + 16, e.Bounds.Top, Math.Max(0, e.Bounds.Width - 32), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, list.Items[e.Index].ToString(), e.Font, textBounds,
                palette.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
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
    }
}
