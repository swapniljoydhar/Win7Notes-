using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Win7Note
{
    public static class SprintClock
    {
        public const int MinMinutes = 10;
        public const int MaxMinutes = 60;

        public static int ClampMinutes(int minutes)
        {
            if (minutes <= 0) return 25;
            return Math.Max(MinMinutes, Math.Min(MaxMinutes, minutes));
        }

        public static string Format(int seconds)
        {
            if (seconds < 0) seconds = 0;
            return (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
        }
    }
}
