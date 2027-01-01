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
    }
}
