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
    public static class RevisionStore
    {
        public const string FileName = "revision-checklist.json";

        public static string PathFor(string dataDirectory)
        {
            return Path.Combine(dataDirectory, FileName);
        }

        public static RevisionChecklist Load(string dataDirectory)
        {
            string path = PathFor(dataDirectory);
            RevisionChecklist loaded = TryRead(path);
            if (loaded == null) loaded = TryRead(path + ".bak");
            if (loaded == null || loaded.Passes == null || loaded.Passes.Count == 0) return RevisionChecklist.CreateDefault();
            loaded.Passes.RemoveAll(delegate(RevisionPass pass) { return pass == null; });
            if (loaded.Passes.Count == 0) return RevisionChecklist.CreateDefault();
            return loaded;
        }

        static RevisionChecklist TryRead(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                return serializer.Deserialize<RevisionChecklist>(File.ReadAllText(path));
            }
            catch { return null; }
        }

        public static void Save(string dataDirectory, RevisionChecklist checklist)
        {
            Directory.CreateDirectory(dataDirectory);
            var serializer = new JavaScriptSerializer();
            SessionStore.WriteAtomic(PathFor(dataDirectory), serializer.Serialize(checklist));
        }
    }
}
