using System;
using System.Globalization;

namespace Win7Note
{
    // One desktop sticky note (Win7 widget style): free text pinned anywhere
    // on the screen, optionally attached to a note file so it can open it.
    // Position/size/visibility persist across restarts.
    public sealed class StickyNoteItem
    {
        public string Id { get; set; }
        public string Text { get; set; }
        // Note this sticky opens (full path, or relative to the notebooks
        // folder with '/'), or "" when it is a free-floating reminder.
        public string LinkedFile { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public bool Visible { get; set; }
        public bool AlwaysOnTop { get; set; }
        // 1.0 = opaque; lower = ghost mode.
        public double Opacity { get; set; }
        // ISO-ish local timestamps (yyyy-MM-ddTHH:mm:ss).
        public string Created { get; set; }
        public string Modified { get; set; }

        public StickyNoteItem()
        {
            Id = Guid.NewGuid().ToString("N");
            Text = "";
            LinkedFile = "";
            X = -1;
            Y = -1;
            Width = 230;
            Height = 170;
            Visible = true;
            AlwaysOnTop = true;
            Opacity = 1.0;
            string now = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
            Created = now;
            Modified = now;
        }

        public static string StampNow()
        {
            return DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
        }

        public string FirstLine()
        {
            string text = (Text ?? "").Trim();
            if (text.Length == 0) return "";
            int nl = text.IndexOf('\n');
            return (nl >= 0 ? text.Substring(0, nl) : text).Trim();
        }

        public StickyNoteItem Clone()
        {
            return new StickyNoteItem
            {
                Id = Id,
                Text = Text ?? "",
                LinkedFile = LinkedFile ?? "",
                X = X,
                Y = Y,
                Width = Width,
                Height = Height,
                Visible = Visible,
                AlwaysOnTop = AlwaysOnTop,
                Opacity = Opacity,
                Created = Created ?? "",
                Modified = Modified ?? ""
            };
        }
    }
}
