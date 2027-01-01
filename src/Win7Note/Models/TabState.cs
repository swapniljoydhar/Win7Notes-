using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Win7Note
{
    public sealed class TabState
    {
        public string Id { get; set; }
        public string FilePath { get; set; }
        public string ScratchTitle { get; set; }
        public string Text { get; set; }
        public bool Dirty { get; set; }
        public int SelectionStart { get; set; }
        public int SelectionLength { get; set; }
        public List<string> Tags { get; set; }

        public TabState()
        {
            Id = Guid.NewGuid().ToString("N");
            FilePath = "";
            ScratchTitle = "Untitled";
            Text = "";
            Dirty = false;
            SelectionStart = 0;
            SelectionLength = 0;
            Tags = new List<string>();
        }
    }
}
