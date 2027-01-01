using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Win7Note
{
    public sealed class SessionData
    {
        public List<TabState> Tabs { get; set; }
        public int ActiveIndex { get; set; }
        public AppSettings Settings { get; set; }

        public SessionData()
        {
            Tabs = new List<TabState>();
            ActiveIndex = 0;
            Settings = new AppSettings();
        }
    }
}
