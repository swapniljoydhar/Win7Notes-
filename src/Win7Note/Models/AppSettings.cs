using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Win7Note
{
    public sealed class AppSettings
    {
        public string Theme { get; set; }
        public string FontFamily { get; set; }
        public float FontSize { get; set; }
        public int FontStyle { get; set; }
        public bool WordWrap { get; set; }
        public bool ShowCounts { get; set; }
        public bool ShowSidebar { get; set; }
        public bool AutoCorrect { get; set; }
        public string NotesFolder { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int SidebarWidth { get; set; }
        public int FilesHeight { get; set; }
        public bool ShowBar { get; set; }
        public int BarX { get; set; }
        public int BarY { get; set; }
        public bool StartupDecided { get; set; }
        public bool AlwaysOnTop { get; set; }
        public bool IsMaximized { get; set; }
        public int SplitterDistanceMain { get; set; }
        public int SplitterDistanceSide { get; set; }
        public List<string> RecentFiles { get; set; }
        public bool ZenMode { get; set; }
        public bool FocusMode { get; set; }
        public List<string> PinnedTabIds { get; set; }
        public List<TaggedFileState> TaggedFiles { get; set; }
        public int WordTarget { get; set; }
        public int SprintMinutes { get; set; }
        public bool BarAlwaysOnTop { get; set; }
        public bool CloseToTray { get; set; }
        public bool TrayHintShown { get; set; }
        public bool ShowToolbar { get; set; }
        public bool TypewriterMode { get; set; }
        public bool RemindersEnabled { get; set; }
        public bool ReminderSound { get; set; }
        public bool ShowWriterZone { get; set; }
        public int DailyWordGoal { get; set; }
        public int ChapterWordTarget { get; set; }
        public bool FadeOtherParagraphs { get; set; }

        public AppSettings()
        {
            Theme = "System";
            FontFamily = "Georgia";
            FontSize = 11f;
            FontStyle = 0;
            WordWrap = true;
            ShowCounts = true;
            ShowSidebar = true;
            AutoCorrect = true;
            NotesFolder = "";
            X = 80;
            Y = 60;
            Width = 1100;
            Height = 720;
            SidebarWidth = 250;
            FilesHeight = 280;
            ShowBar = true;
            BarX = -1;
            BarY = -1;
            StartupDecided = false;
            AlwaysOnTop = false;
            IsMaximized = false;
            SplitterDistanceMain = 250;
            SplitterDistanceSide = 280;
            RecentFiles = new List<string>();
            ZenMode = false;
            FocusMode = false;
            PinnedTabIds = new List<string>();
            TaggedFiles = new List<TaggedFileState>();
            WordTarget = 50000;
            SprintMinutes = 25;
            BarAlwaysOnTop = true;
            CloseToTray = true;
            TrayHintShown = false;
            ShowToolbar = true;
            TypewriterMode = false;
            RemindersEnabled = true;
            ReminderSound = true;
            ShowWriterZone = false;
            DailyWordGoal = 500;
            ChapterWordTarget = 2000;
            FadeOtherParagraphs = false;
        }
    }
}
