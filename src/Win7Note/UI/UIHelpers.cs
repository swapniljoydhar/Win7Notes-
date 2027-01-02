using System;
using System.Drawing;
using System.Windows.Forms;

namespace Win7Note
{
    // Shared UI helpers.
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

        // The standard dialog button every dialog used to hand-roll: flat, 30px tall,
        // neutral by default, solid accent when primary. autoSize dialogs (About,
        // Calendar, Reminder) size to their caption with 10px side padding.
        public static Button MakeDialogButton(string text, NotePalette palette, bool primary, bool autoSize = false)
        {
            var button = new Button { Text = text, FlatStyle = FlatStyle.Flat, Height = 30 };
            if (autoSize)
            {
                button.AutoSize = true;
                button.Padding = new Padding(10, 0, 10, 0);
            }
            button.FlatAppearance.BorderColor = palette.Border;
            button.FlatAppearance.MouseOverBackColor = palette.Hover;
            button.FlatAppearance.MouseDownBackColor = palette.Selected;
            if (primary) palette.StyleAccentButton(button);
            else
            {
                button.BackColor = palette.Panel;
                button.ForeColor = palette.Text;
            }
            return button;
        }
    }
}
