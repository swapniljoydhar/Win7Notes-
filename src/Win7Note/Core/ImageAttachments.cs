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

        // A dropped/picked/pasted picture is decoded (and, in the reading view,
        // re-encoded into RTF) on the UI thread: without caps a hostile or
        // accidental mega-image (decompression bomb) hangs or OOMs the app.
        public const long MaxImageFileBytes = 64L * 1024 * 1024;
        public const long MaxImagePixels = 50000000L; // 50 megapixels

        public static bool IsWithinPixelLimit(int width, int height)
        {
            if (width <= 0 || height <= 0) return false;
            return (long)width * height <= MaxImagePixels;
        }

        // Pre-decode verdict for the reading view: refuse oversized files, and
        // (where the format is decodable here) images whose header claims more
        // pixels than we are willing to rasterize. Undecodable formats fall
        // through to the existing decode attempt, which alt-texts on failure.
        public static bool IsAcceptableImageFileForRender(string path)
        {
            try
            {
                if (new FileInfo(path).Length > MaxImageFileBytes) return false;
            }
            catch { return false; }
            try
            {
                using (Image probe = Image.FromFile(path))
                {
                    if (!IsWithinPixelLimit(probe.Width, probe.Height)) return false;
                }
            }
            catch { }
            return true;
        }

        static bool IsNetworkPath(string path)
        {
            return !string.IsNullOrEmpty(path) && (path.StartsWith("\\\\") || path.StartsWith("//"));
        }

        public static string SaveImageFile(string sourcePath, string notesRoot, DateTime stamp)
        {
            string dir = AttachmentsDirectory(notesRoot);
            Directory.CreateDirectory(dir);
            string ext = Path.GetExtension(sourcePath).ToLowerInvariant();
            if (string.IsNullOrEmpty(ext)) ext = ".png";
            if (new FileInfo(sourcePath).Length > MaxImageFileBytes)
                throw new InvalidOperationException("That image file is larger than 64 MB — too large to insert safely.");
            try
            {
                using (Image probe = Image.FromFile(sourcePath))
                {
                    if (!IsWithinPixelLimit(probe.Width, probe.Height))
                        throw new InvalidOperationException("That image is larger than 50 megapixels — too large to insert safely.");
                }
            }
            catch (InvalidOperationException) { throw; }
            catch { /* not decodable here (e.g. WebP on older Windows): copy proceeds, reading view alt-texts it */ }
            string dest = UniquePath(dir, stamp, SanitizeFileName(Path.GetFileNameWithoutExtension(sourcePath)), ext);
            File.Copy(sourcePath, dest, false);
            return dest;
        }

        public static string SaveImage(Image image, string notesRoot, DateTime stamp)
        {
            if (image == null) throw new ArgumentNullException("image");
            if (!IsWithinPixelLimit(image.Width, image.Height))
                throw new InvalidOperationException("That image is larger than 50 megapixels — too large to insert safely.");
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
                if (uri.Scheme != "file") return null;
                // file://server/share would make the reading view (or a viewer
                // launch) authenticate to a foreign SMB server (NTLM leak).
                return IsNetworkPath(uri.LocalPath) ? null : uri.LocalPath;
            }
            string decoded;
            try { decoded = Uri.UnescapeDataString(trimmed); } catch { decoded = trimmed; }
            try
            {
                if (Path.IsPathRooted(decoded))
                {
                    if (IsNetworkPath(decoded)) return null;
                    return Path.GetFullPath(decoded);
                }
                string baseDir = string.IsNullOrEmpty(noteDirectory) ? "." : noteDirectory;
                string local = decoded.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
                return Path.GetFullPath(Path.Combine(baseDir, local));
            }
            catch { return null; }
        }

        // Scoped variant for passive rendering (reading view): a note must not
        // be able to pull arbitrary local pictures (outside the notebooks
        // folder and outside its own folder) onto the screen just by being
        // opened in F9. Explicit Ctrl+click opens keep the unscoped resolve.
        public static string ResolveImagePath(string target, string noteDirectory, string notesRoot)
        {
            string resolved = ResolveImagePath(target, noteDirectory);
            if (resolved == null) return null;
            if (PathSafety.IsWithin(notesRoot, resolved, true)) return resolved;
            if (!string.IsNullOrEmpty(noteDirectory) && PathSafety.IsWithin(noteDirectory, resolved, true)) return resolved;
            return null;
        }
    }
}
