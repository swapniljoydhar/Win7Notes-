using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Win7Note
{
    // Images mid-writing: Insert image... (picker, Ctrl+Shift+I), Ctrl+V paste
    // of a clipboard image, and drag-and-drop of image files onto the editor.
    // The picture is filed under <notes>\attachments and the note carries a
    // standard Markdown reference; the reading view (F9) renders it inline.
    public sealed partial class NoteWindow
    {
        int hoverLinkIndex = -1;

        string CurrentNoteDirectory()
        {
            if (current != null && !string.IsNullOrEmpty(current.FilePath))
            {
                string dir = Path.GetDirectoryName(current.FilePath);
                if (!string.IsNullOrEmpty(dir)) return dir;
            }
            return settings.NotesFolder;
        }

        void EditorKeyDown(object sender, KeyEventArgs e)
        {
            if (documentViewOn) return;
            if (!e.Control || e.KeyCode != Keys.V) return;
            try
            {
                if (Clipboard.ContainsImage())
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    InsertClipboardImage();
                    return;
                }
                // Plain-text paste: the editor is a Markdown source view, so rich
                // RTF/HTML clipboard content must not sneak formatting objects or
                // picture placeholders into the document text.
                if (Clipboard.ContainsText(TextDataFormat.Text))
                {
                    string clip = Clipboard.GetText(TextDataFormat.Text);
                    if (clip != null)
                    {
                        e.Handled = true;
                        e.SuppressKeyPress = true;
                        // The clipboard string is already paid for; shoving a
                        // 100 MB paste into the RichTextBox is not (its internal
                        // per-character structures would hang/OOM the editor).
                        if (clip.Length > 4000000) ShowStatusMessage("That pasted text is too large to insert (over 4 million characters).");
                        else editor.SelectedText = clip;
                    }
                }
            }
            catch
            {
                // Clipboard locked by another app (clipboard managers, RDP):
                // leave the keystroke unhandled instead of error-dialoguing.
            }
        }

        void InsertClipboardImage()
        {
            try
            {
                using (Image image = Clipboard.GetImage())
                {
                    if (image == null) return;
                    if (!ImageAttachments.IsWithinPixelLimit(image.Width, image.Height))
                    {
                        ShowStatusMessage("That image is too large to insert (over 50 megapixels).");
                        return;
                    }
                    string dest = ImageAttachments.SaveImage(image, settings.NotesFolder, DateTime.Now);
                    InsertImageMarkdown(dest, "Pasted image");
                }
            }
            catch (Exception ex) { ShowStatusMessage("Could not insert the pasted image: " + ex.Message); }
        }

        void InsertImageFromPicker()
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = "Insert image into note";
                dialog.Filter = "Images (*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp)|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp|All files (*.*)|*.*";
                dialog.Multiselect = true;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                int inserted = 0;
                foreach (string file in dialog.FileNames)
                {
                    if (inserted >= 50) { ShowStatusMessage("Only the first 50 images were inserted — re-run to add more."); break; }
                    if (InsertImageFile(file)) inserted++;
                }
            }
            if (!documentViewOn) editor.Focus();
        }

        bool InsertImageFile(string sourcePath)
        {
            try
            {
                string dest = ImageAttachments.SaveImageFile(sourcePath, settings.NotesFolder, DateTime.Now);
                InsertImageMarkdown(dest, ImageAttachments.AltTextFor(sourcePath));
                return true;
            }
            catch (Exception ex)
            {
                ShowStatusMessage("Could not insert image: " + ex.Message);
                return false;
            }
        }

        void InsertImageMarkdown(string destPath, string alt)
        {
            string markdown = ImageAttachments.MarkdownFor(destPath, CurrentNoteDirectory(), alt);
            string text = editor.Text ?? "";
            int start = editor.SelectionStart;
            string insertion = (start > 0 && text[start - 1] != '\n' ? "\n" : "") + markdown + "\n\n";
            editor.SelectedText = insertion;
            if (documentViewOn) RenderDocumentView();
        }

        void HandleFileDrop(string[] paths)
        {
            if (TryInsertDroppedImages(paths)) return;
            bool allImages = paths.Length > 0;
            foreach (string p in paths)
                if (!ImageAttachments.IsImageFile(p)) { allImages = false; break; }
            // A pure-image drop that missed the editor is ignored rather than
            // opened as a text note (that would just be binary garbage).
            if (!allImages) OpenDroppedFiles(paths);
        }

        bool TryInsertDroppedImages(string[] paths)
        {
            if (documentViewOn || editor == null || !editor.Visible || paths == null || paths.Length == 0) return false;
            foreach (string p in paths)
                if (!ImageAttachments.IsImageFile(p)) return false;
            Point client = editor.PointToClient(Cursor.Position);
            if (!editor.ClientRectangle.Contains(client)) return false;
            editor.Focus();
            editor.SelectionStart = editor.GetCharIndexFromPosition(client);
            editor.SelectionLength = 0;
            int inserted = 0;
            foreach (string p in paths)
            {
                if (inserted >= 50) { ShowStatusMessage("Only the first 50 dropped images were inserted."); break; }
                if (InsertImageFile(p)) inserted++;
            }
            return true;
        }

        void EditorMouseClick(object sender, MouseEventArgs e)
        {
            if (documentViewOn) return;
            if ((ModifierKeys & Keys.Control) == 0) return;
            OpenMarkdownTargetAt(editor.GetCharIndexFromPosition(e.Location));
        }

        void EditorMouseMove(object sender, MouseEventArgs e)
        {
            if (documentViewOn) return;
            if ((ModifierKeys & Keys.Control) == 0)
            {
                if (editor.Cursor == Cursors.Hand) editor.Cursor = Cursors.Default;
                hoverLinkIndex = -1;
                return;
            }
            int index = editor.GetCharIndexFromPosition(e.Location);
            if (index == hoverLinkIndex) return; // cursor already reflects this char
            hoverLinkIndex = index;
            string target;
            bool isImage;
            editor.Cursor = MarkdownLinks.TryParseAt(editor.Text, index, out target, out isImage)
                ? Cursors.Hand
                : Cursors.Default;
        }

        // Shell-opening a path straight from note text is code execution if the
        // extension is executable (.exe/.bat/.lnk/...), so only inert types ever
        // open this way; anything else gets a refusal in the status bar.
        static bool IsSafeShellOpenTarget(string path)
        {
            if (ImageAttachments.IsImageFile(path)) return true;
            string ext = Path.GetExtension(path ?? "");
            return string.Equals(ext, ".pdf", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".rtf", StringComparison.OrdinalIgnoreCase);
        }

        void OpenMarkdownTargetAt(int index)
        {
            string target;
            bool isImage;
            if (!MarkdownLinks.TryParseAt(editor.Text ?? "", index, out target, out isImage)) return;
            try
            {
                // http/https/mailto only: Process.Start with any other scheme
                // invokes its registered protocol handler (msdt:, search-ms:,
                // custom apps) — code execution by Ctrl+click on a hostile note.
                if (MarkdownLinks.IsSafeExternalUrl(target))
                {
                    Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
                    return;
                }
                string local = ImageAttachments.ResolveImagePath(target, CurrentNoteDirectory());
                if (local == null) return;
                if (!isImage && File.Exists(local) && MarkdownLinks.IsNoteFile(local)) OpenFile(local);
                else if (IsSafeShellOpenTarget(local)) Process.Start(new ProcessStartInfo(local) { UseShellExecute = true });
                else ShowStatusMessage("Refusing to open that file from a link \u2014 only images, notes and PDFs open this way.");
            }
            catch { }
        }

        // Document view: appends the actual picture (scaled to the reading
        // width) and remembers where it landed so double-click can open it.
        // net472's RichTextBox has no SelectionImage API, so the picture goes in
        // as an RTF \pict PNG blip via SelectedRtf (no clipboard side effects).
        bool DocAppendImage(string target, int srcIndex)
        {
            // Passive rendering is scoped: F9 must not pull pictures from
            // outside the notebooks/own folder just because a note says so.
            string fullPath = ImageAttachments.ResolveImagePath(target, CurrentNoteDirectory(), settings.NotesFolder);
            if (fullPath == null || !File.Exists(fullPath)) return false;
            if (!ImageAttachments.IsAcceptableImageFileForRender(fullPath)) return false;
            try
            {
                using (var source = new Bitmap(fullPath))
                {
                    int maxWidth = Math.Max(160, (docView.ClientSize.Width > 0 ? docView.ClientSize.Width : 900) - 90);
                    Image display = source;
                    bool owned = false;
                    if (source.Width > maxWidth)
                    {
                        int height = Math.Max(1, (int)Math.Round(source.Height * (double)maxWidth / source.Width));
                        var resized = new Bitmap(maxWidth, height, PixelFormat.Format32bppArgb);
                        using (Graphics g = Graphics.FromImage(resized))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            g.DrawImage(source, new Rectangle(0, 0, maxWidth, height));
                        }
                        display = resized;
                        owned = true;
                    }
                    try
                    {
                        // Flatten onto the editor background: RTF pict ignores alpha.
                        using (var flat = new Bitmap(display.Width, display.Height, PixelFormat.Format24bppRgb))
                        using (Graphics g = Graphics.FromImage(flat))
                        {
                            g.Clear(palette.Editor);
                            g.DrawImage(display, new Rectangle(0, 0, display.Width, display.Height));
                            int at = docView.TextLength;
                            docView.SelectionStart = at;
                            docView.SelectionLength = 0;
                            docView.SelectedRtf = RtfImageFragment(flat);
                            docImagePaths[at] = fullPath;
                            int added = docView.TextLength - at;
                            for (int k = 0; k < added; k++) docMap.Add(srcIndex);
                            return true;
                        }
                    }
                    finally { if (owned) display.Dispose(); }
                }
            }
            catch { return false; }
        }

        static string RtfImageFragment(Image image)
        {
            byte[] bytes;
            using (var stream = new MemoryStream())
            {
                image.Save(stream, ImageFormat.Png);
                bytes = stream.ToArray();
            }
            var sb = new StringBuilder();
            sb.Append("{\\pict\\pngblip\n");
            for (int i = 0; i < bytes.Length; i++)
            {
                sb.Append(bytes[i].ToString("x2"));
                if ((i + 1) % 39 == 0) sb.Append('\n');
            }
            sb.Append("\n}");
            return sb.ToString();
        }

        void DocViewMouseDoubleClick(object sender, MouseEventArgs e)
        {
            if (docImagePaths.Count == 0) return;
            int index = docView.GetCharIndexFromPosition(e.Location);
            string path = null;
            foreach (KeyValuePair<int, string> pair in docImagePaths)
            {
                if (index == pair.Key) { path = pair.Value; break; }
            }
            if (path == null || !File.Exists(path) || !ImageAttachments.IsImageFile(path)) return;
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch { }
        }
    }
}
