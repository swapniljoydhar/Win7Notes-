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

        // Modern neutral ramp (Windows 11 / Fluent family): greys carry the surfaces,
        // a white editor in light mode, and one blue accent does all the talking.
        // No gradients anywhere — depth comes from 1px borders and surface steps.
        public static NotePalette Create(bool dark)
        {
            return dark ? new NotePalette
            {
                Dark = true,
                Window = Color.FromArgb(24, 24, 24),
                Panel = Color.FromArgb(37, 37, 37),
                Editor = Color.FromArgb(30, 30, 30),
                Text = Color.FromArgb(232, 232, 232),
                Muted = Color.FromArgb(158, 158, 158),
                Accent = Color.FromArgb(77, 163, 255),
                Border = Color.FromArgb(58, 58, 58),
                Hover = Color.FromArgb(46, 46, 46),
                Selected = Color.FromArgb(38, 79, 120),
                AccentSoft = Color.FromArgb(27, 50, 77),
                Fault = Color.FromArgb(240, 110, 100)
            } : new NotePalette
            {
                Dark = false,
                Window = Color.FromArgb(238, 238, 238),
                Panel = Color.FromArgb(247, 247, 247),
                Editor = Color.FromArgb(255, 255, 255),
                Text = Color.FromArgb(31, 31, 31),
                Muted = Color.FromArgb(110, 110, 110),
                Accent = Color.FromArgb(0, 95, 184),
                Border = Color.FromArgb(224, 224, 224),
                Hover = Color.FromArgb(234, 234, 234),
                Selected = Color.FromArgb(214, 230, 245),
                AccentSoft = Color.FromArgb(219, 232, 245),
                Fault = Color.FromArgb(200, 38, 38)
            };
        }

        // Colour of text drawn on an Accent fill (near-black on the bright dark-mode
        // accent, white on the light-mode one). One definition for every primary button.
        public Color AccentForeground
        {
            get { return Dark ? Color.FromArgb(24, 24, 24) : Color.White; }
        }

        public void StyleAccentButton(Button button)
        {
            button.BackColor = Accent;
            button.ForeColor = AccentForeground;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = Accent;
            button.FlatAppearance.MouseOverBackColor = ControlPaint.Dark(Accent, 0.07f);
            button.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(Accent, 0.14f);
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
                    button.FlatStyle = FlatStyle.Flat;
                    if (button.DialogResult == DialogResult.OK)
                    {
                        // Primary action: solid accent fill, shading darker on hover/press.
                        StyleAccentButton(button);
                    }
                    else
                    {
                        button.BackColor = Panel;
                        button.ForeColor = Text;
                        button.FlatAppearance.BorderColor = Border;
                        button.FlatAppearance.MouseOverBackColor = Hover;
                        button.FlatAppearance.MouseDownBackColor = Selected;
                    }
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
