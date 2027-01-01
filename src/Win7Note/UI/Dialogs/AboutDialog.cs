using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Win7Note
{
    // Themed About box (Help > About), replacing the old MessageBox: app icon,
    // assembly version, tagline, feature summary, and a shortcuts shortcut.
    public sealed class AboutDialog : Form
    {
        readonly NotePalette palette;

        public AboutDialog(string version, NotePalette palette)
        {
            this.palette = palette ?? NotePalette.Create(false);

            Text = "About Win7Note";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(520, 410);
            BackColor = this.palette.Panel;
            ForeColor = this.palette.Text;
            Font = new Font("Segoe UI", 9f);

            var iconBox = new PictureBox
            {
                Location = new Point(22, 20),
                Size = new Size(64, 64),
                Image = DrawNoteIcon(64),
                TabStop = false
            };
            Controls.Add(iconBox);

            var title = new Label
            {
                Text = "Win7Note",
                Font = new Font("Georgia", 22f, FontStyle.Bold),
                ForeColor = this.palette.Text,
                AutoSize = true,
                Location = new Point(102, 18)
            };
            Controls.Add(title);

            var versionLabel = new Label
            {
                Text = "Version " + (string.IsNullOrWhiteSpace(version) ? "2.13.0" : version),
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = this.palette.Accent,
                AutoSize = true,
                Location = new Point(104, 58)
            };
            Controls.Add(versionLabel);

            var tagline = new Label
            {
                Text = "A lean desktop writing gadget and TOC notepad for novelists — your notes are real Markdown files in real folders, fully offline.",
                ForeColor = this.palette.Muted,
                AutoSize = false,
                Location = new Point(104, 86),
                Size = new Size(392, 44)
            };
            Controls.Add(tagline);

            var features = new Label
            {
                Text =
                    "• Frameless floating bar with snapping, pin toggle and tray docking\r\n" +
                    "• Tabs with atomic session recovery (crash-proof)\r\n" +
                    "• Clickable Markdown TOC, [[wiki links]], #tags, backlinks\r\n" +
                    "• Ctrl+P quick open across all your notebooks\r\n" +
                    "• Beat-sheet templates, character sheets, story bible\r\n" +
                    "• 5-pass revision checklist, word target & sprint timer\r\n" +
                    "• Rendered document view (F9) with clickable outline, Ctrl+J heading jump\r\n" +
                    "• Calendar & routines with alarms for your writing schedule\r\n" +
                    "• One-click backup, privacy blur, light/dark themes, spellcheck (F7)",
                ForeColor = this.palette.Text,
                Location = new Point(24, 152),
                Size = new Size(472, 158),
                AutoSize = false
            };
            Controls.Add(features);

            var copyright = new Label
            {
                Text = "Built with .NET Framework — fully offline, no telemetry.\r\n© 2026 Win7Note contributors  ·  MIT License",
                ForeColor = this.palette.Muted,
                Location = new Point(24, 318),
                Size = new Size(320, 34),
                AutoSize = false
            };
            Controls.Add(copyright);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 56, BackColor = this.palette.Panel };
            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = 280,
                Padding = new Padding(8, 12, 12, 8),
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = this.palette.Panel
            };
            var closeButton = MakeButton("Close", this.palette, true);
            closeButton.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            var shortcutsButton = MakeButton("Keyboard shortcuts", this.palette, false);
            shortcutsButton.Click += delegate
            {
                using (var dialog = new ShortcutsDialog(this.palette)) dialog.ShowDialog(this);
            };
            buttons.Controls.Add(closeButton);
            buttons.Controls.Add(shortcutsButton);
            footer.Controls.Add(buttons);
            Controls.Add(footer);
            AcceptButton = closeButton;
            CancelButton = closeButton;
        }

        static Button MakeButton(string text, NotePalette p, bool primary)
        {
            var button = new Button { Text = text, FlatStyle = FlatStyle.Flat, Height = 30, AutoSize = true, Padding = new Padding(10, 0, 10, 0) };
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

        static Bitmap DrawNoteIcon(int size)
        {
            var bmp = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float s = size / 256f;
                var cream = new SolidBrush(Color.FromArgb(250, 250, 250));
                var brown = new Pen(Color.FromArgb(112, 112, 112), 8f * s);
                var rect = new RectangleF(18 * s, 14 * s, 220 * s, 228 * s);
                float r = 22 * s;
                using (var path = new GraphicsPath())
                {
                    path.AddArc(rect.X, rect.Y, 2 * r, 2 * r, 180, 90);
                    path.AddArc(rect.Right - 2 * r, rect.Y, 2 * r, 2 * r, 270, 90);
                    path.AddArc(rect.Right - 2 * r, rect.Bottom - 2 * r, 2 * r, 2 * r, 0, 90);
                    path.AddArc(rect.X, rect.Bottom - 2 * r, 2 * r, 2 * r, 90, 90);
                    path.CloseFigure();
                    g.FillPath(cream, path);
                    g.DrawPath(brown, path);
                }
                using (var linePen = new Pen(Color.FromArgb(0, 95, 184), 13f * s))
                {
                    linePen.StartCap = LineCap.Round;
                    linePen.EndCap = LineCap.Round;
                    g.DrawLine(linePen, 52 * s, 84 * s, 204 * s, 84 * s);
                    g.DrawLine(linePen, 52 * s, 128 * s, 204 * s, 128 * s);
                    g.DrawLine(linePen, 52 * s, 172 * s, 168 * s, 172 * s);
                }
                cream.Dispose(); brown.Dispose();
            }
            return bmp;
        }
    }
}
