using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace Win7Note
{
    // Persists the writer's routines (calendar + alarms) next to the session file.
    public static class RoutineStore
    {
        public const string FileName = "routines.json";

        public static string PathFor(string dataDirectory)
        {
            return Path.Combine(dataDirectory, FileName);
        }

        public static List<RoutineItem> Load(string dataDirectory)
        {
            string path = PathFor(dataDirectory);
            List<RoutineItem> loaded = TryRead(path);
            if (loaded == null) loaded = TryRead(path + ".bak");
            if (loaded == null) return new List<RoutineItem>();
            loaded.RemoveAll(delegate(RoutineItem item) { return item == null; });
            foreach (RoutineItem item in loaded)
            {
                if (string.IsNullOrEmpty(item.Id)) item.Id = Guid.NewGuid().ToString("N");
                if (item.DoneDates == null) item.DoneDates = new List<string>();
                if (item.FiredKeys == null) item.FiredKeys = new List<string>();
                if (item.Title == null) item.Title = "";
                if (item.Notes == null) item.Notes = "";
                if (item.Kind == null) item.Kind = "weekly";
                if (item.ExternalId == null) item.ExternalId = "";
            }
            return loaded;
        }

        static List<RoutineItem> TryRead(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                return serializer.Deserialize<List<RoutineItem>>(File.ReadAllText(path));
            }
            catch { return null; }
        }

        public static void Save(string dataDirectory, List<RoutineItem> items)
        {
            Directory.CreateDirectory(dataDirectory);
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            SessionStore.WriteAtomic(PathFor(dataDirectory), serializer.Serialize(items ?? new List<RoutineItem>()));
        }
    }
}
