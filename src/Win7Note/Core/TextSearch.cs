using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Win7Note
{
    public static class TextSearch
    {
        public static int FindNext(string text, string query, int start, bool matchCase, bool backwards)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query)) return -1;
            StringComparison comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            if (backwards)
            {
                int at = Math.Min(Math.Max(-1, start), text.Length - 1);
                int found = at >= 0 ? text.LastIndexOf(query, at, comparison) : -1;
                if (found < 0) found = text.LastIndexOf(query, text.Length - 1, comparison);
                return found;
            }
            int from = Math.Min(Math.Max(0, start), text.Length);
            int index = from < text.Length ? text.IndexOf(query, from, comparison) : -1;
            if (index < 0) index = text.IndexOf(query, 0, comparison);
            return index;
        }

        public static string ReplaceAll(string text, string query, string replacement, bool matchCase, out int count)
        {
            count = 0;
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query)) return text;
            replacement = replacement ?? "";
            StringComparison comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            var result = new StringBuilder(text.Length);
            int position = 0;
            while (position < text.Length)
            {
                int found = text.IndexOf(query, position, comparison);
                if (found < 0) break;
                result.Append(text, position, found - position);
                result.Append(replacement);
                position = found + query.Length;
                count++;
            }
            if (count == 0) return text;
            result.Append(text, position, text.Length - position);
            return result.ToString();
        }
    }
}
