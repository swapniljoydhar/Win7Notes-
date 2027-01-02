using System;
using System.Collections.Generic;
using System.IO;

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
            List<RoutineItem> loaded = JsonFileStore.LoadWithBackup<List<RoutineItem>>(PathFor(dataDirectory));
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

        public static void Save(string dataDirectory, List<RoutineItem> items)
        {
            JsonFileStore.SaveAtomic(PathFor(dataDirectory), items ?? new List<RoutineItem>());
        }
    }
}
