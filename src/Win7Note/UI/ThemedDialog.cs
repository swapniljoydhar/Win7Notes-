using System;
using System.Drawing;
using System.Windows.Forms;

namespace Win7Note
{
    // Common form scaffolding for the themed dialogs: centered on the parent,
    // no taskbar presence, palette colours and the standard UI font. Each
    // dialog keeps its own layout, controls and behaviour — only the shell is
    // shared. Dialog-specific chrome (box buttons, KeyPreview, MinimumSize)
    // stays in the derived constructor, one line each.
    public class ThemedDialog : Form
    {
        protected readonly NotePalette palette;

        protected ThemedDialog(NotePalette palette, string title, Size clientSize,
            FormBorderStyle borderStyle = FormBorderStyle.Sizable)
        {
            this.palette = palette ?? NotePalette.Create(false);
            Text = title;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = borderStyle;
            ShowInTaskbar = false;
            ClientSize = clientSize;
            BackColor = this.palette.Panel;
            ForeColor = this.palette.Text;
            Font = new Font("Segoe UI", 9f);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UIHelpers.ApplyTitleBarTheme(this, palette);
            UIHelpers.ApplyScrollbarTheme(this, palette);
        }
    }
}