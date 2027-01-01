using System;
using System.Collections.Generic;
using System.IO;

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
