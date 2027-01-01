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
    // Lean novel-writing helpers: Markdown templates, the 5-pass revision checklist and
    // the safe Markdown preview. Every long-lived file is saved atomically.
    public sealed class RevisionPass
    {
        public string Title { get; set; }
        public bool Done { get; set; }
        public string Notes { get; set; }

        public RevisionPass()
        {
            Title = "";
            Done = false;
            Notes = "";
        }
    }

    public sealed class RevisionChecklist
    {
        public List<RevisionPass> Passes { get; set; }

        public RevisionChecklist()
        {
            Passes = new List<RevisionPass>();
        }

        public static RevisionChecklist CreateDefault()
        {
            var list = new RevisionChecklist();
            list.Passes.Add(new RevisionPass { Title = "1 · Big picture — structure, stakes, arcs" });
            list.Passes.Add(new RevisionPass { Title = "2 · Scene flow — chapters, POV, continuity" });
            list.Passes.Add(new RevisionPass { Title = "3 · Character — motivation, dialogue, voice" });
            list.Passes.Add(new RevisionPass { Title = "4 · Line edit — clarity, rhythm, repetition" });
            list.Passes.Add(new RevisionPass { Title = "5 · Proofread — spelling, punctuation, format" });
            return list;
        }

        public int Completed
        {
            get
            {
                int done = 0;
                if (Passes != null) foreach (RevisionPass pass in Passes) if (pass != null && pass.Done) done++;
                return done;
            }
        }

        public string ToMarkdown()
        {
            var text = new StringBuilder();
            text.AppendLine("## Five-pass revision checklist");
            text.AppendLine();
            foreach (RevisionPass pass in Passes)
            {
                if (pass == null) continue;
                text.AppendLine("- [" + (pass.Done ? "x" : " ") + "] " + (pass.Title ?? ""));
                if (!string.IsNullOrWhiteSpace(pass.Notes))
                    foreach (string line in pass.Notes.Replace("\r\n", "\n").Split('\n'))
                        if (line.Trim().Length > 0) text.AppendLine("  - " + line.Trim());
            }
            return text.ToString();
        }
    }
}
