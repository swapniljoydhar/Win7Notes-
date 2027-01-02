using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Win7Note
{
    public sealed class SpellingIssue
    {
        public int Start;
        public int Length;
        public string Word;
        public string Replacement;
    }

    // Adapter for the Windows Spell Checking API (Windows 8+). Interface order and GUIDs
    // follow the public Windows SDK spellcheck.h; no Office or third-party dictionary needed.
    public static class NativeSpellChecker
    {
        static ISpellCheckerFactory factory;
        static ISpellChecker checker;

        static ISpellChecker Checker
        {
            get
            {
                if (checker != null) return checker;
                if (factory != null)
                {
                    // A previous attempt failed after creating the factory; release
                    // it instead of orphaning the COM object by overwriting it.
                    try { Marshal.FinalReleaseComObject(factory); } catch { }
                    factory = null;
                }
                Type type = Type.GetTypeFromCLSID(new Guid("7AB36653-1796-484B-BDFA-E74F1DB7C1DC"));
                factory = (ISpellCheckerFactory)Activator.CreateInstance(type);
                string language = CultureInfo.CurrentUICulture.Name;
                bool supported;
                factory.IsSupported(language, out supported);
                if (!supported || string.IsNullOrEmpty(language)) language = "en-US";
                factory.IsSupported(language, out supported);
                if (!supported) throw new NotSupportedException("No Windows spellchecking dictionary is installed for " + language + ". Add a language pack in Windows Settings, then try again.");
                factory.CreateSpellChecker(language, out checker);
                return checker;
            }
        }

        public static List<SpellingIssue> Check(string text)
        {
            var issues = new List<SpellingIssue>();
            if (string.IsNullOrWhiteSpace(text)) return issues;
            IEnumSpellingError errors = null;
            try
            {
                Checker.Check(text, out errors);
                while (true)
                {
                    ISpellingError error;
                    int hr = errors.Next(out error);
                    if (hr != 0 || error == null) break;
                    try
                    {
                        uint start, length;
                        error.GetStartIndex(out start);
                        error.GetLength(out length);
                        if (start <= int.MaxValue && length <= int.MaxValue && start + length <= text.Length)
                        {
                            int action;
                            error.GetCorrectiveAction(out action);
                            string replacement = "";
                            if (action == 2 || action == 3) error.GetReplacement(out replacement);
                            issues.Add(new SpellingIssue
                            {
                                Start = (int)start,
                                Length = (int)length,
                                Word = text.Substring((int)start, (int)length),
                                Replacement = replacement ?? ""
                            });
                        }
                    }
                    finally { Marshal.FinalReleaseComObject(error); }
                }
            }
            finally
            {
                if (errors != null) Marshal.FinalReleaseComObject(errors);
            }
            return issues;
        }

        public static List<string> Suggest(string word)
        {
            var suggestions = new List<string>();
            if (string.IsNullOrWhiteSpace(word)) return suggestions;
            IEnumString values = null;
            try
            {
                Checker.Suggest(word, out values);
                while (true)
                {
                    IntPtr value;
                    uint fetched;
                    int hr = values.Next(1, out value, out fetched);
                    if (hr != 0 || fetched == 0 || value == IntPtr.Zero) break;
                    try { suggestions.Add(Marshal.PtrToStringUni(value)); }
                    finally { Marshal.FreeCoTaskMem(value); }
                }
            }
            finally
            {
                if (values != null) Marshal.FinalReleaseComObject(values);
            }
            return suggestions;
        }

        public static void AddToDictionary(string word)
        {
            if (!string.IsNullOrWhiteSpace(word)) Checker.Add(word);
        }

        [ComImport]
        [Guid("8E018A9D-2415-4677-BF08-794EA61F94BB")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISpellCheckerFactory
        {
            void GetSupportedLanguages(out IEnumString value);
            void IsSupported([MarshalAs(UnmanagedType.LPWStr)] string languageTag, [MarshalAs(UnmanagedType.Bool)] out bool value);
            void CreateSpellChecker([MarshalAs(UnmanagedType.LPWStr)] string languageTag, out ISpellChecker value);
        }

        [ComImport]
        [Guid("B6FD0B71-E2BC-4653-8D05-F197E412770B")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISpellChecker
        {
            void GetLanguageTag([MarshalAs(UnmanagedType.LPWStr)] out string value);
            void Check([MarshalAs(UnmanagedType.LPWStr)] string text, out IEnumSpellingError value);
            void Suggest([MarshalAs(UnmanagedType.LPWStr)] string word, out IEnumString value);
            void Add([MarshalAs(UnmanagedType.LPWStr)] string word);
            void Ignore([MarshalAs(UnmanagedType.LPWStr)] string word);
            void AutoCorrect([MarshalAs(UnmanagedType.LPWStr)] string from, [MarshalAs(UnmanagedType.LPWStr)] string to);
            void GetOptionValue([MarshalAs(UnmanagedType.LPWStr)] string optionId, out byte value);
            void GetOptionIds(out IEnumString value);
            void GetId([MarshalAs(UnmanagedType.LPWStr)] out string value);
            void GetLocalizedName([MarshalAs(UnmanagedType.LPWStr)] out string value);
            void AddSpellCheckerChanged(IntPtr handler, out uint eventCookie);
            void RemoveSpellCheckerChanged(uint eventCookie);
            void GetOptionDescription([MarshalAs(UnmanagedType.LPWStr)] string optionId, out IntPtr value);
            void ComprehensiveCheck([MarshalAs(UnmanagedType.LPWStr)] string text, out IEnumSpellingError value);
        }

        [ComImport]
        [Guid("803E3BD4-2828-4410-8290-418D1D73C762")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEnumSpellingError
        {
            [PreserveSig]
            int Next(out ISpellingError value);
        }

        [ComImport]
        [Guid("B7C82D61-FBE8-4B47-9B27-6C0D2E0DE0A3")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISpellingError
        {
            void GetStartIndex(out uint value);
            void GetLength(out uint value);
            void GetCorrectiveAction(out int value);
            void GetReplacement([MarshalAs(UnmanagedType.LPWStr)] out string value);
        }

        [ComImport]
        [Guid("00000101-0000-0000-C000-000000000046")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEnumString
        {
            [PreserveSig]
            int Next(uint count, out IntPtr value, out uint fetched);
            void Skip(uint count);
            void Reset();
            void Clone(out IEnumString value);
        }
    }
}
