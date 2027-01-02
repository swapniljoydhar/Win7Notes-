using System;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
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

        // The Georgia dialog title seven dialogs used to hand-roll line by line:
        // one family, one colour, one place to change if the look ever moves on.
        // Geometry defaults match the common header; pass x/y for the outliers.
        public static Label MakeDialogTitle(NotePalette palette, string text, float size = 16f,
            FontStyle style = FontStyle.Regular, int x = 16, int y = 6)
        {
            return new Label
            {
                Text = text,
                Font = new Font("Georgia", size, style),
                ForeColor = palette.Text,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(x, y)
            };
        }

        // The standard dialog button every dialog used to hand-roll: flat, 30px tall,
        // neutral by default, solid accent when primary. autoSize dialogs (About,
        // Calendar, Reminder) size to their caption with 10px side padding.
        public static Button MakeDialogButton(string text, NotePalette palette, bool primary, bool autoSize = false)
        {
            var button = new Button { Text = text, FlatStyle = FlatStyle.Flat, Height = 30, UseMnemonic = false };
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

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);

        sealed class ScrollThemeState
        {
            public bool Dark;
        }

        // Per-control binding so controls added after the initial call inherit
        // the current scrollbar mode, and so light mode can undo a live dark switch.
        static readonly ConditionalWeakTable<Control, ScrollThemeState> ScrollStates = new ConditionalWeakTable<Control, ScrollThemeState>();

        // Native scrollbars on ListBox, TreeView, RichTextBox and AutoScroll panels
        // ignore BackColor and stay bright in dark mode. Applying the Explorer dark
        // visual style to every control handle (and to handles created later) gives
        // them dark scrollbars; passing the light palette restores the standard look
        // after a live theme switch.
        public static void ApplyScrollbarTheme(Control root, NotePalette palette)
        {
            if (root == null || palette == null) return;
            ApplyScrollbarTheme(root, palette.Dark);
        }

        static void ApplyScrollbarTheme(Control control, bool dark)
        {
            if (control == null) return;
            ScrollThemeState state;
            if (!ScrollStates.TryGetValue(control, out state))
            {
                state = new ScrollThemeState();
                ScrollStates.Add(control, state);
                control.HandleCreated += delegate { ApplyWindowScrollbarTheme(control); };
                control.ControlAdded += delegate(object sender, ControlEventArgs e)
                {
                    ApplyScrollbarTheme(e.Control, state.Dark);
                };
            }
            state.Dark = dark;
            if (control.IsHandleCreated) ApplyWindowScrollbarTheme(control);
            foreach (Control child in control.Controls) ApplyScrollbarTheme(child, dark);
        }

        static void ApplyWindowScrollbarTheme(Control control)
        {
            try
            {
                if (control == null || control.IsDisposed || !control.IsHandleCreated) return;
                ScrollThemeState state;
                bool dark = ScrollStates.TryGetValue(control, out state) && state.Dark;
                SetWindowTheme(control.Handle, dark ? "DarkMode_Explorer" : null, null);
            }
            catch { }
        }

        // Ask DWM for a dark title bar on Windows 10 1809+ so dialogs match the
        // palette instead of showing a bright system frame. Older builds reject
        // the attribute and silently keep the system title bar; light mode
        // explicitly clears it when the theme swings back.
        public static void ApplyTitleBarTheme(Form form, NotePalette palette)
        {
            if (form == null || palette == null || !form.IsHandleCreated) return;
            try
            {
                int dark = palette.Dark ? 1 : 0;
                if (DwmSetWindowAttribute(form.Handle, 20, ref dark, Marshal.SizeOf(typeof(int))) != 0)
                    DwmSetWindowAttribute(form.Handle, 19, ref dark, Marshal.SizeOf(typeof(int)));
            }
            catch { }
        }
    }
}
