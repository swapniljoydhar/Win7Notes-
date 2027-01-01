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
    public static class BackupService
    {

        public static string BackupDirectory(string dataDirectory)
        {
            try
            {
                string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (!string.IsNullOrWhiteSpace(documents))
                    return Path.Combine(documents, "Win7Note Backups");
            }
            catch { }
            return Path.Combine(dataDirectory, "Backups");
        }

        // One-click zip of the notebooks folder (plus session and revision checklist).
        // Skips reparse points so a junction can never pull unrelated files into the backup.
        public static string CreateBackup(string notesFolder, string dataDirectory, string destinationDirectory, out int fileCount)
        {
            fileCount = 0;
            string root = PathSafety.NormalizeRoot(notesFolder);
            if (root.Length == 0 || !Directory.Exists(root)) throw new DirectoryNotFoundException("The notebooks folder does not exist.");
            string destination = string.IsNullOrWhiteSpace(destinationDirectory) ? BackupDirectory(dataDirectory) : destinationDirectory;
            Directory.CreateDirectory(destination);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string zipPath = Path.Combine(destination, "Win7Notes-backup-" + stamp + ".zip");
            int suffix = 2;
            while (File.Exists(zipPath)) zipPath = Path.Combine(destination, "Win7Notes-backup-" + stamp + "-" + suffix++ + ".zip");

            string temp = zipPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            string skipInsideNotes = "";
            if (PathSafety.IsWithin(root, destination, true)) skipInsideNotes = Path.GetFullPath(destination);
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
                {
                    int count = 0;
                    AddDirectory(archive, root, "notes", skipInsideNotes, ref count);
                    AddAppFile(archive, dataDirectory, "notepad-session.json", "app/notepad-session.json", ref count);
                    AddAppFile(archive, dataDirectory, "revision-checklist.json", "app/revision-checklist.json", ref count);
                    AddAppFile(archive, dataDirectory, "revision-checklists.json", "app/revision-checklists.json", ref count);
                    AddAppFile(archive, dataDirectory, "routines.json", "app/routines.json", ref count);
                    AddAppFile(archive, dataDirectory, "writing-activity.json", "app/writing-activity.json", ref count);
                    AddAppFile(archive, dataDirectory, "release-log.json", "app/release-log.json", ref count);
                    AddAppFile(archive, dataDirectory, "sticky-notes.json", "app/sticky-notes.json", ref count);
                    fileCount = count;
                }
                File.Move(temp, zipPath);
                return zipPath;
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch { }
            }
        }

        static void AddDirectory(ZipArchive archive, string directory, string entryPrefix, string skipDirectory, ref int count)
        {
            string[] files;
            try { files = Directory.GetFiles(directory); }
            catch { files = new string[0]; }
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (string file in files)
            {
                if (PathSafety.IsReparsePoint(file)) continue;
                try
                {
                    string entryName = entryPrefix + "/" + Path.GetFileName(file);
                    ZipArchiveEntry entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
                    using (Stream input = File.OpenRead(file))
                    using (Stream output = entry.Open()) input.CopyTo(output);
                    count++;
                }
                catch { }
            }
            string[] children;
            try { children = Directory.GetDirectories(directory); }
            catch { children = new string[0]; }
            Array.Sort(children, StringComparer.OrdinalIgnoreCase);
            foreach (string child in children)
            {
                if (PathSafety.IsReparsePoint(child)) continue;
                if (!string.IsNullOrEmpty(skipDirectory) && string.Equals(Path.GetFullPath(child), skipDirectory, StringComparison.OrdinalIgnoreCase)) continue;
                string name = Path.GetFileName(child);
                if (PathSafety.IsSkippedDirectory(name)) continue;
                AddDirectory(archive, child, entryPrefix + "/" + name, skipDirectory, ref count);
            }
        }

        static void AddAppFile(ZipArchive archive, string dataDirectory, string fileName, string entryName, ref int count)
        {
            try
            {
                string path = Path.Combine(dataDirectory ?? "", fileName);
                if (!File.Exists(path)) return;
                ZipArchiveEntry entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
                using (Stream input = File.OpenRead(path))
                using (Stream output = entry.Open()) input.CopyTo(output);
                count++;
            }
            catch { }
        }
    }
}
