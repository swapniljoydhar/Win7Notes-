using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Win7Note
{
    // Every filesystem mutation in notebook space goes through these checks so a note name,
    // rename target or wiki-link can never escape the configured notes folder.
    public static class PathSafety
    {
        static readonly HashSet<string> ReservedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        public static string NormalizeRoot(string root)
        {
            if (string.IsNullOrWhiteSpace(root)) return "";
            try
            {
                string full = Path.GetFullPath(root.Trim());
                string pathRoot = Path.GetPathRoot(full);
                if (string.IsNullOrEmpty(pathRoot)) return "";
                while (full.Length > pathRoot.Length && (full.EndsWith("\\") || full.EndsWith("/")))
                    full = full.Substring(0, full.Length - 1);
                return full;
            }
            catch { return ""; }
        }

        public static bool IsWithin(string root, string candidate, bool allowRoot)
        {
            string normalizedRoot = NormalizeRoot(root);
            if (normalizedRoot.Length == 0 || string.IsNullOrWhiteSpace(candidate)) return false;
            string full;
            try { full = Path.GetFullPath(candidate); }
            catch { return false; }
            if (string.Equals(full, normalizedRoot, StringComparison.OrdinalIgnoreCase)) return allowRoot;
            string prefix = normalizedRoot + Path.DirectorySeparatorChar;
            return full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        // Returns a safe single path segment, or null when the name is empty, reserved,
        // contains separators/control characters, or ends in a dot/space.
        public static string SafeFileName(string name)
        {
            if (name == null) return null;
            name = name.Trim();
            if (name.Length == 0 || name == "." || name == "..") return null;
            if (name.EndsWith(".") || name.EndsWith(" ")) return null;
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
            if (name.IndexOf('/') >= 0 || name.IndexOf('\\') >= 0) return null;
            string stem = name;
            int dot = stem.IndexOf('.');
            if (dot >= 0) stem = stem.Substring(0, dot);
            if (ReservedNames.Contains(stem.TrimEnd())) return null;
            return name;
        }

        // Tool/VCS folders that never contain notes; shared by tree, wiki links, backup and quick open.
        public static bool IsSkippedDirectory(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return string.Equals(name, ".snapshots", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, ".git", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, ".svn", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, ".vs", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, ".idea", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "node_modules", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsReparsePoint(string path)
        {
            try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }
            catch { return false; }
        }
    }
}
