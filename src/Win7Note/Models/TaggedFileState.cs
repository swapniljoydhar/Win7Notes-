using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Win7Note
{
    public sealed class TaggedFileState
    {
        public string FilePath { get; set; }
        public List<string> Tags { get; set; }

        public TaggedFileState()
        {
            FilePath = "";
            Tags = new List<string>();
        }
    }
}
