using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace Win7Note
{
    // Persists the desktop sticky notes (text, position, size, links) next to
    // the session file, in the same atomic style as the routines store.
    public static class StickyNoteStore
    {
        public const string FileName = "sticky-notes.json";

        public static string PathFor(string dataDirectory)
        {
            return Path.Combine(dataDirectory, FileName);
        }

        public static List<StickyNoteItem> Load(string dataDirectory)
        {
            string path = PathFor(dataDirectory);
            List<StickyNoteItem> loaded = TryRead(path);
            if (loaded == null) loaded = TryRead(path + ".bak");
            if (loaded == null) return new List<StickyNoteItem>();
            loaded.RemoveAll(delegate(StickyNoteItem item) { return item == null; });
            foreach (StickyNoteItem item in loaded)
            {
                if (string.IsNullOrEmpty(item.Id)) item.Id = Guid.NewGuid().ToString("N");
                if (item.Text == null) item.Text = "";
                if (item.LinkedFile == null) item.LinkedFile = "";
                if (item.Width < 170) item.Width = 230;
                if (item.Height < 110) item.Height = 170;
                if (item.Opacity <= 0.0 || item.Opacity > 1.0) item.Opacity = 1.0;
                if (item.Created == null) item.Created = "";
                if (item.Modified == null) item.Modified = "";
            }
            return loaded;
        }

        static List<StickyNoteItem> TryRead(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                return serializer.Deserialize<List<StickyNoteItem>>(File.ReadAllText(path));
            }
            catch { return null; }
        }

        public static void Save(string dataDirectory, List<StickyNoteItem> items)
        {
            Directory.CreateDirectory(dataDirectory);
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            SessionStore.WriteAtomic(PathFor(dataDirectory), serializer.Serialize(items ?? new List<StickyNoteItem>()));
        }
    }
}
