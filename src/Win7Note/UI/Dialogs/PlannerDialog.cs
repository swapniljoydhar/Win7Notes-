using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Win7Note
{
    // Novel planner: a Scrivener-style binder (volumes -> chapters -> scenes
    // with word counts, posting status and synopses) plus a corkboard of
    // chapter index cards. Double-click anything to open that chapter/scene.
    public sealed class PlannerDialog : Form
    {
        sealed class RowTag
        {
            public string Path;
            public int HeadingIndex;
        }

        readonly NotePalette palette;
        readonly List<Font> ownedFonts = new List<Font>();
        readonly ListView outlineList;
        readonly FlowLayoutPanel corkPanel;
        readonly Button outlineButton;
        readonly Button corkButton;
        RowTag corkSelection;

        public string SelectedPath { get; private set; }
        public int SelectedHeadingIndex { get; private set; }
        // "open" (default), "snapshot" or "schedule".
        public string SelectedAction { get; private set; }

        public PlannerDialog(ManuscriptOutline outline, NotePalette palette)
        {
            this.palette = palette ?? NotePalette.Create(false);
            SelectedHeadingIndex = -1;
            SelectedAction = "open";

            Text = "Novel planner — binder & corkboard";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            ShowInTaskbar = false;
            ClientSize = new Size(880, 560);
            MinimumSize = new Size(640, 420);
            BackColor = this.palette.Panel;
            ForeColor = this.palette.Text;
            Font = new Font("Segoe UI", 9f);

            var header = new Panel { Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Location = new Point(0, 0), Size = new Size(880, 64), BackColor = this.palette.Panel };
            header.Controls.Add(new Label { Text = "Novel planner", Font = new Font("Georgia", 16f), ForeColor = this.palette.Text, AutoSize = true, Location = new Point(16, 6) });
            header.Controls.Add(new Label { Text = "Binder outline and corkboard from your real files. Double-click a chapter or scene to open it there.", ForeColor = this.palette.Muted, AutoSize = true, Location = new Point(18, 38) });
            outlineButton = MakeButton("Binder outline", this.palette, false);
            outlineButton.Size = new Size(104, 30);
            outlineButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            outlineButton.Location = new Point(ClientSize.Width - 226, 17);
            outlineButton.Click += delegate { ShowOutline(); };
            header.Controls.Add(outlineButton);
            corkButton = MakeButton("Corkboard", this.palette, false);
            corkButton.Size = new Size(104, 30);
            corkButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            corkButton.Location = new Point(ClientSize.Width - 114, 17);
            corkButton.Click += delegate { ShowCorkboard(); };
            header.Controls.Add(corkButton);
            Controls.Add(header);

            outlineList = new ListView
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                Location = new Point(0, 64),
                Size = new Size(880, 440),
                View = View.Details,
                FullRowSelect = true,
                HideSelection = false,
                BorderStyle = BorderStyle.None,
                BackColor = this.palette.Editor,
                ForeColor = this.palette.Text
            };
            outlineList.Columns.Add("Chapter / scene", 290);
            outlineList.Columns.Add("Words", 70);
            outlineList.Columns.Add("Status", 170);
            outlineList.Columns.Add("Synopsis", 310);
            outlineList.DoubleClick += delegate { OpenTag(SelectedRowTag()); };
            if (outline != null)
            {
                foreach (OutlineVolume volume in outline.Volumes)
                {
                    var volumeItem = new ListViewItem(volume.Title + "  ·  " + volume.Chapters.Count + (volume.Chapters.Count == 1 ? " chapter" : " chapters") + "  ·  " + volume.Words.ToString("N0") + " words");
                    volumeItem.Font = OwnedFont(Font, FontStyle.Bold);
                    volumeItem.BackColor = this.palette.Panel;
                    outlineList.Items.Add(volumeItem);
                    foreach (OutlineChapter chapter in volume.Chapters)
                    {
                        var tag = new RowTag { Path = chapter.FullPath, HeadingIndex = -1 };
                        var chapterItem = new ListViewItem(chapter.Title);
                        chapterItem.Font = OwnedFont(Font, FontStyle.Bold);
                        chapterItem.SubItems.Add(chapter.Words.ToString("N0"));
                        chapterItem.SubItems.Add(StatusText(chapter));
                        chapterItem.SubItems.Add(chapter.Synopsis ?? "");
                        chapterItem.Tag = tag;
                        outlineList.Items.Add(chapterItem);
                        foreach (OutlineScene scene in chapter.Scenes)
                        {
                            var sceneItem = new ListViewItem("    " + scene.Title);
                            sceneItem.SubItems.Add(scene.Words.ToString("N0"));
                            sceneItem.SubItems.Add("");
                            sceneItem.SubItems.Add(scene.Synopsis ?? "");
                            sceneItem.Tag = new RowTag { Path = chapter.FullPath, HeadingIndex = scene.HeadingIndex };
                            outlineList.Items.Add(sceneItem);
                        }
                    }
                }
            }
            Controls.Add(outlineList);

            corkPanel = new FlowLayoutPanel
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                Location = new Point(0, 64),
                Size = new Size(880, 440),
                WrapContents = true,
                AutoScroll = true,
                BackColor = this.palette.Editor,
                Padding = new Padding(10),
                Visible = false
            };
            if (outline != null)
                foreach (OutlineChapter chapter in outline.Chapters)
                    corkPanel.Controls.Add(MakeCard(chapter));
            Controls.Add(corkPanel);
            corkPanel.BringToFront(); // overlaps the outline; shown one paints on top

            var footer = new Panel { Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right, Location = new Point(0, 504), Size = new Size(880, 56), BackColor = this.palette.Panel };
            var snapshotButton = MakeButton("Snapshot selected chapter", this.palette, false);
            snapshotButton.Size = new Size(172, 30);
            snapshotButton.Location = new Point(16, 13);
            snapshotButton.Click += delegate { ChooseAction("snapshot"); };
            footer.Controls.Add(snapshotButton);
            var scheduleButton = MakeButton("Schedule writing session…", this.palette, false);
            scheduleButton.Size = new Size(180, 30);
            scheduleButton.Location = new Point(196, 13);
            scheduleButton.Click += delegate { ChooseAction("schedule"); };
            footer.Controls.Add(scheduleButton);
            var openButton = MakeButton("Open", this.palette, true);
            openButton.Size = new Size(104, 30);
            openButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            openButton.Location = new Point(ClientSize.Width - 218, 13);
            openButton.Click += delegate { OpenTag(CurrentSelectionTag()); };
            var closeButton = MakeButton("Close", this.palette, false);
            closeButton.Size = new Size(96, 30);
            closeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            closeButton.Location = new Point(ClientSize.Width - 106, 13);
            closeButton.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            footer.Controls.Add(openButton);
            footer.Controls.Add(closeButton);
            Controls.Add(footer);
            AcceptButton = openButton;
            CancelButton = closeButton;

            ShowOutline();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (Font font in ownedFonts) font.Dispose();
                ownedFonts.Clear();
            }
            base.Dispose(disposing);
        }

        Font OwnedFont(Font baseFont, FontStyle style)
        {
            var font = new Font(baseFont, style);
            ownedFonts.Add(font);
            return font;
        }

        static string StatusText(OutlineChapter chapter)
        {
            var parts = new List<string>();
            if (chapter.Posted) parts.Add("Webnovel ✓");
            if (chapter.PatreonPosted) parts.Add("Patreon ✓");
            return string.Join(" · ", parts.ToArray());
        }

        void ShowOutline()
        {
            outlineList.Visible = true;
            corkPanel.Visible = false;
            SetToggle(outlineButton, true);
            SetToggle(corkButton, false);
        }

        void ShowCorkboard()
        {
            corkPanel.Visible = true;
            outlineList.Visible = false;
            SetToggle(corkButton, true);
            SetToggle(outlineButton, false);
            corkPanel.BringToFront();
        }

        void SetToggle(Button button, bool active)
        {
            button.BackColor = active ? palette.Accent : palette.Panel;
            button.ForeColor = active
                ? (palette.Dark ? Color.FromArgb(25, 24, 23) : Color.FromArgb(252, 250, 244))
                : palette.Text;
        }

        Panel MakeCard(OutlineChapter chapter)
        {
            var tag = new RowTag { Path = chapter.FullPath, HeadingIndex = -1 };
            var card = new Panel
            {
                Width = 196,
                Height = 132,
                Margin = new Padding(9),
                BackColor = palette.Panel,
                Tag = tag
            };
            card.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var pen = new Pen(palette.Border, 1f))
                    e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
            };
            var title = new Label
            {
                Text = chapter.Title,
                Font = OwnedFont(Font, FontStyle.Bold),
                ForeColor = palette.Text,
                AutoSize = false,
                AutoEllipsis = true,
                Location = new Point(10, 8),
                Size = new Size(176, 34)
            };
            card.Controls.Add(title);
            var meta = new Label
            {
                Text = chapter.Words.ToString("N0") + " words" + (StatusText(chapter).Length > 0 ? " · " + StatusText(chapter) : ""),
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = palette.Muted,
                AutoSize = false,
                AutoEllipsis = true,
                Location = new Point(10, 44),
                Size = new Size(176, 16)
            };
            card.Controls.Add(meta);
            var synopsis = new Label
            {
                Text = chapter.Synopsis ?? "",
                Font = new Font("Segoe UI", 9f),
                ForeColor = palette.Text,
                AutoSize = false,
                Location = new Point(10, 64),
                Size = new Size(176, 58)
            };
            card.Controls.Add(synopsis);
            AttachCardHandlers(card, tag);
            AttachCardHandlers(title, tag);
            AttachCardHandlers(meta, tag);
            AttachCardHandlers(synopsis, tag);
            return card;
        }

        void AttachCardHandlers(Control control, RowTag tag)
        {
            control.Click += delegate { corkSelection = tag; };
            control.DoubleClick += delegate { OpenTag(tag); };
        }

        RowTag SelectedRowTag()
        {
            if (outlineList.SelectedItems.Count == 0) return null;
            return outlineList.SelectedItems[0].Tag as RowTag;
        }

        RowTag CurrentSelectionTag()
        {
            return corkPanel.Visible ? corkSelection : SelectedRowTag();
        }

        void ChooseAction(string action)
        {
            RowTag tag = CurrentSelectionTag();
            if (tag == null || string.IsNullOrEmpty(tag.Path)) return;
            SelectedPath = tag.Path;
            SelectedHeadingIndex = tag.HeadingIndex;
            SelectedAction = action;
            DialogResult = DialogResult.OK;
            Close();
        }

        void OpenTag(RowTag tag)
        {
            if (tag == null || string.IsNullOrEmpty(tag.Path)) return;
            SelectedPath = tag.Path;
            SelectedAction = "open";
            SelectedHeadingIndex = tag.HeadingIndex;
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
