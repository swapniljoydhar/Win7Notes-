using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Win7Note
{
    public static class AutoCorrector
    {
        static readonly Dictionary<string, string> Corrections = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "teh", "the" }, { "recieve", "receive" }, { "recieved", "received" },
            { "adn", "and" }, { "taht", "that" }, { "thier", "their" },
            { "seperate", "separate" }, { "definately", "definitely" },
            { "occured", "occurred" }, { "untill", "until" }, { "wierd", "weird" },
            { "dont", "don't" }, { "cant", "can't" }, { "wont", "won't" },
            { "isnt", "isn't" }, { "doesnt", "doesn't" }, { "didnt", "didn't" }
        };

        public static string Correct(string word)
        {
            if (string.IsNullOrEmpty(word)) return null;
            string correction;
            if (!Corrections.TryGetValue(word, out correction)) return null;
            if (word.Length > 1 && word.ToUpperInvariant() == word) return correction.ToUpperInvariant();
            if (char.IsUpper(word[0])) return char.ToUpperInvariant(correction[0]) + correction.Substring(1);
            return correction;
        }
    }
}
