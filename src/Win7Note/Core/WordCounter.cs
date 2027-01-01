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
    // Linear-time word count shared by the status bar, word target and tests.
    public static class WordCounter
    {
        public static int Count(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int count = 0;
            bool inWord = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool word = char.IsLetterOrDigit(c) || c == '_' || c == '\'';
                if (word)
                {
                    if (!inWord)
                    {
                        count++;
                        inWord = true;
                    }
                }
                else inWord = false;
            }
            return count;
        }
    }
}
