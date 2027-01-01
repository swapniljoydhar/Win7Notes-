using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

namespace Win7Note
{
    // Images inserted into notes live as ordinary files in an "attachments"
    // folder at the notes root — so they ride along in backups and when the
    // notebook folder is moved/copied. Notes reference them with standard
    // Markdown image syntax: ![alt](attachments/20270102-153045-name.png).
    public static class ImageAttachments
    {
        public static readonly string[] Extensions = { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp" };

        public static bool IsImageFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string ext = Path.GetExtension(path);
            foreach (string known in Extensions)
                if (string.Equals(ext, known, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static string AttachmentsDirectory(string notesRoot)
        {
            return Path.Combine(notesRoot ?? "", "attachments");
        }

        public static string SaveImageFile(string sourcePath, string notesRoot, DateTime stamp)
        {
            string dir = AttachmentsDirectory(notesRoot);
            Directory.CreateDirectory(dir);
            string ext = Path.GetExtension(sourcePath).ToLowerInvariant();
            if (string.IsNullOrEmpty(ext)) ext = ".png";
            string dest = UniquePath(dir, stamp, SanitizeFileName(Path.GetFileNameWithoutExtension(sourcePath)), ext);
            File.Copy(sourcePath, dest, false);
            return dest;
        }

        public static string SaveImage(Image image, string notesRoot, DateTime stamp)
        {
            string dir = AttachmentsDirectory(notesRoot);
            Directory.CreateDirectory(dir);
            string dest = UniquePath(dir, stamp, "pasted-image", ".png");
            using (var stream = new FileStream(dest, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                image.Save(stream, ImageFormat.Png);
            return dest;
        }

        static string UniquePath(string dir, DateTime stamp, string safeName, string ext)
        {
            string baseName = stamp.ToString("yyyyMMdd-HHmmss") + "-" + safeName;
            string path = Path.Combine(dir, baseName + ext);
            int n = 2;
            while (File.Exists(path)) path = Path.Combine(dir, baseName + "-" + n++ + ext);
            return path;
        }

        public static string SanitizeFileName(string name)
        {
            var sb = new StringBuilder();
            bool lastWasDash = true; // also trims leading separators
            foreach (char c in (name ?? "").ToCharArray())
            {
                if (char.IsLetterOrDigit(c))
                {
                    sb.Append(c);
                    lastWasDash = false;
                }
                else if (!lastWasDash)
                {
                    sb.Append('-');
                    lastWasDash = true;
                }
                if (sb.Length >= 40) break;
            }
            string cleaned = sb.ToString().TrimEnd('-');
            return cleaned.Length > 0 ? cleaned : "image";
        }

        public static string AltTextFor(string sourcePath)
        {
            string raw = Path.GetFileNameWithoutExtension(sourcePath ?? "") ?? "";
            var sb = new StringBuilder();
            bool lastSpace = true;
            foreach (char c in raw.ToCharArray())
            {
                if (char.IsLetterOrDigit(c)) { sb.Append(c); lastSpace = false; }
                else if (!lastSpace) { sb.Append(' '); lastSpace = true; }
            }
            string alt = sb.ToString().Trim();
            return alt.Length > 0 ? alt : "image";
        }

        public static string MarkdownFor(string destPath, string noteDirectory, string alt)
        {
            string relative = Path.GetFileName(destPath);
            try
            {
                string basePath = Path.GetFullPath(string.IsNullOrEmpty(noteDirectory) ? "." : noteDirectory);
                if (!basePath.EndsWith(Path.DirectorySeparatorChar.ToString())
                    && !basePath.EndsWith(Path.AltDirectorySeparatorChar.ToString()))
                    basePath += Path.DirectorySeparatorChar;
                var baseUri = new Uri(basePath);
                var destUri = new Uri(Path.GetFullPath(destPath));
                relative = Uri.UnescapeDataString(baseUri.MakeRelativeUri(destUri).ToString());
            }
            catch { }
            relative = relative.Replace('\\', '/');
            var encoded = new StringBuilder();
            string[] segments = relative.Split('/');
            for (int i = 0; i < segments.Length; i++)
            {
                if (i > 0) encoded.Append('/');
                encoded.Append(Uri.EscapeDataString(segments[i]));
            }
            return "![" + CleanAlt(alt) + "](" + encoded + ")";
        }

        static string CleanAlt(string alt)
        {
            var sb = new StringBuilder();
            foreach (char c in (alt ?? "").ToCharArray())
            {
                if (c == '[' || c == ']' || c == '\r' || c == '\n') sb.Append(' ');
                else sb.Append(c);
            }
            string cleaned = sb.ToString().Trim();
            return cleaned.Length > 0 ? cleaned : "image";
        }

        // Resolves a Markdown image target to a local file path, or null for
        // remote/unsafe targets (those render as their alt text instead).
        public static string ResolveImagePath(string target, string noteDirectory)
        {
            if (string.IsNullOrWhiteSpace(target)) return null;
            string trimmed = target.Trim();
            if (trimmed.Length >= 2 && trimmed.StartsWith("<") && trimmed.EndsWith(">"))
                trimmed = trimmed.Substring(1, trimmed.Length - 2).Trim();
            if (trimmed.StartsWith("#")) return null;
            Uri uri;
            if (Uri.TryCreate(trimmed, UriKind.Absolute, out uri) && uri.IsAbsoluteUri)
            {
                if (uri.Scheme == "file") return uri.LocalPath;
                return null;
            }
            string decoded;
            try { decoded = Uri.UnescapeDataString(trimmed); } catch { decoded = trimmed; }
            try
            {
                if (Path.IsPathRooted(decoded)) return Path.GetFullPath(decoded);
                string baseDir = string.IsNullOrEmpty(noteDirectory) ? "." : noteDirectory;
                string local = decoded.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
                return Path.GetFullPath(Path.Combine(baseDir, local));
            }
            catch { return null; }
        }
    }
}
