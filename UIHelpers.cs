using System;
using System.Drawing;
using System.Windows.Forms;

namespace Win7Note
{
    // Shared UI helpers to eliminate duplicated code across the project.
    public static class UIHelpers
    {
        // Wraps a borderless TextBox in a one-pixel themed Panel so the frame color follows the theme.
        // (A classic FixedSingle TextBox border is drawn with the system color and clashes in dark mode.)
        public static Control FrameInput(TextBox box, NotePalette palette, Padding padding)
        {
            box.BorderStyle = BorderStyle.None;
            box.BackColor = palette.Editor;
            box.ForeColor = palette.Text;
            var frame = new Panel
            {
                BackColor = palette.Border,
                Padding = padding,
                Margin = new Padding(0)
            };
            frame.Controls.Add(box);
            frame.Click += delegate { box.Focus(); };
            return frame;
        }

        // Creates a themed button with consistent flat styling.
        public static Button MakeButton(string text, NotePalette palette, EventHandler action, bool primary = false, int height = 29)
        {
            var btn = new Button { Text = text, AutoSize = true, Height = height, Margin = new Padding(4) };
            btn.Click += action;
            btn.FlatStyle = FlatStyle.Flat;
            if (primary)
            {
                btn.BackColor = palette.Accent;
                btn.ForeColor = palette.Dark ? Color.FromArgb(25, 24, 23) : Color.FromArgb(252, 250, 244);
                btn.FlatAppearance.BorderColor = palette.Accent;
                btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(Math.Min(255, palette.Accent.R + 15), Math.Min(255, palette.Accent.G + 15), Math.Min(255, palette.Accent.B + 15));
                btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(Math.Max(0, palette.Accent.R - 15), Math.Max(0, palette.Accent.G - 15), Math.Max(0, palette.Accent.B - 15));
            }
            else
            {
                btn.BackColor = palette.Panel;
                btn.ForeColor = palette.Text;
                btn.FlatAppearance.BorderColor = palette.Border;
                btn.FlatAppearance.MouseOverBackColor = palette.Hover;
                btn.FlatAppearance.MouseDownBackColor = palette.Selected;
            }
            return btn;
        }

        // Creates a themed checkbox with consistent styling.
        public static CheckBox MakeCheckBox(string text, NotePalette palette, Action<bool> onCheckedChanged = null)
        {
            var check = new CheckBox
            {
                Text = text,
                AutoSize = true,
                ForeColor = palette.Text,
                FlatStyle = FlatStyle.Flat,
                BackColor = palette.Panel
            };
            check.FlatAppearance.BorderColor = palette.Border;
            check.FlatAppearance.CheckedBackColor = palette.Selected;
            if (onCheckedChanged != null)
                check.CheckedChanged += delegate { onCheckedChanged(check.Checked); };
            return check;
        }

        // Creates a section header label with consistent styling.
        public static Label MakeSectionHeader(string text, NotePalette palette, int height = 32)
        {
            return new Label
            {
                Text = text,
                Dock = DockStyle.Top,
                Height = height,
                Padding = new Padding(12, 8, 8, 2),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = palette.Text,
                BackColor = palette.Panel
            };
        }
    }
}