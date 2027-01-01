using System;
using System.Drawing;
using System.Windows.Forms;

namespace Win7Note
{
    public sealed class NotePalette
    {
        public bool Dark;
        public Color Window;
        public Color Panel;
        public Color Editor;
        public Color Text;
        public Color Muted;
        public Color Accent;
        public Color Border;
        public Color Hover;
        public Color Selected;
        public Color AccentSoft;
        public Color Fault;

        // One warm neutral ramp (cream paper and warm stone in light; warm ink in dark)
        // with a single amber accent. Nothing else carries hue.
        public static NotePalette Create(bool dark)
        {
            return dark ? new NotePalette
            {
                Dark = true,
                Window = Color.FromArgb(25, 24, 23),
                Panel = Color.FromArgb(33, 31, 28),
                Editor = Color.FromArgb(40, 37, 33),
                Text = Color.FromArgb(236, 231, 220),
                Muted = Color.FromArgb(163, 155, 139),
                Accent = Color.FromArgb(224, 165, 78),
                Border = Color.FromArgb(59, 54, 47),
                Hover = Color.FromArgb(48, 44, 39),
                Selected = Color.FromArgb(66, 56, 42),
                AccentSoft = Color.FromArgb(74, 62, 38),
                Fault = Color.FromArgb(224, 138, 117)
            } : new NotePalette
            {
                Dark = false,
                Window = Color.FromArgb(232, 227, 215),
                Panel = Color.FromArgb(242, 238, 228),
                Editor = Color.FromArgb(252, 250, 244),
                Text = Color.FromArgb(43, 39, 35),
                Muted = Color.FromArgb(110, 102, 90),
                Accent = Color.FromArgb(154, 90, 16),
                Border = Color.FromArgb(214, 206, 189),
                Hover = Color.FromArgb(234, 228, 213),
                Selected = Color.FromArgb(237, 225, 198),
                AccentSoft = Color.FromArgb(242, 229, 190),
                Fault = Color.FromArgb(179, 64, 46)
            };
        }

        public void StyleControls(Control root)
        {
            root.BackColor = Panel;
            root.ForeColor = Text;
            foreach (Control control in root.Controls)
            {
                if (control is TextBox || control is ListBox)
                {
                    control.BackColor = Editor;
                    control.ForeColor = Text;
                    if (control is TextBox) ((TextBox)control).BorderStyle = BorderStyle.FixedSingle;
                }
                else if (control is Button)
                {
                    var button = (Button)control;
                    button.BackColor = Panel;
                    button.ForeColor = Text;
                    button.FlatStyle = FlatStyle.Flat;
                    button.FlatAppearance.BorderColor = Border;
                    button.FlatAppearance.MouseOverBackColor = Hover;
                    button.FlatAppearance.MouseDownBackColor = Selected;
                }
                else if (control is CheckBox)
                {
                    var check = (CheckBox)control;
                    check.BackColor = Panel;
                    check.ForeColor = Text;
                    check.FlatStyle = FlatStyle.Flat;
                }
                else if (object.Equals(control.Tag, "input-frame") && control is Panel)
                {
                    // A one-pixel themed frame around a borderless TextBox.
                    control.BackColor = Border;
                    control.ForeColor = Text;
                }
                else
                {
                    control.BackColor = Panel;
                    control.ForeColor = control is Label ? Muted : Text;
                }
                if (control.HasChildren) StyleControls(control);
            }
        }
    }
}
