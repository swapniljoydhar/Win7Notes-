using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Win7Note
{
    public static class InputPromptDialog
    {
        public static string Ask(IWin32Window owner, string title, string prompt, string initial, NotePalette palette)
        {
            NotePalette p = palette ?? NotePalette.Create(false);
            using (var form = new Form())
            {
                form.Text = title;
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.StartPosition = FormStartPosition.CenterParent;
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.ShowInTaskbar = false;
                form.ClientSize = new Size(420, 156);
                form.BackColor = p.Panel;
                form.ForeColor = p.Text;
                form.Font = new Font("Segoe UI", 9f);

                var label = new Label { Text = prompt, AutoSize = false, Bounds = new Rectangle(16, 14, 388, 36), ForeColor = p.Text };
                var box = new TextBox { Text = initial ?? "", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9.5f) };
                var frame = UIHelpers.FrameInput(box, p, new Padding(6, 5, 4, 4));
                frame.Bounds = new Rectangle(16, 56, 388, 28);

                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Bounds = new Rectangle(242, 108, 78, 28), FlatStyle = FlatStyle.Flat, BackColor = p.Panel, ForeColor = p.Text };
                ok.FlatAppearance.BorderColor = p.Border;
                ok.FlatAppearance.MouseOverBackColor = p.Hover;
                ok.FlatAppearance.MouseDownBackColor = p.Selected;
                var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Bounds = new Rectangle(326, 108, 78, 28), FlatStyle = FlatStyle.Flat, BackColor = p.Panel, ForeColor = p.Text };
                cancel.FlatAppearance.BorderColor = p.Border;
                cancel.FlatAppearance.MouseOverBackColor = p.Hover;
                cancel.FlatAppearance.MouseDownBackColor = p.Selected;

                form.Controls.AddRange(new Control[] { label, frame, ok, cancel });
                form.AcceptButton = ok;
                form.CancelButton = cancel;
                form.Shown += delegate { box.Focus(); box.SelectAll(); };
                return form.ShowDialog(owner) == DialogResult.OK ? box.Text.Trim() : null;
            }
        }
    }
}
