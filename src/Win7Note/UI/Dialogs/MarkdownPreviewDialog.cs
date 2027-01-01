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
    public sealed class MarkdownPreviewDialog : Form
    {
        readonly WebBrowser browser;

        public MarkdownPreviewDialog(string title, string markdown)
        {
            Text = "Preview — " + (title ?? "Note");
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(840, 700);
            MinimumSize = new Size(520, 400);
            ShowInTaskbar = false;
            browser = new WebBrowser
            {
                Dock = DockStyle.Fill,
                ScriptErrorsSuppressed = true,
                AllowWebBrowserDrop = false,
                IsWebBrowserContextMenuEnabled = false,
                WebBrowserShortcutsEnabled = false
            };
            browser.Navigating += delegate(object sender, WebBrowserNavigatingEventArgs e)
            {
                // Only the initial about:blank load is allowed; links never navigate inside the preview.
                if (!e.Url.AbsoluteUri.StartsWith("about:", StringComparison.OrdinalIgnoreCase)) e.Cancel = true;
            };
            browser.NewWindow += delegate(object sender, CancelEventArgs e) { e.Cancel = true; };
            Controls.Add(browser);
            browser.DocumentText = SafeMarkdown.ToHtml(markdown, title);
        }
    }
}
