using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace Win7Note
{
    internal static class SelfTests
    {
        static readonly List<string> logLines = new List<string>();
        static string logFile;

        internal static bool Run(string logPath)
        {
            logFile = string.IsNullOrWhiteSpace(logPath) ? null : logPath;
            logLines.Clear();
            var tests = new KeyValuePair<string, Action>[]
            {
                new KeyValuePair<string, Action>("TOC positions and levels", TestToc),
                new KeyValuePair<string, Action>("TOC ignores code fences", TestTocCodeFences),
                new KeyValuePair<string, Action>("Find wraparound and case", TestFind),
                new KeyValuePair<string, Action>("Find match navigation", TestMatchNavigation),
                new KeyValuePair<string, Action>("Literal replace all", TestReplaceAll),
                new KeyValuePair<string, Action>("Autocorrect is conservative", TestAutoCorrect),
                new KeyValuePair<string, Action>("Session recovery round trip", TestSession),
                new KeyValuePair<string, Action>("Session backup fallback", TestSessionBackupFallback),
                new KeyValuePair<string, Action>("Dirty tab keeps disk baseline", TestDirtySavedText),
                new KeyValuePair<string, Action>("Null session tab tolerated", TestNullTabState),
                new KeyValuePair<string, Action>("Tab width fits strip", TestTabWidths),
                new KeyValuePair<string, Action>("Wiki link parsing", TestWikiLinks),
                new KeyValuePair<string, Action>("Wiki link on-disk resolution", TestWikiResolveOnDisk),
                new KeyValuePair<string, Action>("Tag round-trip", TestTags),
                new KeyValuePair<string, Action>("Inline #tags with fences and headings", TestInlineTags),
                new KeyValuePair<string, Action>("File tag persistence", TestFileTagPersistence),
                new KeyValuePair<string, Action>("Run-key command quoting", TestStartupCommand),
                new KeyValuePair<string, Action>("Windows spellchecker", TestSpelling),
                new KeyValuePair<string, Action>("Path traversal and reserved names rejected", TestPathSafety),
                new KeyValuePair<string, Action>("Markdown preview XSS blocked", TestSafeMarkdownXss),
                new KeyValuePair<string, Action>("Markdown preview renders safe syntax", TestSafeMarkdownRender),
                new KeyValuePair<string, Action>("Word counter and sprint clock", TestWordCountAndSprint),
                new KeyValuePair<string, Action>("Sprint session state machine", TestSprintSession),
                new KeyValuePair<string, Action>("Beat-sheet and character templates", TestTemplates),
                new KeyValuePair<string, Action>("Revision checklist atomic persistence", TestRevisionChecklist),
                new KeyValuePair<string, Action>("One-click zip backup", TestBackup),
                new KeyValuePair<string, Action>("First-run welcome file and close-to-tray default", TestFirstRunWelcome),
                new KeyValuePair<string, Action>("Quick-open fuzzy finder", TestFileFinder),
                new KeyValuePair<string, Action>("Palette v2 and toolbar/typewriter defaults", TestPaletteAndToolbarDefaults),
                new KeyValuePair<string, Action>("TOC upgrades: setext, chapters, clean titles", TestTocUpgrades),
                new KeyValuePair<string, Action>("Routine schedule maths and alarm due logic", TestRoutineScheduleLogic),
                new KeyValuePair<string, Action>("Routine store round trip", TestRoutineStoreRoundTrip),
                new KeyValuePair<string, Action>("Per-manuscript revision checklists", TestRevisionPerFile),
                new KeyValuePair<string, Action>("Template interlinking to Story Bible", TestTemplateInterlink),
                new KeyValuePair<string, Action>("Writing activity streaks, totals and store", TestWritingActivity),
                new KeyValuePair<string, Action>("Webnovel kit: stats, chapter page, posting text", TestWebNovelKit),
                new KeyValuePair<string, Action>("120k words / 20 tabs stress and instant TOC jump", TestStress120k),
                new KeyValuePair<string, Action>("Studio: Patreon stats, planner outline, snapshots, export", TestStudioCore),
                new KeyValuePair<string, Action>("ICS import: Google Calendar export to local routines", TestIcsImport),
                new KeyValuePair<string, Action>("ICS import hardening: VTIMEZONE, splits, BYSETPOS, quirks", TestIcsImportHardening),
                new KeyValuePair<string, Action>("ICS writer export: Patreon/Webnovel series, all-day span, commas", TestIcsImportWriterExport),
                new KeyValuePair<string, Action>("Desktop sticky notes store round trip", TestStickyNotes),
                new KeyValuePair<string, Action>("Modern neutral theme palettes", TestModernTheme),
                new KeyValuePair<string, Action>("Themed month view grid and navigation", TestMonthView),
                new KeyValuePair<string, Action>("Image attachments: save, reference, resolve", TestImageAttachments),
                new KeyValuePair<string, Action>("Markdown link-at-caret parsing", TestMarkdownLinks),
                new KeyValuePair<string, Action>("Hostile inputs: XSS, traversal, floods, bad dates", TestHostileInputs),
                new KeyValuePair<string, Action>("Dialog construction smoke (layout safe)", TestDialogConstruction)
            };
            bool passed = true;
            foreach (KeyValuePair<string, Action> test in tests)
            {
                try
                {
                    test.Value();
                    Log("PASS: " + test.Key);
                }
                catch (NotSupportedException ex)
                {
                    Log("SKIP: " + test.Key + " - " + ex.Message);
                }
                catch (Exception ex)
                {
                    passed = false;
                    Log("FAIL: " + test.Key + " - " + ex.Message);
                }
            }
            Log(passed ? "ALL TESTS PASSED" : "TESTS FAILED");
            if (logFile != null)
            {
                try
                {
                    string parent = Path.GetDirectoryName(logFile);
                    if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                    File.WriteAllLines(logFile, logLines.ToArray(), new UTF8Encoding(false));
                }
                catch { }
            }
            return passed;
        }

        static void Log(string line)
        {
            logLines.Add(line);
            try { Console.WriteLine(line); } catch { }
        }

        static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        static string TempDirectory(string label)
        {
            string directory = Path.Combine(Path.GetTempPath(), "win7note-" + label + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            return directory;
        }

        static void TestToc()
        {
            string text = "# Top\nbody\n  ## Child ##\n#NoHeading\n";
            List<TocEntry> entries = TocParser.Parse(text);
            Assert(entries.Count == 2, "Expected two headings, got " + entries.Count);
            Assert(entries[0].Title == "Top" && entries[0].Level == 1, "Top heading was parsed incorrectly");
            Assert(entries[1].Title == "Child" && entries[1].Level == 2, "Nested heading was parsed incorrectly");
            Assert(text.Substring(entries[0].Start, entries[0].Length) == "# Top", "First jump offset is wrong");
            Assert(text.Substring(entries[1].Start, entries[1].Length) == "## Child ##", "Second jump offset is wrong");
        }

        static void TestTocCodeFences()
        {
            string text = "# Real\n```md\n# Not a heading\n```\n## Also real\n~~~\n# Still code\n~~~\n";
            List<TocEntry> entries = TocParser.Parse(text);
            Assert(entries.Count == 2, "Fenced code headings must be ignored, got " + entries.Count);
            Assert(entries[0].Title == "Real" && entries[1].Title == "Also real", "Wrong headings after fence parsing");
            Assert(text.Substring(entries[1].Start, entries[1].Length) == "## Also real", "Jump offset wrong after fenced block");
        }

        static void TestFind()
        {
            string text = "One two ONE two";
            Assert(TextSearch.FindNext(text, "one", 0, false, false) == 0, "Forward find failed");
            Assert(TextSearch.FindNext(text, "one", 1, false, false) == 8, "Case-insensitive find failed");
            Assert(TextSearch.FindNext(text, "one", 9, false, false) == 0, "Forward wrap failed");
            Assert(TextSearch.FindNext("abc abc", "abc", 2, false, true) == 0, "Backward find failed");
            Assert(TextSearch.FindNext("abc abc", "abc", -1, false, true) == 4, "Backward wrap failed");
            Assert(TextSearch.FindNext(text, "one", 0, true, false) == -1, "Case-sensitive find failed");
        }

        static void TestMatchNavigation()
        {
            Assert(SearchMatchState.AdvanceMatchIndex(-1, 3, false, true) == 0, "First forward find must select first match");
            Assert(SearchMatchState.AdvanceMatchIndex(-1, 3, true, true) == 2, "First backward find must select last match");
            Assert(SearchMatchState.AdvanceMatchIndex(0, 3, false, false) == 1, "Forward navigation did not advance");
            Assert(SearchMatchState.AdvanceMatchIndex(0, 3, true, false) == 2, "Backward navigation did not wrap");
            var matches = new SearchMatchState();
            matches.Rebuild("one two one", "one", false);
            Assert(matches.Count == 2 && matches.PositionAt(0) == 0 && matches.PositionAt(1) == 8, "Rebuild scans all match positions");
            Assert(matches.IndexOf(8) == 1, "IndexOf finds a match position");
            matches.SetCurrent(1);
            Assert(matches.CurrentIndex == 1, "SetCurrent records the selection");
            matches.Clear();
            Assert(matches.Count == 0 && matches.CurrentIndex == -1, "Clear resets the state");
        }

        static void TestReplaceAll()
        {
            int count;
            string result = TextSearch.ReplaceAll("Cat cat $cat", "cat", "$5", false, out count);
            Assert(count == 3, "Expected three replacements, got " + count);
            Assert(result == "$5 $5 $$5", "Replacement was not literal: " + result);
            result = TextSearch.ReplaceAll("Cat cat", "cat", "x", true, out count);
            Assert(count == 1 && result == "Cat x", "Case-sensitive replace failed");
        }

        static void TestAutoCorrect()
        {
            Assert(AutoCorrector.Correct("teh") == "the", "Basic correction failed");
            Assert(AutoCorrector.Correct("Teh") == "The", "Capitalization was not preserved");
            Assert(AutoCorrector.Correct("TEH") == "THE", "Uppercase was not preserved");
            Assert(AutoCorrector.Correct("dont") == "don't", "Apostrophe correction failed");
            Assert(AutoCorrector.Correct("unknownword") == null, "Unknown words must not be changed");
        }

        static void TestSession()
        {
            string directory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "selftest-" + Guid.NewGuid().ToString("N"));
            try
            {
                var session = new SessionData();
                session.ActiveIndex = 0;
                session.Settings.Theme = "Dark";
                session.Settings.ShowWriterZone = true;
                session.Tabs.Add(new TabState
                {
                    ScratchTitle = "Scratch",
                    Text = "# Unsaved\nUnicode: হ্যালো 世界\nSecond line",
                    Dirty = true,
                    SelectionStart = 4,
                    SelectionLength = 7
                });
                SessionStore.Save(directory, session);
                SessionData restored = SessionStore.Load(directory);
                Assert(restored != null && restored.Tabs.Count == 1, "Session did not reload");
                Assert(restored.Tabs[0].Text == session.Tabs[0].Text, "Unsaved Unicode text changed");
                Assert(restored.Tabs[0].Dirty && restored.Tabs[0].SelectionLength == 7, "Dirty state or selection changed");
                Assert(restored.Settings.Theme == "Dark", "Settings did not reload");
                Assert(restored.Settings.ShowWriterZone, "Writer's Zone visibility did not round trip");
                Assert(restored.Settings.SprintMinutes == 25 && restored.Settings.WordTarget == 50000, "Novel defaults missing from restored settings");
                Assert(restored.Settings.CloseToTray, "Close-to-tray must default on for this tray app");
                Assert(restored.Settings.ShowToolbar && !restored.Settings.TypewriterMode, "Toolbar must default on and typewriter off after round trip");
                Assert(restored.Settings.RemindersEnabled && restored.Settings.ReminderSound, "Reminder defaults must round trip");
                string note = Path.Combine(directory, "note.md");
                SessionStore.WriteAtomic(note, "first");
                SessionStore.WriteAtomic(note, "second");
                Assert(File.ReadAllText(note) == "second", "Atomic note write failed");
                Assert(File.Exists(note + ".bak"), "Previous note backup was not kept");
                Assert(File.ReadAllText(note + ".bak") == "first", "Backup must hold previous content");
                string[] leftovers = Directory.GetFiles(directory, "*.tmp");
                Assert(leftovers.Length == 0, "Atomic writes left temp files behind");
            }
            finally
            {
                try { if (Directory.Exists(directory)) Directory.Delete(directory, true); } catch { }
            }
        }

        static void TestSessionBackupFallback()
        {
            string directory = Path.Combine(Path.GetTempPath(), "win7note-backup-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(directory);
                var session = new SessionData();
                session.Tabs.Add(new TabState { ScratchTitle = "Recovered", Text = "safe" });
                SessionStore.Save(directory, session);
                string path = Path.Combine(directory, "notepad-session.json");
                File.Copy(path, path + ".bak", true);
                File.WriteAllText(path, "{invalid json");
                SessionData loaded = SessionStore.Load(directory);
                Assert(loaded != null && loaded.Tabs.Count == 1 && loaded.Tabs[0].ScratchTitle == "Recovered", "Corrupt primary session must recover from .bak");
            }
            finally
            {
                try { Directory.Delete(directory, true); } catch { }
            }
        }

        static void TestDirtySavedText()
        {
            string path = Path.Combine(Path.GetTempPath(), "win7note-test-" + Guid.NewGuid().ToString("N") + ".md");
            try
            {
                File.WriteAllText(path, "on disk");
                var state = new TabState { FilePath = path, Text = "edited", Dirty = true };
                NoteDocument doc = NoteDocument.FromState(state, true);
                Assert(doc.Dirty, "Dirty flag must survive restore");
                Assert(doc.Text == "edited", "Edited text must survive restore");
                Assert(doc.SavedText == "on disk", "Dirty file tabs must keep the on-disk baseline, got: " + doc.SavedText);
                doc.Text = "on disk";
                Assert(doc.Text == doc.SavedText, "Reverting to disk content must compare clean");
            }
            finally
            {
                try { File.Delete(path); } catch { }
            }
        }

        static void TestNullTabState()
        {
            Assert(NoteDocument.FromState(null, true) == null, "Null JSON tab entries must not crash recovery");
        }

        static void TestTabWidths()
        {
            Assert(NoteTabStrip.ComputeTabWidth(0, 1000) == 170, "Empty strip keeps full tab width");
            Assert(NoteTabStrip.ComputeTabWidth(3, 1000) == 170, "Few tabs keep full width");
            Assert(NoteTabStrip.ComputeTabWidth(10, 1000) == 100, "Tabs shrink to fit, got " + NoteTabStrip.ComputeTabWidth(10, 1000));
            Assert(NoteTabStrip.ComputeTabWidth(30, 1000) == 84, "Tabs stop at the readable minimum");
        }

        static void TestWikiLinks()
        {
            string text = "See [[Getting Started]] and [[Advanced Usage|the guide]] for more.";
            var matches = WikiLinks.Pattern.Matches(text);
            Assert(matches.Count == 2, "Expected 2 wiki links, got " + matches.Count);
            Assert(WikiLinks.NormalizeTarget(matches[0].Groups[1].Value) == "Getting Started", "First link target mismatch");
            Assert(WikiLinks.NormalizeTarget(matches[1].Groups[1].Value) == "Advanced Usage", "Alias must be stripped from target");
            Assert(WikiLinks.DisplayText(matches[1].Groups[1].Value) == "the guide", "Alias must be used as display text");
            var doc = new NoteDocument { Text = "[[Mira]] [[Mira#Backstory|her past]]" };
            doc.ParseLinks();
            Assert(doc.OutgoingLinks.Count == 2 && doc.OutgoingLinks[0].Target == "Mira" && doc.OutgoingLinks[1].Target == "Mira",
                "NoteDocument link parsing must normalize aliases and anchors");
        }

        static void TestWikiResolveOnDisk()
        {
            string root = TempDirectory("wiki");
            try
            {
                Directory.CreateDirectory(Path.Combine(root, "Characters", "Family"));
                SessionStore.WriteAtomic(Path.Combine(root, "Characters", "Family", "Mira.md"), "# Mira\n");
                SessionStore.WriteAtomic(Path.Combine(root, "Places", "Harbor.txt"), "Harbor\n");
                string found = WikiLinks.ResolveOnDisk(root, "Mira");
                Assert(found != null && found.EndsWith("Mira.md", StringComparison.OrdinalIgnoreCase), "Wiki link must resolve notes in nested folders");
                Assert(WikiLinks.ResolveOnDisk(root, "Mira#Backstory") == found, "Anchor must be ignored when resolving");
                Assert(WikiLinks.ResolveOnDisk(root, "Mira|she") == found, "Alias must be ignored when resolving");
                Assert(WikiLinks.ResolveOnDisk(root, "Harbor") != null, "Wiki link must resolve .txt notes");
                Assert(WikiLinks.ResolveOnDisk(root, "..\\Secret") == null, "Traversal targets must not resolve");
                Assert(WikiLinks.ResolveOnDisk(root, "Missing") == null, "Unknown notes must not resolve");
                Assert(!WikiLinks.IsSafeTitle("CON") && !WikiLinks.IsSafeTitle("a/b") && !WikiLinks.IsSafeTitle(" "), "Unsafe wiki titles must be rejected");
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        static void TestTags()
        {
            var doc = new NoteDocument { Tags = new List<string> { "work", "urgent" } };
            var state = doc.ToState();
            Assert(state.Tags.Count == 2, "Tags must round-trip, got " + state.Tags.Count);
            Assert(state.Tags[0] == "work" && state.Tags[1] == "urgent", "Tag content mismatch");
        }

        static void TestInlineTags()
        {
            string text = "# Heading #notATag\n\nA scene with #mystery and #Act-2/day and #Mystery again.\n" +
                          "Email a#b is not a tag. ## Subheading\n```\n#code #fenced\n```\n";
            List<string> tags = TagParser.ExtractInlineTags(text);
            Assert(tags.Count == 2, "Expected #mystery and #Act-2/day, got " + string.Join(", ", tags.ToArray()));
            Assert(tags[0] == "mystery" && tags[1] == "Act-2/day", "Inline tag contents wrong");
            var doc = new NoteDocument { Tags = new List<string> { "manual", "mystery" }, Text = text };
            List<string> all = doc.AllTags();
            Assert(all.Count == 3 && all[0] == "manual" && all[1] == "mystery" && all[2] == "Act-2/day", "Manual and inline tags must merge without duplicates");
            Assert(TagParser.Matches(all, "ACT-2"), "Tag filter must be case-insensitive partial match");
            Assert(!TagParser.Matches(all, "horror"), "Tag filter must reject non-matching tags");
        }

        static void TestFileTagPersistence()
        {
            string directory = Path.Combine(Path.GetTempPath(), "win7note-tag-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(directory);
                var session = new SessionData();
                session.Settings.TaggedFiles.Add(new TaggedFileState
                {
                    FilePath = @"G:\notes\work.md",
                    Tags = new List<string> { "work", "urgent" }
                });
                SessionStore.Save(directory, session);
                SessionData loaded = SessionStore.Load(directory);
                Assert(loaded.Settings.TaggedFiles.Count == 1, "Tagged file metadata must survive session serialization");
                Assert(loaded.Settings.TaggedFiles[0].Tags.Count == 2 && loaded.Settings.TaggedFiles[0].Tags[1] == "urgent", "File tags changed after round trip");
            }
            finally
            {
                try { Directory.Delete(directory, true); } catch { }
            }
        }

        static void TestStartupCommand()
        {
            string command = StartupRegistrar.CommandFor(@"G:\my dir\Win7Note.exe");
            Assert(command == "\"G:\\my dir\\Win7Note.exe\" --tray", "Run command must quote the path and pass --tray");
            string custom = StartupRegistrar.CommandFor(@"G:\my dir\Win7Note.exe", @"G:\notes data");
            Assert(custom == "\"G:\\my dir\\Win7Note.exe\" --tray --data-dir \"G:\\notes data\"", "Custom data directory must survive startup registration");
        }

        static void TestSpelling()
        {
            List<SpellingIssue> issues = NativeSpellChecker.Check("This is teh.");
            Assert(issues.Count > 0, "Windows dictionary did not detect the misspelling");
            bool found = false;
            foreach (SpellingIssue issue in issues)
                if (issue.Word.Equals("teh", StringComparison.OrdinalIgnoreCase)) found = true;
            Assert(found, "Expected spelling issue for 'teh'");
            Assert(NativeSpellChecker.Suggest("teh").Count > 0, "No spelling suggestions returned");
        }

        static void TestPathSafety()
        {
            string root = Path.Combine(Path.GetTempPath(), "win7note-root");
            Assert(PathSafety.SafeFileName("Chapter 1.md") == "Chapter 1.md", "Normal file name must pass");
            Assert(PathSafety.SafeFileName("Mira - Character Sheet.md") != null, "Characters like spaces and hyphens must pass");
            Assert(PathSafety.SafeFileName("evil.md ") == "evil.md", "Trailing spaces must be trimmed, not kept");
            string[] rejected = { null, "", " ", ".", "..", "..\\evil.md", "../evil.md", "sub/evil.md", "sub\\evil.md",
                "CON", "con.md", "NUL.txt", "COM1.md", "LPT9", "evil.md.", "bad:name.md", "question?.md", "a\u0001b.md" };
            foreach (string name in rejected)
                Assert(PathSafety.SafeFileName(name) == null, "Unsafe name should be rejected: " + (name ?? "<null>"));
            Assert(PathSafety.IsWithin(root, Path.Combine(root, "sub", "note.md"), false), "Child paths must be inside root");
            Assert(PathSafety.IsWithin(root, root, true), "Root must be allowed when allowRoot is true");
            Assert(!PathSafety.IsWithin(root, root, false), "Root must not be allowed when allowRoot is false");
            Assert(!PathSafety.IsWithin(root, root + "\\..\\evil.md", false), "Parent traversal must be rejected");
            Assert(!PathSafety.IsWithin(root, root + "-sibling\\evil.md", false), "Prefix-sibling folder must be rejected");
            Assert(!PathSafety.IsWithin(root, @"C:\Windows\System32\drivers\etc\hosts", false), "Arbitrary absolute paths must be rejected");
            Assert(!PathSafety.IsWithin("", root, true), "Empty root must reject everything");
        }

        static void TestSafeMarkdownXss()
        {
            string[] payloads =
            {
                "<script>alert('xss')</script>",
                "<img src=x onerror=alert(1)>",
                "<svg/onload=alert(1)>",
                "[click](javascript:alert(1))",
                "[click](JaVaScRiPt:alert(1))",
                "[click](data:text/html;base64,PHNjcmlwdD5hbGVydCgxKTwvc2NyaXB0Pg==)",
                "[click](vbscript:msgbox(1))",
                "[click](file:///C:/Windows/win.ini)",
                "[click](http://example.com\" onmouseover=\"alert(1))",
                "[click](https://ok.example/\" onclick=\"alert(1))",
                "[[<script>alert(1)</script>]]",
                "```\n</code></pre><script>alert(1)</script>\n```",
                "<a href=\"javascript:alert(1)\">raw</a>",
                "<iframe src=\"javascript:alert(1)\"></iframe>",
                "**<script>x</script>**",
                "`<img src=x onerror=alert(1)>`"
            };
            foreach (string payload in payloads)
            {
                string html = SafeMarkdown.ToHtml(payload, "<script>title</script>");
                string lower = html.ToLowerInvariant();
                int bodyStart = lower.IndexOf("<body>", StringComparison.Ordinal);
                int bodyEnd = lower.LastIndexOf("</body>", StringComparison.Ordinal);
                string body = bodyStart >= 0 && bodyEnd > bodyStart ? lower.Substring(bodyStart + 6, bodyEnd - bodyStart - 6) : lower;
                // Raw angle brackets must be encoded, so only our generated tags can appear in "body".
                var tags = new Regex(@"<[^>]*>");
                foreach (Match tag in tags.Matches(body))
                {
                    string t = tag.Value;
                    bool generated = t == "<p>" || t == "</p>" || t == "<hr>" || t == "<br>" || t == "<pre>" || t == "</pre>" ||
                        t == "<code>" || t == "</code>" || t == "<strong>" || t == "</strong>" || t == "<em>" || t == "</em>" ||
                        t == "<del>" || t == "</del>" || t == "<blockquote>" || t == "</blockquote>" || t == "</span>" ||
                        t == "<ul>" || t == "</ul>" || t == "<ol>" || t == "</ol>" || t == "<li>" || t == "</li>" ||
                        Regex.IsMatch(t, @"^</?h[1-6]>$") || t.StartsWith("<span class=\"image-alt\">") || t.StartsWith("<span class=\"wikilink\">");
                    if (t.StartsWith("<a ")) generated = t.StartsWith("<a href=\"https://") || t.StartsWith("<a href=\"http://") || t.StartsWith("<a href=\"mailto:");
                    if (t.StartsWith("<input ")) generated = t == "<input type=\"checkbox\" disabled>" || t == "<input type=\"checkbox\" disabled checked>";
                    Assert(generated, "Unexpected tag survived: " + t + " for payload: " + payload);
                    Assert(!Regex.IsMatch(t, @"\bon[a-z]+\s*=", RegexOptions.IgnoreCase), "Event handler attribute survived: " + t);
                    Assert(t.IndexOf("javascript:", StringComparison.OrdinalIgnoreCase) < 0, "javascript: URL survived: " + t);
                }
                Assert(body.IndexOf("<script", StringComparison.Ordinal) < 0, "Script tag survived for payload: " + payload);
                Assert(body.IndexOf("<iframe", StringComparison.Ordinal) < 0, "iframe survived for payload: " + payload);
                Assert(body.IndexOf("<img", StringComparison.Ordinal) < 0, "img survived for payload: " + payload);
                Assert(body.IndexOf("<svg", StringComparison.Ordinal) < 0, "svg survived for payload: " + payload);
                Assert(html.IndexOf("Content-Security-Policy", StringComparison.Ordinal) >= 0, "Preview must carry a CSP");
                Assert(html.Substring(0, html.IndexOf("<body>", StringComparison.Ordinal)).IndexOf("<script", StringComparison.OrdinalIgnoreCase) < 0, "Title must be encoded");
                Assert(SafeMarkdown.SafeUrl("javascript:alert(1)") == null, "javascript: must not be a safe URL");
                Assert(SafeMarkdown.SafeUrl("data:text/html,x") == null, "data: must not be a safe URL");
                Assert(SafeMarkdown.SafeUrl("https://example.com/a?b=1") == "https://example.com/a?b=1", "https URL must be allowed");
                Assert(SafeMarkdown.SafeUrl("mailto:writer@example.com") != null, "mailto URL must be allowed");
            }
            string encoded = SafeMarkdown.ToHtml("<script>alert(1)</script>", "t");
            Assert(encoded.IndexOf("&lt;script&gt;", StringComparison.Ordinal) >= 0, "Raw HTML should be shown as harmless text");
        }

        static void TestSafeMarkdownRender()
        {
            string md = "# Title\n\n## Scene\n\nSome **bold** and *italic* and ~~gone~~ text with [[Mira]] and [safe](https://example.com).\n\n" +
                        "- [x] done\n- [ ] todo\n\n1. first\n2. second\n\n> quote\n\n---\n\n```\nvar x = 1 < 2;\n```\n";
            string html = SafeMarkdown.ToHtml(md, "Note");
            Assert(html.Contains("<h1>Title</h1>") && html.Contains("<h2>Scene</h2>"), "Headings must render");
            Assert(html.Contains("<strong>bold</strong>") && html.Contains("<em>italic</em>") && html.Contains("<del>gone</del>"), "Inline emphasis must render");
            Assert(html.Contains("<span class=\"wikilink\">Mira</span>"), "Wiki links must render safely");
            Assert(html.Contains("<a href=\"https://example.com\" target=\"_blank\" rel=\"noopener noreferrer\">safe</a>"), "Safe link must render with noopener");
            Assert(html.Contains("<input type=\"checkbox\" disabled checked>") && html.Contains("<input type=\"checkbox\" disabled>"), "Task list must render disabled checkboxes");
            Assert(html.Contains("<ol>") && html.Contains("<li>first</li>"), "Ordered list must render");
            Assert(html.Contains("<blockquote>quote</blockquote>") && html.Contains("<hr>"), "Quote and rule must render");
            Assert(html.Contains("<pre><code>var x = 1 &lt; 2;"), "Code fence must be encoded");
        }

        static void TestSprintSession()
        {
            var session = new SprintSession();
            Assert(!session.Running && session.Remaining == 0 && session.IsIdle, "fresh sprint is idle");
            Assert(session.Toggle(5, 100), "toggle starts (minutes clamp to 10+)");
            Assert(session.Running && session.Remaining == 600 && session.TotalSeconds == 600, "start uses clamped minutes");
            Assert(session.StartWords == 100, "start records the word baseline");
            Assert(!session.Tick(120) && session.Remaining == 599, "tick decrements and reports not-complete");
            Assert(!session.Toggle(25, 120) && !session.Running, "second toggle pauses");
            Assert(session.Remaining == 599, "pause keeps the remaining time");
            Assert(session.Toggle(25, 130) && session.Remaining == 599, "resume does not reset the clock");
            bool completed = false;
            for (int i = 0; i < 700 && !completed; i++) completed = session.Tick(150);
            Assert(completed && !session.Running && session.Remaining == 0, "sprint completes exactly at zero");
            Assert(session.Result != null && session.Result.StartsWith("Sprint done") && session.Result.EndsWith("+50 words"),
                "completion result records the delta, got: " + session.Result);
            Assert(session.WordsDelta(150) == 50, "words delta math");
            session.Reset();
            Assert(session.IsIdle && session.Result == null && session.Remaining == 0, "reset clears state");
        }

        static void TestWordCountAndSprint()
        {
            Assert(WordCounter.Count(null) == 0 && WordCounter.Count("") == 0, "Empty text has zero words");
            Assert(WordCounter.Count("One two three.") == 3, "Simple count failed");
            Assert(WordCounter.Count("don't stop-believing now_1") == 4, "Hyphen should split words, apostrophe and underscore should not");
            var doc = new NoteDocument { Text = "alpha beta gamma" };
            Assert(doc.WordCount == 3, "Document word count failed");
            doc.Text = "alpha beta gamma delta";
            Assert(doc.WordCount == 4, "Word count cache must refresh when text changes");
            Assert(SprintClock.ClampMinutes(0) == 25, "Zero minutes should fall back to 25");
            Assert(SprintClock.ClampMinutes(5) == 10, "Sprint must clamp to at least 10 minutes");
            Assert(SprintClock.ClampMinutes(90) == 60, "Sprint must clamp to at most 60 minutes");
            Assert(SprintClock.ClampMinutes(30) == 30, "Valid sprint length must pass through");
            Assert(SprintClock.Format(0) == "00:00" && SprintClock.Format(65) == "01:05" && SprintClock.Format(-5) == "00:00", "Sprint clock format failed");
        }

        static void TestTemplates()
        {
            string[] expectedKeys = { "three-act", "save-the-cat", "seven-point", "heros-journey", "romance", "mystery", "story-bible", "character-sheet" };
            foreach (string key in expectedKeys)
                Assert(NoteTemplates.Find(key) != null, "Missing template: " + key);
            foreach (string key in new string[] { "three-act", "save-the-cat", "seven-point", "heros-journey", "romance", "mystery" })
            {
                NoteTemplate template = NoteTemplates.Find(key);
                string body = template.Build("");
                Assert(body.StartsWith("# "), "Beat sheet must start with a title: " + key);
                Assert(TocParser.Parse(body).Count >= 4, "Beat sheet needs headings for the TOC: " + key);
                Assert(body.Contains("[[") && body.Contains("]]"), "Beat sheet must link to story-bible notes: " + key);
                Assert(template.FileName.Length > 0 && PathSafety.SafeFileName(template.FileName + ".md") != null, "Template file name must be safe: " + key);
            }
            string bible = NoteTemplates.Find("story-bible").Build("");
            Assert(bible.Contains("## Characters") && bible.Contains("## World and rules") && bible.Contains("## Timeline"), "Story bible sections missing");
            string sheet = NoteTemplates.Find("character-sheet").Build("Mira Vance");
            Assert(sheet.StartsWith("# Mira Vance") && sheet.Contains("**Want**") && sheet.Contains("**Need**") && sheet.Contains("[[Protagonist]]"), "Character sheet content missing");
            Assert(sheet.Contains("#tag") == false && sheet.Contains("## Voice"), "Character sheet sections missing");
        }

        static void TestRevisionChecklist()
        {
            string directory = TempDirectory("revision");
            try
            {
                RevisionChecklist checklist = RevisionStore.Load(directory);
                Assert(checklist.Passes.Count == 5, "Default checklist must have five passes");
                Assert(checklist.Completed == 0, "Default checklist starts empty");
                checklist.Passes[0].Done = true;
                checklist.Passes[0].Notes = "Act II drags";
                RevisionStore.Save(directory, checklist);
                checklist.Passes[1].Done = true;
                RevisionStore.Save(directory, checklist);
                RevisionChecklist loaded = RevisionStore.Load(directory);
                Assert(loaded.Passes.Count == 5 && loaded.Completed == 2, "Checklist progress did not persist");
                Assert(loaded.Passes[0].Notes == "Act II drags", "Pass notes did not persist");
                string markdown = loaded.ToMarkdown();
                Assert(markdown.Contains("- [x] ") && markdown.Contains("- [ ] ") && markdown.Contains("Act II drags"), "Checklist markdown export failed");
                string path = RevisionStore.PathFor(directory);
                File.WriteAllText(path, "{broken");
                RevisionChecklist recovered = RevisionStore.Load(directory);
                Assert(recovered.Completed == 1, "Corrupt checklist must fall back to .bak");
            }
            finally
            {
                try { Directory.Delete(directory, true); } catch { }
            }
        }

        static void TestBackup()
        {
            string root = TempDirectory("backup");
            string notes = Path.Combine(root, "notes");
            string data = Path.Combine(root, "data");
            string destination = Path.Combine(root, "out");
            try
            {
                Directory.CreateDirectory(Path.Combine(notes, "Book", "Part 1"));
                Directory.CreateDirectory(data);
                SessionStore.WriteAtomic(Path.Combine(notes, "Book", "Part 1", "Chapter 1.md"), "# Chapter 1\n\nText.\n");
                SessionStore.WriteAtomic(Path.Combine(notes, "Story Bible.md"), "# Story Bible\n");
                SessionStore.WriteAtomic(Path.Combine(data, "revision-checklist.json"), "{}");
                int count;
                string zip = BackupService.CreateBackup(notes, data, destination, out count);
                Assert(File.Exists(zip) && zip.EndsWith(".zip", StringComparison.OrdinalIgnoreCase), "Backup zip was not created");
                Assert(count == 3, "Expected 3 backed up files, got " + count);
                Assert(Directory.GetFiles(destination, "*.tmp").Length == 0, "Backup left temp files behind");
                using (ZipArchive archive = ZipFile.OpenRead(zip))
                {
                    bool chapter = false, bible = false, revision = false;
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        if (entry.FullName == "notes/Book/Part 1/Chapter 1.md") chapter = true;
                        if (entry.FullName == "notes/Story Bible.md") bible = true;
                        if (entry.FullName == "app/revision-checklist.json") revision = true;
                    }
                    Assert(chapter && bible && revision, "Backup zip is missing expected entries");
                }
                // A second backup in the same second must not overwrite the first.
                string zip2 = BackupService.CreateBackup(notes, data, destination, out count);
                Assert(zip2 != zip && File.Exists(zip2), "Repeated backup must create a unique file");
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        static string BuildNovelChapter(int chapter, int words)
        {
            var text = new StringBuilder();
            text.Append("# Chapter ").Append(chapter).Append(" — The Long Road\n\n");
            string[] sentences =
            {
                "The harbor fog lifted slowly over the sleeping roofs while Mira counted the bells.",
                "She had promised her brother one honest answer before the tide turned again.",
                "Every lantern along the quay flickered as the courier hurried past the customs house.",
                "Nothing in the letter explained why the seal had been broken twice before dawn.",
                "He waited by the rusted crane with a satchel of maps and a carefully practiced smile.",
                "The city kept its secrets well, but the river remembered every name it carried.",
                "Somewhere beyond the breakwater a ship sounded its horn and the gulls rose together.",
                "She folded the page, tucked it beneath her coat, and chose the darker street home."
            };
            int wordsPerSentence = 14;
            int sentencesNeeded = (int)Math.Ceiling(words / (double)wordsPerSentence);
            int scenes = 6;
            int perScene = (int)Math.Ceiling(sentencesNeeded / (double)scenes);
            int written = 0;
            for (int scene = 1; scene <= scenes; scene++)
            {
                text.Append("## Scene ").Append(chapter).Append('.').Append(scene).Append("\n\n");
                for (int s = 0; s < perScene && written < words; s++)
                {
                    text.Append(sentences[(chapter + scene + s) % sentences.Length]).Append(' ');
                    written += wordsPerSentence;
                }
                text.Append("\n\n");
            }
            return text.ToString();
        }

        static void TestFileFinder()
        {
            string root = TempDirectory("finder");
            try
            {
                Directory.CreateDirectory(Path.Combine(root, "Characters"));
                Directory.CreateDirectory(Path.Combine(root, "Book"));
                Directory.CreateDirectory(Path.Combine(root, "node_modules", "pkg"));
                SessionStore.WriteAtomic(Path.Combine(root, "Characters", "Mira.md"), "# Mira\n");
                SessionStore.WriteAtomic(Path.Combine(root, "Characters", "Mira's Lighthouse.md"), "# Lighthouse\n");
                SessionStore.WriteAtomic(Path.Combine(root, "Book", "The Mirror Caves.md"), "# Caves\n");
                SessionStore.WriteAtomic(Path.Combine(root, "Random Notes.txt"), "notes\n");
                SessionStore.WriteAtomic(Path.Combine(root, "node_modules", "pkg", "Hidden.md"), "# Hidden\n");

                Assert(FileFinder.Score("mira", "Mira") > FileFinder.Score("mira", "The Mirror Caves"), "Exact filename must outrank a scattered subsequence");
                Assert(FileFinder.Score("mira", "Random Notes") < 0, "A non-subsequence must not match");
                Assert(FileFinder.Matches("", "anything"), "Empty query must match everything");

                List<FileFinderEntry> mir = FileFinder.Search(root, "mira", 10);
                Assert(mir.Count >= 2 && mir[0].Title == "Mira", "Quick open must rank Mira.md first, got: " + (mir.Count > 0 ? mir[0].Title : "<none>"));
                foreach (FileFinderEntry e in mir) Assert(e.Title != "Hidden", "Skipped folders must not be indexed");

                List<FileFinderEntry> all = FileFinder.Search(root, "", 50);
                Assert(all.Count == 4, "Empty query must list all 4 notes (skipped folders excluded), got " + all.Count);
                Assert(all[0].RelativePath == "Book/The Mirror Caves.md", "Empty query must sort by relative path, got " + all[0].RelativePath);
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        static void TestPaletteAndToolbarDefaults()
        {
            NotePalette light = NotePalette.Create(false);
            NotePalette dark = NotePalette.Create(true);
            Assert(light.AccentSoft != light.Panel && dark.AccentSoft != dark.Panel, "AccentSoft must differ from the panel surface");
            Assert(light.Fault != light.Accent && dark.Fault != dark.Accent, "Fault color must be distinct from the accent");
            var settings = new AppSettings();
            Assert(settings.ShowToolbar && !settings.TypewriterMode, "Toolbar must default on, typewriter off");
            Assert(!settings.ShowWriterZone, "Writer's Zone panel must default hidden");
            Assert(settings.DailyWordGoal == 500, "Daily word goal must default to 500");
            Assert(settings.ChapterWordTarget == 2000, "Chapter word target must default to 2000");
            Assert(PathSafety.IsSkippedDirectory("node_modules") && PathSafety.IsSkippedDirectory(".git") && !PathSafety.IsSkippedDirectory("Characters"), "Skipped-directory helper misclassified a folder");
        }

        static void TestTocUpgrades()
        {
            string text =
                "# My Novel\n\n" +
                "Some intro.\n\n" +
                "Chapter One\n\n" +
                "It began quietly.\n\n" +
                "Setting Sail\n" +
                "------------\n\n" +
                "## The **Storm** [At Sea](https://example.com)\n\n" +
                "```\n# NotAHeading\n```\n\n" +
                "Part Two\n\n" +
                "---\n\n" +
                "Chapter one was when everything changed.\n";
            List<TocEntry> entries = TocParser.Parse(text);
            Assert(entries.Count == 5, "Expected 5 headings (title, chapter, setext, storm, part), got " + entries.Count + ": " + string.Join(" | ", entries.ConvertAll(delegate(TocEntry e) { return e.Title; })));
            Assert(entries[0].Level == 1 && entries[0].Title == "My Novel", "ATX H1 misparsed");
            Assert(entries[1].Style == "chapter" && entries[1].Level == 2 && entries[1].Title == "Chapter One", "Standalone Chapter line must be a level-2 heading");
            Assert(entries[2].Style == "setext" && entries[2].Level == 2 && entries[2].Title == "Setting Sail", "Setext (--- underline) must be a level-2 heading");
            Assert(entries[3].Level == 2 && entries[3].Title == "The Storm At Sea", "Heading titles must be cleaned of inline markdown, got: " + entries[3].Title);
            Assert(entries[4].Style == "part" && entries[4].Level == 1 && entries[4].Title == "Part Two", "Standalone Part line must be a level-1 heading");
            foreach (TocEntry e in entries) Assert(e.Title != "NotAHeading", "Fenced code must not produce headings");

            List<TocEntry> setext1 = TocParser.Parse("Big Title\n=========\n\nBody\n");
            Assert(setext1.Count == 1 && setext1[0].Level == 1 && setext1[0].Title == "Big Title", "=== underline must be a level-1 heading");
            Assert(TocParser.Parse("Just prose.\n\n---\n\nMore prose.\n").Count == 0, "A --- after a blank line is a rule, not a heading");
            Assert(TocParser.CleanTitle("**Bold** [[Target|Shown]] `code`") == "Bold Shown code", "CleanTitle must strip emphasis/wiki/code markers");
        }

        static void TestRoutineScheduleLogic()
        {
            var daily = new RoutineItem { Title = "Morning pages", Kind = "daily", Minutes = 8 * 60, ReminderLeadMinutes = 10, Enabled = true };
            Assert(RoutineSchedule.OccursOn(daily, new DateTime(2027, 1, 1)), "Daily routine must occur every day");
            Assert(RoutineSchedule.FireTime(daily, new DateTime(2027, 1, 1, 8, 0, 0)) == new DateTime(2027, 1, 1, 7, 50, 0), "Alarm must fire lead minutes before the start");
            Assert(RoutineSchedule.DueAlarmKey(daily, new DateTime(2027, 1, 1, 7, 49, 0)) == null, "Alarm must not fire before its lead time");
            string key = RoutineSchedule.DueAlarmKey(daily, new DateTime(2027, 1, 1, 7, 50, 0));
            Assert(key == RoutineSchedule.AlarmKey(daily, new DateTime(2027, 1, 1, 8, 0, 0)), "Alarm must come due exactly at fire time");
            daily.FiredKeys.Add(key);
            Assert(RoutineSchedule.DueAlarmKey(daily, new DateTime(2027, 1, 1, 7, 55, 0)) == null, "A fired alarm must not re-ring");

            var monday = new RoutineItem { Title = "Evening drafting", Kind = "weekly", DaysMask = RoutineSchedule.MaskFor(DayOfWeek.Monday), Minutes = 19 * 60, ReminderLeadMinutes = 15, Enabled = true };
            Assert(RoutineSchedule.OccursOn(monday, new DateTime(2027, 1, 4)), "Weekly routine must occur on its weekday (2027-01-04 is a Monday)");
            Assert(!RoutineSchedule.OccursOn(monday, new DateTime(2027, 1, 5)), "Weekly routine must not occur on other weekdays");
            Assert(RoutineSchedule.NextOccurrence(monday, new DateTime(2027, 1, 4, 20, 0, 0)) == new DateTime(2027, 1, 11, 19, 0, 0), "Next weekly occurrence must roll to the following week");

            var once = new RoutineItem { Title = "Launch day", Kind = "once", Date = "2027-02-14", Minutes = -1, ReminderLeadMinutes = 60, Enabled = true };
            Assert(RoutineSchedule.NextOccurrence(once, new DateTime(2027, 1, 1)) == new DateTime(2027, 2, 14, 9, 0, 0), "All-day once occurrences start at 09:00 for alarm purposes");
            Assert(RoutineSchedule.NextOccurrence(once, new DateTime(2027, 2, 15)) == null, "A past once occurrence must have no next date");
            Assert(RoutineSchedule.FormatWhen(new DateTime(2027, 1, 1, 19, 0, 0), new DateTime(2027, 1, 1, 8, 0, 0)) == "today 19:00", "FormatWhen must label today");
            Assert(RoutineSchedule.LeadLabel(1440) == "1 day before" && RoutineSchedule.LeadLabel(-1) == "No reminder", "Lead labels misformatted");
            string zoneRoot = Path.Combine(Path.GetTempPath(), "wzbooks");
            Assert(RoutineSchedule.RelativeLinkedPath(zoneRoot, Path.Combine(zoneRoot, "Chapters", "Chapter 1.md")) == "Chapters/Chapter 1.md", "Linked notes under the root must store relative");
            Assert(RoutineSchedule.ResolveLinkedPath(zoneRoot, "Chapters/Chapter 1.md") == Path.Combine(zoneRoot, "Chapters", "Chapter 1.md"), "Relative linked notes must resolve under the root");
            Assert(RoutineSchedule.ResolveLinkedPath(zoneRoot, @"D:\Elsewhere\Note.md") == @"D:\Elsewhere\Note.md", "Absolute linked notes must be kept as-is");
            monday.MarkDone(new DateTime(2027, 1, 4), true);
            Assert(RoutineSchedule.DueAlarmKey(monday, new DateTime(2027, 1, 4, 18, 45, 0)) == null, "A completed occurrence must not ring");
            Assert(!RoutineSchedule.CanStartSession(monday), "A plain routine must not be startable as a session");
            var session = new RoutineItem { Title = "Evening drafting", Kind = "daily", Minutes = 19 * 60, ReminderLeadMinutes = 15, LinkedFile = "Chapters/Chapter 12.md", EnsureLinkedNote = true, GoalWords = 500, SprintMinutes = 25, Enabled = true };
            Assert(RoutineSchedule.CanStartSession(session), "A routine with a goal/link must be startable");
            var ink = new RoutineItem { Title = "Release chapter", Kind = "daily", Minutes = 12 * 60, ReminderLeadMinutes = 0, Enabled = true, UseInkstoneTime = true };
            DateTime inkWall = new DateTime(2027, 1, 10, 12, 0, 0);
            DateTime inkLocal = RoutineSchedule.ToLocalOccurrence(ink, inkWall);
            Assert(TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(inkLocal, DateTimeKind.Unspecified)) == new DateTime(2027, 1, 10, 4, 0, 0, DateTimeKind.Utc), "Inkstone noon (GMT+8) must convert to 04:00 UTC");
            Assert(RoutineSchedule.OccurrencesBetween(ink, inkLocal.Date, inkLocal.Date).Contains(inkLocal), "Inkstone occurrence must land on its converted local date");
            Assert(RoutineSchedule.DueAlarmKey(ink, inkLocal) != null, "Inkstone alarm must come due at the converted local time");
            Assert(RoutineSchedule.DueAlarmKey(ink, inkLocal.AddHours(-1)) == null, "Inkstone alarm must not ring before the converted fire time");
            Assert(RoutineSchedule.DetailLabel(ink, true).IndexOf("Inkstone time 12:00", StringComparison.Ordinal) >= 0, "Inkstone detail label must name the GMT+8 slot");
            Assert(RoutineSchedule.OccurrenceTimeLabel(ink, inkLocal) == inkLocal.ToString("HH:mm"), "Occurrence label must show local time");
            Assert(RoutineSchedule.ToLocalOccurrence(new RoutineItem { Minutes = 12 * 60 }, inkWall) == inkWall, "Local routines must not be converted");
            Assert(RoutineSchedule.GoalPercent(500, 250) == 50 && RoutineSchedule.GoalPercent(500, 900) == 100 && RoutineSchedule.GoalPercent(0, 900) == 0, "Goal percent miscomputed");
            string detail = RoutineSchedule.DetailLabel(session, true);
            Assert(detail.IndexOf("500-word goal", StringComparison.Ordinal) >= 0 && detail.IndexOf("25-min sprint", StringComparison.Ordinal) >= 0 && detail.IndexOf("Chapter 12.md", StringComparison.Ordinal) >= 0 && detail.IndexOf("creates if missing", StringComparison.Ordinal) >= 0, "Routine detail label must mention goal, sprint and linked note, got: " + detail);
            string starter = RoutineSchedule.LinkedNoteStarter(session, Path.Combine(zoneRoot, "Chapters", "Chapter 12.md"), new DateTime(2027, 1, 10));
            Assert(starter.StartsWith("# Chapter 12"), "Starter note must be titled from its file name");
            Assert(starter.IndexOf("[[Story Bible]]", StringComparison.Ordinal) >= 0, "Starter note must link to the Story Bible");
            Assert(starter.IndexOf("Evening drafting", StringComparison.Ordinal) >= 0 && starter.IndexOf("500", StringComparison.Ordinal) >= 0, "Starter note must name the routine and its goal");
        }

        static void TestRoutineStoreRoundTrip()
        {
            string root = TempDirectory("routines");
            try
            {
                var items = new List<RoutineItem>
                {
                    new RoutineItem { Title = "Evening drafting", Kind = "daily", Minutes = 19 * 60, ReminderLeadMinutes = 15, GoalWords = 500, SprintMinutes = 25, EnsureLinkedNote = true, UseInkstoneTime = true },
                    new RoutineItem { Title = "Dentist", Kind = "once", Date = "2027-03-03", Minutes = 10 * 60, ReminderLeadMinutes = 1440, LinkedFile = "Chapters/Chapter 1.md" }
                };
                items[0].MarkDone(new DateTime(2027, 1, 1), true);
                RoutineStore.Save(root, items);
                List<RoutineItem> loaded = RoutineStore.Load(root);
                Assert(loaded.Count == 2, "Routine store must round trip both items, got " + loaded.Count);
                Assert(loaded[0].Title == "Evening drafting" && loaded[0].Minutes == 19 * 60 && loaded[0].IsDone(new DateTime(2027, 1, 1)), "Daily routine fields/done state did not round trip");
                Assert(loaded[1].Kind == "once" && loaded[1].Date == "2027-03-03" && loaded[1].ReminderLeadMinutes == 1440, "Once routine fields did not round trip");
                Assert(loaded[1].LinkedFile == "Chapters/Chapter 1.md", "Linked note path did not round trip");
                Assert(loaded[0].GoalWords == 500 && loaded[0].SprintMinutes == 25 && loaded[0].EnsureLinkedNote && loaded[0].UseInkstoneTime, "Routine session fields did not round trip");
                Assert(RoutineStore.Load(Path.Combine(root, "missing")).Count == 0, "Missing routines file must load as empty");
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        static void TestRevisionPerFile()
        {
            string root = TempDirectory("revperfile");
            try
            {
                RevisionStore.Save(root, RevisionChecklist.CreateDefault());
                var chapterOne = RevisionChecklist.CreateDefault();
                chapterOne.Passes[1].Done = true;
                string key = RevisionStore.KeyFor(Path.Combine(root, "Chapters", "Chapter 1.md"));
                RevisionStore.SaveFor(root, key, chapterOne);

                RevisionChecklist loaded = RevisionStore.LoadFor(root, key);
                Assert(loaded.Passes[1].Done && !loaded.Passes[0].Done, "Per-file checklist must keep its own progress");
                RevisionChecklist other = RevisionStore.LoadFor(root, RevisionStore.KeyFor(Path.Combine(root, "Chapter 2.md")));
                Assert(other.Passes.Count == 5 && !other.Passes[1].Done, "Other files must not inherit Chapter 1 progress");
                Assert(RevisionStore.LoadFor(root, "").Passes.Count == 5, "Scratchpad checklist must fall back to the global one");
                Assert(File.Exists(RevisionStore.PathForByFile(root)), "Per-file checklists must persist to their own file");
                Assert(File.Exists(Path.Combine(root, "revision-checklists.json.bak")) || File.Exists(RevisionStore.PathForByFile(root)), "Per-file checklist file must exist after save");
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        static void TestTemplateInterlink()
        {
            string character = NoteTemplates.WithProjectLink(NoteTemplates.Find("character-sheet").Build("Mira"), "character-sheet");
            Assert(character.IndexOf("[[Story Bible]]", StringComparison.OrdinalIgnoreCase) >= 0, "Character sheets must link back to the Story Bible");
            Assert(character.StartsWith("# Mira"), "Character sheet title must stay first");
            string beat = NoteTemplates.WithProjectLink(NoteTemplates.Find("three-act").Build(""), "three-act");
            Assert(beat.IndexOf("[[Story Bible]]", StringComparison.OrdinalIgnoreCase) >= 0, "Beat sheets must link to the Story Bible");
            string bible = NoteTemplates.WithProjectLink(NoteTemplates.Find("story-bible").Build(""), "story-bible");
            Assert(bible.IndexOf("[[Story Bible]]", StringComparison.OrdinalIgnoreCase) < 0, "Story Bible must not link to itself");
            Assert(NoteTemplates.WithProjectLink(beat, "three-act") == beat, "Project linking must be idempotent");
        }

        static void TestWritingActivity()
        {
            var today = new DateTime(2027, 1, 10);
            var days = new Dictionary<string, int>
            {
                { "2027-01-10", 600 }, { "2027-01-09", 500 }, { "2027-01-08", 499 },
                { "2027-01-07", 1000 }, { "2027-01-05", 900 }
            };
            Assert(WritingActivity.Streak(days, today, 500) == 2, "Streak must stop at the first day below goal");
            Assert(WritingActivity.TotalLastDays(days, today, 7) == 600 + 500 + 499 + 1000 + 900, "Last-7-days total miscomputed");
            List<int> last = WritingActivity.LastDays(days, today, 7);
            Assert(last.Count == 7 && last[6] == 600 && last[5] == 500 && last[0] == 0, "LastDays must be oldest-first including today");

            var stillToday = new Dictionary<string, int> { { "2027-01-10", 10 }, { "2027-01-09", 600 }, { "2027-01-08", 600 } };
            Assert(WritingActivity.Streak(stillToday, today, 500) == 2, "An in-progress today must not break yesterday's streak");
            Assert(WritingActivity.Streak(stillToday, today.AddDays(1), 500) == 0, "Streak must break once a full day is missed");
            var anyWriting = new Dictionary<string, int> { { "2027-01-10", 1 }, { "2027-01-09", 3 }, { "2027-01-08", 2 } };
            Assert(WritingActivity.Streak(anyWriting, today, 0) == 3, "Goal 0 must count any writing day");
            Assert(WritingActivity.Streak(null, today, 500) == 0 && WritingActivity.WordsOn(null, today) == 0, "Null history must be treated as empty");
            Assert(WritingActivity.WordsOn(new Dictionary<string, int> { { "2027-01-10", -50 } }, today) == 0, "Negative net days must clamp to zero");

            string root = TempDirectory("activity");
            try
            {
                WritingActivityStore.Save(root, days);
                Dictionary<string, int> loaded = WritingActivityStore.Load(root);
                Assert(loaded.Count == days.Count && loaded["2027-01-07"] == 1000, "Activity store must round trip");
                Assert(File.Exists(WritingActivityStore.PathFor(root)), "Activity store must write its file");
                Assert(WritingActivityStore.Load(Path.Combine(root, "missing")).Count == 0, "Missing activity file must load as empty");
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        static void TestWebNovelKit()
        {
            string root = TempDirectory("webnovel");
            try
            {
                Directory.CreateDirectory(Path.Combine(root, "Chapters"));
                Directory.CreateDirectory(Path.Combine(root, "Characters"));
                File.WriteAllText(Path.Combine(root, "Story Bible.md"), "# Story Bible\n");
                File.WriteAllText(Path.Combine(root, "Characters", "Mira.md"), "# Mira\n");
                string hundred = "";
                for (int i = 0; i < 100; i++) hundred += "word ";
                string fifty = "";
                for (int i = 0; i < 50; i++) fifty += "word ";
                File.WriteAllText(Path.Combine(root, "Chapters", "Chapter 1.md"), hundred);
                File.WriteAllText(Path.Combine(root, "Chapters", "Chapter 2.md"), fifty + "\n- [x] Posted\n");
                File.WriteAllText(Path.Combine(root, "Chapters", "Release notes.md"), fifty);

                ManuscriptStats stats = ManuscriptStats.Compute(root);
                Assert(stats.Chapters.Count == 2, "Stats must find exactly the chapter files, got " + stats.Chapters.Count);
                Assert(stats.ChapterWords == 152 && stats.AverageChapterWords == 76, "Chapter words/average miscomputed: " + stats.ChapterWords + "/" + stats.AverageChapterWords);
                Assert(stats.PostedCount == 1 && stats.Chapters[1].Posted && !stats.Chapters[0].Posted, "Posted checklist detection failed");
                Assert(stats.LatestChapterNumber == 2 && stats.LatestChapterTitle == "Chapter 2" && stats.NextChapterNumber == 3, "Latest/next chapter miscomputed");
                Assert(stats.HasStoryBible && stats.CharacterCount == 1, "Story Bible/character detection failed");
                Assert(ManuscriptStats.ChapterNumber("Chapter 12") == 12 && ManuscriptStats.ChapterNumber("chapter 007") == 7 && ManuscriptStats.ChapterNumber("Chapter") == 0, "Chapter number parsing failed");
                Assert(ManuscriptStats.IsChapterTitle("Chapter 3") && !ManuscriptStats.IsChapterTitle("Release notes"), "Chapter title detection failed");

                string index = ManuscriptStats.BuildIndexMarkdown(stats);
                Assert(index.IndexOf("- [[Chapter 1]] — 100 words", StringComparison.Ordinal) >= 0 && index.IndexOf("- [[Chapter 2]] — 52 words", StringComparison.Ordinal) >= 0, "Chapter index must list chapters in order with word counts, got:\n" + index);
                Assert(index.IndexOf("152 words", StringComparison.Ordinal) >= 0 && index.IndexOf("average 76", StringComparison.Ordinal) >= 0, "Chapter index must carry totals and average");

                string page = NoteTemplates.ChapterPage(3, 2000);
                Assert(page.StartsWith("# Chapter 3"), "Chapter page must start with its number heading");
                Assert(page.IndexOf("2,000 words", StringComparison.Ordinal) >= 0, "Chapter page must carry the word target");
                Assert(page.IndexOf("[[Story Bible]]", StringComparison.Ordinal) >= 0 && page.IndexOf("Before posting", StringComparison.Ordinal) >= 0, "Chapter page must link the Story Bible and include the posting checklist");

                string sample = "# Chapter 1: **Dawn**\n\n> quoted *line*\nA [[Mira|she]] said [link](https://example.com/a) `code` &amp; more.\n\n- [ ] check **this**\n\n---\n\n![alt text](cover.png)\nsnake_case stays\n\n```\nraw **code**\n```\n";
                string clean = PostingText.Convert(sample);
                Assert(clean.IndexOf("Chapter 1: Dawn", StringComparison.Ordinal) >= 0, "Posting text must flatten headings and bold, got:\n" + clean);
                Assert(clean.IndexOf("quoted line", StringComparison.Ordinal) >= 0, "Posting text must flatten blockquote/italic");
                Assert(clean.IndexOf("she said link (https://example.com/a) code & more.", StringComparison.Ordinal) >= 0, "Posting text must flatten wiki/markdown links, code and entities, got:\n" + clean);
                Assert(clean.IndexOf("- [ ] check this", StringComparison.Ordinal) >= 0, "Posting text must keep task lists readable");
                Assert(clean.IndexOf("alt text", StringComparison.Ordinal) >= 0 && clean.IndexOf("snake_case stays", StringComparison.Ordinal) >= 0, "Posting text must keep image alt text and snake_case");
                Assert(clean.IndexOf("raw **code**", StringComparison.Ordinal) >= 0, "Posting text must preserve fenced code verbatim");
                Assert(clean.IndexOf("[[", StringComparison.Ordinal) < 0 && clean.IndexOf("**Dawn**", StringComparison.Ordinal) < 0 && clean.IndexOf("\n---\n", StringComparison.Ordinal) < 0, "Posting text must contain no markdown leftovers, got:\n" + clean);

                Assert(PostingText.ExtractTitle(sample) == "Chapter 1: Dawn", "Chapter title must come from the leading heading");
                string bodyOnly = PostingText.Convert(sample, true);
                Assert(bodyOnly.IndexOf("Dawn", StringComparison.Ordinal) < 0 && bodyOnly.IndexOf("quoted line", StringComparison.Ordinal) >= 0, "Body-only copy must drop the title heading, got:\n" + bodyOnly);
                string fragment = PostingText.ToHtmlFragment(sample, true);
                Assert(fragment.IndexOf("<p>quoted <em>line</em></p>", StringComparison.Ordinal) >= 0, "HTML flavor must keep italic line breaks, got:\n" + fragment);
                Assert(fragment.IndexOf("Dawn", StringComparison.Ordinal) < 0, "HTML body copy must drop the title heading");

                string htmlSample = "# Chapter 9: Storm\n\nBody **bold** and *soft* words.\n\n***\n\nNext para stays.\n";
                string frag2 = PostingText.ToHtmlFragment(htmlSample, true);
                Assert(frag2.IndexOf("<strong>bold</strong>", StringComparison.Ordinal) >= 0 && frag2.IndexOf("<em>soft</em>", StringComparison.Ordinal) >= 0, "HTML flavor must preserve bold/italic, got:\n" + frag2);
                Assert(frag2.IndexOf("text-align:center", StringComparison.Ordinal) >= 0 && frag2.IndexOf("* * *", StringComparison.Ordinal) >= 0, "HTML flavor must render *** as a centered scene break");
                Assert(frag2.IndexOf("Storm", StringComparison.Ordinal) < 0, "HTML body copy must not contain the stripped title");

                byte[] clipboardHtml = PostingText.ToClipboardHtmlBytes(htmlSample, true);
                string decoded = Encoding.UTF8.GetString(clipboardHtml);
                Assert(decoded.StartsWith("Version:0.9\r\n"), "CF_HTML must start with the version header");
                Match startFrag = Regex.Match(decoded, @"StartFragment:(\d+)");
                Match endFrag = Regex.Match(decoded, @"EndFragment:(\d+)");
                Assert(startFrag.Success && endFrag.Success, "CF_HTML must carry fragment offsets");
                int fragStart = int.Parse(startFrag.Groups[1].Value);
                int fragEnd = int.Parse(endFrag.Groups[1].Value);
                Assert(fragEnd > fragStart && decoded.Substring(fragStart, fragEnd - fragStart).IndexOf("<strong>bold</strong>", StringComparison.Ordinal) >= 0, "CF_HTML fragment slice must contain the formatted body");

                string rtf = PostingText.ToRtf(htmlSample, true);
                Assert(rtf.StartsWith("{\\rtf1"), "RTF flavor must be a full RTF document");
                Assert(rtf.IndexOf("\\b bold\\b0", StringComparison.Ordinal) >= 0 && rtf.IndexOf("\\i soft\\i0", StringComparison.Ordinal) >= 0, "RTF flavor must preserve bold/italic, got:\n" + rtf);
                Assert(rtf.IndexOf("Storm", StringComparison.Ordinal) < 0, "RTF body copy must drop the title heading");

                var releaseLog = new Dictionary<string, string>
                {
                    { @"C:\Books\Chapters\Chapter 1.md", "2027-01-10" },
                    { @"C:\Books\Chapters\Chapter 2.md", "2027-01-09" },
                    { @"C:\Books\Chapters\Chapter 3.md", "2027-01-08" }
                };
                ReleaseLogStore.Save(root, releaseLog);
                Dictionary<string, string> loadedLog = ReleaseLogStore.Load(root);
                Assert(loadedLog.Count == 3 && loadedLog[@"C:\Books\Chapters\Chapter 2.md"] == "2027-01-09", "Release log must round trip");
                Assert(WritingActivity.StreakFromDates(loadedLog.Values, new DateTime(2027, 1, 10)) == 3, "Release streak must count consecutive logged days");
                Assert(WritingActivity.StreakFromDates(loadedLog.Values, new DateTime(2027, 1, 12)) == 0, "Release streak must break after a missed day");
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        static void TestFirstRunWelcome()
        {
            Assert(new AppSettings().CloseToTray, "Close-to-tray must default on for this tray app");
            string root = TempDirectory("firstrun");
            string notes = Path.Combine(root, "notes");
            string data = Path.Combine(root, "data");
            bool oldSuppressStartup = Program.SuppressStartupRegistration;
            bool oldSuppressTray = Program.SuppressTray;
            NoteWindow window = null;
            try
            {
                Directory.CreateDirectory(data);
                var session = new SessionData();
                session.Settings.NotesFolder = notes;
                session.Settings.ShowBar = false;
                session.Tabs.Clear();
                SessionStore.Save(data, session);
                Program.SuppressStartupRegistration = true;
                Program.SuppressTray = true;
                window = new NoteWindow(data, new string[0], false);
                string welcome = Path.Combine(notes, "Getting Started.md");
                Assert(File.Exists(welcome), "First run must create a real Getting Started.md in the notebooks folder");
                Assert(window.DocumentsList.Count >= 1, "Welcome note must open on first run");
                NoteDocument doc = window.DocumentsList[0];
                Assert(string.Equals(doc.FilePath, welcome, StringComparison.OrdinalIgnoreCase), "Welcome tab must be backed by the real file, got: " + doc.FilePath);
                Assert(!doc.Dirty, "Welcome tab must start clean, not as a fake unsaved scratchpad");
                Assert(File.ReadAllText(welcome).Contains("# Win7Note"), "Welcome file content missing");
            }
            finally
            {
                if (window != null) { try { window.DisposeForTests(); } catch { } }
                Program.SuppressStartupRegistration = oldSuppressStartup;
                Program.SuppressTray = oldSuppressTray;
                try { Directory.Delete(root, true); } catch { }
            }
        }

        static void TestStress120k()
        {
            string root = TempDirectory("stress");
            string notes = Path.Combine(root, "Novel");
            string data = Path.Combine(root, "data");
            bool oldSuppressStartup = Program.SuppressStartupRegistration;
            bool oldSuppressTray = Program.SuppressTray;
            NoteWindow window = null;
            try
            {
                Directory.CreateDirectory(data);
                var session = new SessionData();
                session.Settings.NotesFolder = notes;
                session.Settings.ShowBar = false;
                session.Settings.Theme = "Light";
                session.Settings.ShowSidebar = true;
                const int chapters = 20;
                const int wordsPerChapter = 6000; // 20 × 6,000 = 120,000 words
                int totalWords = 0;
                for (int chapter = 1; chapter <= chapters; chapter++)
                {
                    int part = (chapter - 1) / 5 + 1;
                    string directory = Path.Combine(notes, "Part " + part, "Chapters");
                    string path = Path.Combine(directory, "Chapter " + chapter.ToString("00") + ".md");
                    string text = BuildNovelChapter(chapter, wordsPerChapter);
                    totalWords += WordCounter.Count(text);
                    SessionStore.WriteAtomic(path, text);
                    session.Tabs.Add(new TabState
                    {
                        Id = "stress-" + chapter,
                        FilePath = path,
                        ScratchTitle = "",
                        Text = text,
                        Dirty = false,
                        SelectionStart = 0,
                        SelectionLength = 0
                    });
                }
                Assert(totalWords >= 120000, "Stress fixture must contain at least 120,000 words, got " + totalWords);
                SessionStore.Save(data, session);

                Program.SuppressStartupRegistration = true;
                Program.SuppressTray = true;
                Stopwatch startup = Stopwatch.StartNew();
                window = new NoteWindow(data, new string[0], false);
                IntPtr handle = window.Handle;
                startup.Stop();
                Assert(handle != IntPtr.Zero, "Window handle was not created");
                Assert(window.DocumentsList.Count == chapters, "Expected 20 open tabs, got " + window.DocumentsList.Count);

                int docWords = 0;
                foreach (NoteDocument d in window.DocumentsList) docWords += d.WordCount;
                Assert(docWords == totalWords, "Open tab word total mismatch: " + docWords);

                // Every chapter tab exposes its own 7-entry TOC (1 chapter + 6 scenes).
                // Walk all 20 tabs and jump through all 140 headings across the 120k-word novel.
                double worstMs = 0;
                double totalMs = 0;
                double totalRefreshMs = 0;
                double switchingMs = 0;
                int jumps = 0;
                int tocCount = 0;
                for (int tab = 0; tab < chapters; tab++)
                {
                    Stopwatch switching = Stopwatch.StartNew();
                    window.SelectTab(tab);
                    switching.Stop();
                    switchingMs += switching.Elapsed.TotalMilliseconds;
                    totalRefreshMs += switching.Elapsed.TotalMilliseconds;
                    int entries = window.TocCount;
                    Assert(entries == 7, "Expected 7 TOC entries per chapter, got " + entries + " in tab " + tab);
                    tocCount += entries;
                    for (int index = 0; index < entries; index++)
                    {
                        Stopwatch jump = Stopwatch.StartNew();
                        bool ok = window.JumpToHeading(index);
                        jump.Stop();
                        Assert(ok, "TOC jump failed at tab " + tab + " index " + index);
                        double ms = jump.Elapsed.TotalMilliseconds;
                        if (ms > worstMs) worstMs = ms;
                        totalMs += ms;
                        jumps++;
                    }
                }
                double averageMs = jumps == 0 ? 0 : totalMs / jumps;
                Log(string.Format("STRESS: {0} words, {1} tabs, {2} TOC jumps, startup {3:F0} ms, tab switch+TOC avg {4:F0} ms, jump avg {5:F2} ms, worst {6:F2} ms",
                    docWords, window.DocumentsList.Count, jumps, startup.Elapsed.TotalMilliseconds, switchingMs / chapters, averageMs, worstMs));
                Assert(tocCount == chapters * 7, "Expected 140 TOC entries across all tabs, got " + tocCount);
                Assert(worstMs < 250, "TOC jump must feel instant; worst was " + worstMs.ToString("F1") + " ms");
                Assert(averageMs < 50, "Average TOC jump too slow: " + averageMs.ToString("F2") + " ms");
                Assert(switchingMs / chapters < 400, "Tab switching was too slow: " + (switchingMs / chapters).ToString("F0") + " ms average");

                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                long workingSetMb = Process.GetCurrentProcess().WorkingSet64 / (1024 * 1024);
                long managedMb = GC.GetTotalMemory(false) / (1024 * 1024);
                Log(string.Format("STRESS: working set {0} MB, managed heap {1} MB", workingSetMb, managedMb));
                Assert(workingSetMb < 320, "Working set too high for 20 tabs: " + workingSetMb + " MB");
            }
            finally
            {
                if (window != null)
                {
                    try { window.DisposeForTests(); } catch { }
                }
                Program.SuppressStartupRegistration = oldSuppressStartup;
                Program.SuppressTray = oldSuppressTray;
                try { Directory.Delete(root, true); } catch { }
            }
        }

        static void TestStudioCore()
        {
            string patronOnly = "- [x] Posted on Patreon early access\n- [ ] Posted on Webnovel\n";
            Assert(ManuscriptStats.IsPatreonPostedText(patronOnly), "patreon tick must be detected");
            Assert(!ManuscriptStats.IsPostedText(patronOnly), "patreon tick must not count as webnovel posted");
            Assert(!ManuscriptStats.IsPatreonPostedText("- [x] Posted on Webnovel (tick after publishing, then save)\n"), "webnovel tick must not count as patreon");

            string root = TempDirectory("studio");
            try
            {
                string volOne = Path.Combine(root, "Volume 1");
                Directory.CreateDirectory(volOne);
                string ch1 = Path.Combine(volOne, "Chapter 1.md");
                string ch2 = Path.Combine(root, "Chapter 2.md");
                File.WriteAllText(ch1, "# Chapter 1 — Start\n\nOpening line of the opening.\n\n## Scene A\n\n> The rain had stopped.\n\nMore prose here for scene A.\n\n## Scene B\n\nClosing beat of the chapter.\n", new UTF8Encoding(false));
                File.WriteAllText(ch2, "# Chapter 2 — Turn\n\n- [x] Posted on Patreon early access\n- [x] Posted on Webnovel\n\nBody words follow here now.\n", new UTF8Encoding(false));

                ManuscriptStats stats = ManuscriptStats.Compute(root);
                Assert(stats.Chapters.Count == 2, "studio chapter count wrong: " + stats.Chapters.Count);
                Assert(stats.PatreonCount == 1, "patron count wrong: " + stats.PatreonCount);
                Assert(stats.PostedCount == 1, "posted count wrong: " + stats.PostedCount);
                Assert(stats.PatronLead == 0, "patron lead should be zero: " + stats.PatronLead);
                Assert(stats.WrittenAhead == 0, "written ahead should be 0 when the latest chapter is posted: " + stats.WrittenAhead);

                ManuscriptOutline outline = ManuscriptOutline.Build(root);
                Assert(outline.Chapters.Count == 2, "outline chapters wrong: " + outline.Chapters.Count);
                Assert(outline.Volumes.Count >= 1, "outline volumes missing");
                OutlineChapter first = outline.Chapters[0];
                Assert(first.Scenes.Count == 2, "outline scenes wrong: " + first.Scenes.Count);
                Assert(first.Scenes[0].Synopsis != null && first.Scenes[0].Synopsis.Contains("rain"), "scene synopsis should come from the quote");
                Assert(first.Synopsis != null && first.Synopsis.Contains("Opening line"), "chapter synopsis fallback wrong: " + first.Synopsis);
                Assert(first.Words > 0, "outline words must be positive");
                Assert(first.Scenes[0].HeadingIndex == 1, "scene heading index wrong: " + first.Scenes[0].HeadingIndex);

                string stamp = new DateTime(2026, 12, 20, 8, 30, 0).ToString("yyyyMMdd-HHmmss");
                string snapPath = Snapshots.Write(root, "Chapter 1", File.ReadAllText(ch1), new DateTime(2026, 12, 20, 8, 30, 0));
                Assert(File.Exists(snapPath), "snapshot file must be written");
                Assert(snapPath.Contains(".snapshots"), "snapshot must live in .snapshots");
                Assert(snapPath.Contains(stamp), "snapshot filename must carry the timestamp");
                Assert(Snapshots.ListForChapter(root, "Chapter 1").Count == 1, "snapshot list should have one entry");
                string collided = Snapshots.Write(root, "Chapter 1", "second copy", new DateTime(2026, 12, 20, 8, 30, 0));
                Assert(collided != snapPath && File.Exists(collided), "snapshot collision must increment");
                Assert(Snapshots.ListForChapter(root, "Chapter 1").Count == 2, "snapshot list should have two entries");
                Assert(Snapshots.SanitizeTitle(@"..\evil..\x").IndexOf("..") < 0, "snapshot title must be sanitized");

                string md = ManuscriptExport.BuildMarkdown("My Book", new[] { new ChapterExportItem { Title = "Chapter 1 — Start", Number = 1, Text = File.ReadAllText(ch1) } });
                Assert(md.Contains("# Chapter 1 — Start") && md.Contains("Scene A"), "markdown export wrong");
                string txt = ManuscriptExport.BuildPlainText("My Book", new[] { new ChapterExportItem { Title = "Chapter 1 — Start", Number = 1, Text = File.ReadAllText(ch1) } });
                Assert(txt.Contains("Opening line") && txt.Contains("Scene A"), "plain export wrong");
                string html = ManuscriptExport.BuildHtml("My Book", new[] { new ChapterExportItem { Title = "Chapter 1 — Start", Number = 1, Text = File.ReadAllText(ch1) } });
                Assert(html.Contains("<h1>") && html.Contains("Scene A") && !html.Contains("<<"), "html export wrong");
                Assert(ManuscriptExport.StripChapterHeading("# Chapter 7 — X\n\nBody") == "\nBody", "export must strip the chapter heading");
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }


        static void TestIcsImport()
        {
            string ics = string.Join("\r\n", new[]
            {
                "BEGIN:VCALENDAR",
                "VERSION:2.0",
                "PRODID:-//Win7Note SelfTest//EN",
                "BEGIN:VEVENT",
                "UID:allday-1@test",
                "SUMMARY:Draft due\\, fi",
                " nal plan",
                "DESCRIPTION:Send the chapter\\nbefore noon",
                "DTSTART;VALUE=DATE:20270210",
                "DTEND;VALUE=DATE:20270211",
                "END:VEVENT",
                "BEGIN:VEVENT",
                "UID:utc-1@test",
                "SUMMARY:Call editor",
                "DTSTART:20270210T043000Z",
                "DTEND:20270210T050000Z",
                "BEGIN:VALARM",
                "ACTION:DISPLAY",
                "TRIGGER:-PT30M",
                "END:VALARM",
                "END:VEVENT",
                "BEGIN:VEVENT",
                "UID:dhk-1@test",
                "SUMMARY:Morning gym",
                "DTSTART;TZID=Asia/Dhaka:20270208T080000",
                "DTEND;TZID=Asia/Dhaka:20270208T090000",
                "END:VEVENT",
                "BEGIN:VEVENT",
                "UID:week-1@test",
                "SUMMARY:Chapter club",
                "DTSTART:20270201T180000",
                "RRULE:FREQ=WEEKLY;BYDAY=MO,WE",
                "END:VEVENT",
                "BEGIN:VEVENT",
                "UID:daily3@test",
                "SUMMARY:Word sprint",
                "DTSTART:20270201T060000",
                "RRULE:FREQ=DAILY;COUNT=3",
                "END:VEVENT",
                "BEGIN:VEVENT",
                "UID:exd@test",
                "SUMMARY:Standup notes",
                "DTSTART:20270201T093000",
                "RRULE:FREQ=DAILY;COUNT=5",
                "EXDATE:20270203T093000",
                "END:VEVENT",
                "BEGIN:VEVENT",
                "UID:mon-1@test",
                "SUMMARY:Monthly royalty post",
                "DTSTART:20270115T120000",
                "RRULE:FREQ=MONTHLY;BYMONTHDAY=15",
                "END:VEVENT",
                "BEGIN:VEVENT",
                "UID:dead@test",
                "SUMMARY:Never happened",
                "DTSTART:20270205T100000",
                "STATUS:CANCELLED",
                "END:VEVENT",
                "END:VCALENDAR"
            });

            var routines = new List<RoutineItem>();
            IcsImportResult result = IcsImporter.ImportInto(routines, new[] { ics });

            RoutineItem allday = FindRoutine(routines, "allday-1@test");
            Assert(allday != null, "all-day event must import");
            Assert(allday.Kind == "once" && allday.Date == "2027-02-10" && allday.Minutes == -1, "all-day fields wrong: " + allday.Kind + " " + allday.Date + " " + allday.Minutes);
            Assert(allday.Title == "Draft due, final plan", "folded/escaped summary wrong: " + allday.Title);
            Assert(allday.Notes.Contains("before noon"), "description must come across: " + allday.Notes);
            Assert(allday.ReminderLeadMinutes == 15, "missing VALARM must default to a 15-minute reminder, got " + allday.ReminderLeadMinutes);

            RoutineItem utc = FindRoutine(routines, "utc-1@test");
            Assert(utc != null, "UTC event must import");
            DateTime expectedUtc = TimeZoneInfo.ConvertTimeFromUtc(new DateTime(2027, 2, 10, 4, 30, 0, DateTimeKind.Utc), TimeZoneInfo.Local);
            Assert(utc.Date == expectedUtc.ToString("yyyy-MM-dd") && utc.Minutes == expectedUtc.Hour * 60 + expectedUtc.Minute, "UTC event must convert to local time");
            Assert(utc.ReminderLeadMinutes == 30, "VALARM -PT30M must become a 30-minute lead, got " + utc.ReminderLeadMinutes);

            try
            {
                TimeZoneInfo dhaka = TimeZoneInfo.FindSystemTimeZoneById("Bangladesh Standard Time");
                RoutineItem gym = FindRoutine(routines, "dhk-1@test");
                Assert(gym != null, "TZID event must import");
                DateTime expectedGym = TimeZoneInfo.ConvertTime(new DateTime(2027, 2, 8, 8, 0, 0), dhaka, TimeZoneInfo.Local);
                Assert(gym.Date == expectedGym.ToString("yyyy-MM-dd") && gym.Minutes == expectedGym.Hour * 60 + expectedGym.Minute, "Asia/Dhaka event must convert to local time");
            }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }

            RoutineItem weekly = FindRoutine(routines, "week-1@test");
            Assert(weekly != null && weekly.Kind == "weekly", "unbounded weekly series must map natively");
            Assert(weekly.DaysMask == ((1 << 1) | (1 << 3)), "weekly BYDAY mask wrong: " + weekly.DaysMask);
            Assert(weekly.Minutes == 18 * 60, "weekly start time wrong: " + weekly.Minutes);

            Assert(CountExternal(routines, "daily3@test|") == 3, "COUNT=3 daily series must expand to 3 routines");
            Assert(FindDated(routines, "daily3@test|", "2027-02-03") != null, "expanded daily series must include its third day");
            Assert(CountExternal(routines, "exd@test|") == 4, "EXDATE must drop one expanded occurrence");
            Assert(FindDated(routines, "exd@test|", "2027-02-03") == null, "excluded date must not be imported");

            int monthly = CountExternal(routines, "mon-1@test|");
            Assert(monthly >= 24, "monthly series must expand for years ahead, got " + monthly);
            Assert(FindDated(routines, "mon-1@test|", "2027-01-15") != null, "monthly series must start on DTSTART");

            Assert(FindRoutine(routines, "dead@test") == null, "cancelled events must not import");
            Assert(result.Skipped >= 1, "cancelled event must count as skipped");

            int before = routines.Count;
            IcsImportResult again = IcsImporter.ImportInto(routines, new[] { ics });
            Assert(routines.Count == before, "re-import must not duplicate routines");
            Assert(again.Added == 0 && again.Updated > 0, "re-import must update by ExternalId (added " + again.Added + ", updated " + again.Updated + ")");
        }

        static void TestIcsImportWriterExport()
        {
            // Mirrors the shapes in the author's real Google Calendar export:
            // Patreon Monday-Friday at 20:00 and Webnovel Tuesday-Thursday at
            // 21:00 in Asia/Dhaka, a multi-day all-day event without a summary,
            // an escaped-comma title, a Zoom location and a Bengali summary.
            string ics = string.Join("\r\n", new[]
            {
                "BEGIN:VCALENDAR",
                "VERSION:2.0",
                "PRODID:-//Google Inc//Google Calendar 70.9054//EN",
                "BEGIN:VTIMEZONE",
                "TZID:Asia/Dhaka",
                "BEGIN:STANDARD",
                "DTSTART:19700101T000000",
                "TZOFFSETFROM:+0600",
                "TZOFFSETTO:+0600",
                "END:STANDARD",
                "END:VTIMEZONE",
                "BEGIN:VEVENT",
                "DTSTART;TZID=Asia/Dhaka:20270101T200000",
                "DTEND;TZID=Asia/Dhaka:20270101T203000",
                "RRULE:FREQ=WEEKLY;BYDAY=MO,TU,WE,TH,FR",
                "UID:patreon-series@google.com",
                "DESCRIPTION:Publish 1 chapter on Patreon (Mon-Fri cadence).\\nToday: Ch 001.",
                "SUMMARY:Patreon Chapter Post",
                "END:VEVENT",
                "BEGIN:VEVENT",
                "DTSTART;TZID=Asia/Dhaka:20270105T210000",
                "DTEND;TZID=Asia/Dhaka:20270105T213000",
                "RRULE:FREQ=WEEKLY;BYDAY=TU,WE,TH",
                "UID:webnovel-series@google.com",
                "DESCRIPTION:Publish 1 chapter on Webnovel (Tue-Thu cadence).\\nCalculate X = latest Patreon chapter minus current Webnovel chapter.",
                "SUMMARY:Webnovel Chapter Post",
                "END:VEVENT",
                "BEGIN:VEVENT",
                "DTSTART;VALUE=DATE:20230409",
                "DTEND;VALUE=DATE:20230425",
                "UID:allday-span@google.com",
                "END:VEVENT",
                "BEGIN:VEVENT",
                "DTSTART;TZID=Asia/Dhaka:20230409T100000",
                "DTEND;TZID=Asia/Dhaka:20230409T103000",
                "UID:comma@google.com",
                "SUMMARY:2wqqqeruuyaqz\\, ",
                "END:VEVENT",
                "BEGIN:VEVENT",
                "DTSTART;TZID=Asia/Dhaka:20201116T200000",
                "DTEND;TZID=Asia/Dhaka:20201116T203000",
                "UID:demo@google.com",
                "SUMMARY:30 min Instabot Demo",
                "LOCATION:https://us02web.zoom.us/j/2751333928",
                "DESCRIPTION:A guided tour of the Instabot platform\\, including features\\, functionality and implementation",
                "END:VEVENT",
                "BEGIN:VEVENT",
                "DTSTART;TZID=Asia/Dhaka:20200811T080000",
                "DTEND;TZID=Asia/Dhaka:20200811T083000",
                "UID:bengali@google.com",
                "SUMMARY:স্যার ২",
                "END:VEVENT",
                "END:VCALENDAR"
            });

            var routines = new List<RoutineItem>();
            IcsImportResult result = IcsImporter.ImportInto(routines, new[] { ics });
            Assert(result.Added == 6 && result.Updated == 0 && routines.Count == 6, "writer export import counts wrong: " + result.Added + "/" + result.Updated + "/" + routines.Count);
            Assert(result.SummaryText().Contains("15-minute reminder"), "missing-alarm default should be reported: " + result.SummaryText());

            RoutineItem patreon = FindRoutine(routines, "patreon-series@google.com");
            RoutineItem webnovel = FindRoutine(routines, "webnovel-series@google.com");
            Assert(patreon != null && patreon.Kind == "weekly" && patreon.Title == "Patreon Chapter Post", "Patreon series must map to a native weekly routine");
            Assert(webnovel != null && webnovel.Kind == "weekly" && webnovel.Title == "Webnovel Chapter Post", "Webnovel series must map to a native weekly routine");

            // The importer keeps the event's wall-clock time (20:00 and 21:00)
            // and maps BYDAY straight onto the routine's weekly mask.
            Assert(patreon.DaysMask == 62, "Patreon Mon-Fri mask wrong: " + patreon.DaysMask);
            Assert(webnovel.DaysMask == 28, "Webnovel Tue-Thu mask wrong: " + webnovel.DaysMask);
            Assert(patreon.Minutes == 20 * 60, "Patreon start time wrong: " + patreon.Minutes);
            Assert(webnovel.Minutes == 21 * 60, "Webnovel start time wrong: " + webnovel.Minutes);

            DateTime weekStart = new DateTime(2027, 1, 4); // Monday
            List<DateTime> pOcc = RoutineSchedule.OccurrencesBetween(patreon, weekStart, weekStart.AddDays(6));
            List<DateTime> wOcc = RoutineSchedule.OccurrencesBetween(webnovel, weekStart, weekStart.AddDays(6));
            Assert(pOcc.Count == 5, "Patreon should fire five times in a Mon-Sun week, got " + pOcc.Count);
            Assert(wOcc.Count == 3, "Webnovel should fire three times in a Mon-Sun week, got " + wOcc.Count);
            Assert(pOcc[0] == new DateTime(2027, 1, 4, 20, 0, 0) && pOcc[4] == new DateTime(2027, 1, 8, 20, 0, 0), "Patreon fires Monday to Friday at 20:00");
            Assert(wOcc[0] == new DateTime(2027, 1, 5, 21, 0, 0) && wOcc[2] == new DateTime(2027, 1, 7, 21, 0, 0), "Webnovel fires Tuesday to Thursday at 21:00");

            RoutineItem span = FindRoutine(routines, "allday-span@google.com");
            Assert(span != null && span.Title == "(Untitled event)" && span.Date == "2023-04-09" && span.Minutes == -1,
                "all-day multi-day event wrong: " + (span == null ? "missing" : span.Title + " " + span.Date + " " + span.Minutes));
            Assert(span.Notes.Contains("multi-day event") && span.Notes.Contains("2023"), "multi-day notes missing: " + span.Notes);

            RoutineItem comma = FindRoutine(routines, "comma@google.com");
            Assert(comma != null && comma.Title == "2wqqqeruuyaqz,", "escaped comma title wrong: " + (comma == null ? "missing" : comma.Title));

            RoutineItem demo = FindRoutine(routines, "demo@google.com");
            Assert(demo != null && demo.Notes.Contains("Location: https://us02web.zoom.us/j/2751333928"), "Zoom location must land in notes: " + (demo == null ? "missing" : demo.Notes));
            Assert(demo.Notes.Contains("features, functionality and implementation"), "escaped commas in description must decode: " + demo.Notes);

            RoutineItem bengali = FindRoutine(routines, "bengali@google.com");
            Assert(bengali != null && bengali.Title == "স্যার ২", "Bengali summary must survive: " + (bengali == null ? "missing" : bengali.Title));

            IcsImportResult again = IcsImporter.ImportInto(routines, new[] { ics });
            Assert(routines.Count == 6 && again.Added == 0 && again.Updated == 6, "re-importing the export must update, not duplicate");
        }

        static RoutineItem FindRoutine(List<RoutineItem> routines, string externalId)
        {
            foreach (RoutineItem item in routines)
                if (item.ExternalId == externalId) return item;
            return null;
        }

        static int CountExternal(List<RoutineItem> routines, string prefix)
        {
            int n = 0;
            foreach (RoutineItem item in routines)
                if (item.ExternalId != null && item.ExternalId.StartsWith(prefix)) n++;
            return n;
        }

        static RoutineItem FindDated(List<RoutineItem> routines, string prefix, string date)
        {
            foreach (RoutineItem item in routines)
                if (item.ExternalId != null && item.ExternalId.StartsWith(prefix) && item.Date == date) return item;
            return null;
        }


        static void TestIcsImportHardening()
        {
            string ics = string.Join("\r\n", new[]
            {
                "BEGIN:VCALENDAR",
                "VERSION:2.0",
                "BEGIN:VTIMEZONE",
                "TZID:Custom/Fake-Zone",
                "BEGIN:STANDARD",
                "DTSTART:20200101T000000",
                "TZOFFSETFROM:+0530",
                "TZOFFSETTO:+0530",
                "END:STANDARD",
                "END:VTIMEZONE",
                "BEGIN:VEVENT",
                "UID:fake@test",
                "SUMMARY:Fake zone event",
                "DTSTART;TZID=Custom/Fake-Zone:20270210T090000",
                "END:VEVENT",
                "BEGIN:VEVENT",
                "UID:fakeq@test",
                "SUMMARY:Quoted zone event",
                "DTSTART;TZID=\"Custom/Fake-Zone\":20270210T090000",
                "END:VEVENT",
                "BEGIN:VEVENT",
                "UID:meet@test",
                "SUMMARY:Call with editor",
                "DTSTART:20270212T150000",
                "X-GOOGLE-CONFERENCE:https://meet.google.com/abc-defg-hij",
                "END:VEVENT",
                "BEGIN:VEVENT",
                "UID:notitle@test",
                "DTSTART:20270203T120000",
                "END:VEVENT",
                "BEGIN:VEVENT",
                "UID:setpos@test",
                "SUMMARY:Last weekday post",
                "DTSTART:20270226T090000",
                "RRULE:FREQ=MONTHLY;BYDAY=MO,TU,WE,TH,FR;BYSETPOS=-1",
                "END:VEVENT",
                "BEGIN:VEVENT",
                "UID:split@test",
                "SUMMARY:Daily chapter push",
                "DTSTART:20270201T100000",
                "RRULE:FREQ=DAILY;COUNT=10",
                "END:VEVENT",
                "BEGIN:VEVENT",
                "UID:split@test",
                "RECURRENCE-ID;RANGE=THISANDFUTURE:20270205T100000",
                "SUMMARY:Daily chapter push (evenings)",
                "DTSTART:20270205T180000",
                "RRULE:FREQ=DAILY;COUNT=3",
                "END:VEVENT",
                "BEGIN:VEVENT",
                "UID:sir@test",
                "SUMMARY:[BENGALI TITLE PLACEHOLDER]",
                "DTSTART:20270815T110000",
                "END:VEVENT",
                "END:VCALENDAR"
            });
            ics = ics.Replace("[BENGALI TITLE PLACEHOLDER]", "স্যার এর সাথে কল");

            var routines = new List<RoutineItem>();
            IcsImporter.ImportInto(routines, new[] { ics });

            // VTIMEZONE-defined fixed offset (+05:30) must drive conversion
            // when no system zone matches the TZID (quoted or not).
            DateTime expectedFake = TimeZoneInfo.ConvertTimeFromUtc(new DateTime(2027, 2, 10, 3, 30, 0, DateTimeKind.Utc), TimeZoneInfo.Local);
            foreach (string uid in new[] { "fake@test", "fakeq@test" })
            {
                RoutineItem item = FindRoutine(routines, uid);
                Assert(item != null, uid + " must import via its VTIMEZONE");
                Assert(item.Date == expectedFake.ToString("yyyy-MM-dd") && item.Minutes == expectedFake.Hour * 60 + expectedFake.Minute,
                    uid + " must convert with the VTIMEZONE offset (got " + item.Date + " +" + item.Minutes + "m, want " + expectedFake + ")");
            }

            RoutineItem meet = FindRoutine(routines, "meet@test");
            Assert(meet != null && meet.Notes.Contains("Google Meet") && meet.Notes.Contains("meet.google.com/abc-defg-hij"),
                "Google Meet link must land in the notes, got: " + (meet == null ? "<missing>" : meet.Notes));

            RoutineItem notitle = FindRoutine(routines, "notitle@test");
            Assert(notitle != null && notitle.Title == "(Untitled event)", "missing SUMMARY must become (Untitled event)");

            RoutineItem sir = FindRoutine(routines, "sir@test");
            Assert(sir != null && sir.Title.Contains("স্যার"), "non-ASCII (Bengali) titles must survive the import");

            // BYSETPOS=-1 over weekdays = last weekday of each month.
            Assert(CountExternal(routines, "setpos@test|") >= 24, "BYSETPOS monthly series must expand for years, got " + CountExternal(routines, "setpos@test|"));
            Assert(FindDated(routines, "setpos@test|", "2027-02-26") != null, "last weekday of Feb 2027 is Fri Feb 26");
            Assert(FindDated(routines, "setpos@test|", "2027-03-31") != null, "last weekday of Mar 2027 is Wed Mar 31");
            Assert(FindDated(routines, "setpos@test|", "2027-03-30") == null, "Mar 30 must not be imported by a BYSETPOS=-1 rule");

            // THISANDFUTURE split: master stops before Feb 5, evenings take over.
            Assert(CountExternal(routines, "split@test|") == 7, "split series total wrong: " + CountExternal(routines, "split@test|"));
            Assert(CountExternal(routines, "split@test|R") == 3, "split sub-series must have its 3 evening occurrences");
            RoutineItem feb4 = FindDated(routines, "split@test|2027", "2027-02-04");
            Assert(feb4 != null && feb4.Minutes == 10 * 60, "master series must keep Feb 4 at 10:00");
            RoutineItem feb5 = FindDated(routines, "split@test|", "2027-02-05");
            Assert(feb5 != null && feb5.Minutes == 18 * 60, "Feb 5 must come from the split series at 18:00, got " + (feb5 == null ? "<missing>" : feb5.Minutes.ToString()));
            Assert(FindDated(routines, "split@test|R", "2027-02-07") != null, "split series must run Feb 5-7");
        }


        static void TestStickyNotes()
        {
            string root = TempDirectory("stickies");
            try
            {
                Assert(StickyNoteStore.Load(root).Count == 0, "missing sticky file must load as empty");

                var item = new StickyNoteItem
                {
                    Text = "Call the editor at six\nSecond line here",
                    LinkedFile = "Novel/Chapter 3.md",
                    X = 640,
                    Y = 120,
                    Width = 260,
                    Height = 200,
                    Visible = true,
                    AlwaysOnTop = false,
                    Opacity = 0.65
                };
                StickyNoteStore.Save(root, new List<StickyNoteItem> { item });

                List<StickyNoteItem> loaded = StickyNoteStore.Load(root);
                Assert(loaded.Count == 1, "sticky round trip must load one note, got " + loaded.Count);
                StickyNoteItem back = loaded[0];
                Assert(back.Text == item.Text && back.LinkedFile == item.LinkedFile, "sticky text/link must round trip");
                Assert(back.X == 640 && back.Y == 120 && back.Width == 260 && back.Height == 200, "sticky geometry must round trip");
                Assert(back.AlwaysOnTop == false && back.Visible && Math.Abs(back.Opacity - 0.65) < 0.001, "sticky flags/opacity must round trip");
                Assert(back.FirstLine() == "Call the editor at six", "FirstLine wrong: " + back.FirstLine());

                var fresh = new StickyNoteItem();
                Assert(fresh.Width >= 170 && fresh.Height >= 110 && fresh.Visible && fresh.AlwaysOnTop && fresh.Opacity == 1.0, "sticky defaults wrong");
                Assert(!string.IsNullOrEmpty(fresh.Id) && !string.IsNullOrEmpty(fresh.Created), "sticky id/created must default");

                File.WriteAllText(StickyNoteStore.PathFor(root), "{not json", new UTF8Encoding(false));
                try { File.Delete(StickyNoteStore.PathFor(root) + ".bak"); } catch { }
                Assert(StickyNoteStore.Load(root).Count == 0, "corrupt sticky file must fall back to empty");
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }


        static void TestModernTheme()
        {
            NotePalette light = NotePalette.Create(false);
            NotePalette dark = NotePalette.Create(true);
            Assert(!light.Dark && dark.Dark, "palette Dark flags wrong");
            Assert(light.Editor.R > 248 && light.Editor.G > 248 && light.Editor.B > 248, "light editor must be white");
            Assert(dark.Editor.R < 60 && dark.Editor.G < 60 && dark.Editor.B < 60, "dark editor must be dark");
            Assert(light.Text.R < 80, "light text must be dark");
            Assert(dark.Text.R > 180, "dark text must be light");
            Assert(light.Accent.B > light.Accent.R + 60, "light accent must be blue-dominant");
            Assert(dark.Accent.B > dark.Accent.R + 60, "dark accent must be blue-dominant");
            foreach (Color c in new[] { light.Window, light.Panel, light.Border, dark.Window, dark.Panel, dark.Editor, dark.Border })
            {
                int max = Math.Max(c.R, Math.Max(c.G, c.B));
                int min = Math.Min(c.R, Math.Min(c.G, c.B));
                Assert(max - min <= 4, "neutral surface must stay neutral: " + c);
            }
            Assert(ModernMenuRenderer.Create(light) != null, "modern menu renderer must be creatable");
            Assert(ModernMenuRenderer.Create(dark) != null, "modern menu renderer must be creatable for dark too");
        }


        static void TestImageAttachments()
        {
            string root = TempDirectory("images");
            try
            {
                string notesDir = Path.Combine(root, "notes");
                string srcDir = Path.Combine(root, "src");
                Directory.CreateDirectory(notesDir);
                Directory.CreateDirectory(srcDir);
                string src = Path.Combine(srcDir, "My Screenshot!.PNG");
                File.WriteAllBytes(src, new byte[] { 1, 2, 3, 4 });

                Assert(ImageAttachments.IsImageFile(src), "png must be recognised as image");
                Assert(!ImageAttachments.IsImageFile(Path.Combine(srcDir, "chapter.md")), "markdown must not be an image");
                Assert(ImageAttachments.AltTextFor(src) == "My Screenshot", "alt text wrong: " + ImageAttachments.AltTextFor(src));

                var stamp = new DateTime(2027, 1, 2, 3, 4, 5);
                string dest = ImageAttachments.SaveImageFile(src, root, stamp);
                Assert(File.Exists(dest), "copied image must exist in attachments");
                Assert(Path.GetFileName(dest) == "20270102-030405-My-Screenshot.png", "attachment naming wrong: " + Path.GetFileName(dest));

                string dest2 = ImageAttachments.SaveImageFile(src, root, stamp);
                Assert(dest2 != dest && File.Exists(dest2), "same-second collision must uniquify");

                string md = ImageAttachments.MarkdownFor(dest, notesDir, "My Screenshot");
                Assert(md == "![My Screenshot](../attachments/20270102-030405-My-Screenshot.png)", "markdown reference wrong: " + md);

                string resolved = ImageAttachments.ResolveImagePath("../attachments/20270102-030405-My-Screenshot.png", notesDir);
                Assert(resolved == Path.GetFullPath(dest), "resolve round trip wrong: " + resolved);
                Assert(ImageAttachments.ResolveImagePath("https://example.com/x.png", notesDir) == null, "remote images must not resolve locally");
                Assert(ImageAttachments.ResolveImagePath("javascript:alert(1)", notesDir) == null, "scheme-ish targets must not resolve");

                using (var bmp = new Bitmap(4, 4))
                {
                    string png = ImageAttachments.SaveImage(bmp, root, stamp);
                    Assert(File.Exists(png) && png.EndsWith(".png"), "clipboard image must save as png");
                }

                Assert(SafeMarkdown.IsSafeRelativePath("attachments/a.png"), "relative attachment path must be safe");
                Assert(!SafeMarkdown.IsSafeRelativePath("javascript:alert(1)"), "javascript: must be unsafe");
                Assert(!SafeMarkdown.IsSafeRelativePath("//evil.example/x.png"), "protocol-relative must be unsafe");
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }


        static void TestMarkdownLinks()
        {
            string text = "See ![shot](attachments/a.png) and [site](https://example.com) end";
            string target;
            bool isImage;
            Assert(MarkdownLinks.TryParseAt(text, text.IndexOf("shot"), out target, out isImage), "image token must parse");
            Assert(isImage && target == "attachments/a.png", "image target wrong: " + target);
            Assert(MarkdownLinks.TryParseAt(text, text.IndexOf("example"), out target, out isImage), "link token must parse");
            Assert(!isImage && target == "https://example.com", "link target wrong: " + target);
            Assert(!MarkdownLinks.TryParseAt(text, 0, out target, out isImage), "plain text must not parse as a link");
            Assert(!MarkdownLinks.TryParseAt(text, text.Length - 1, out target, out isImage), "trailing text must not parse as a link");
            string titled = "![a](attachments/b.png \"Title\")";
            Assert(MarkdownLinks.TryParseAt(titled, 3, out target, out isImage) && target == "attachments/b.png", "titled image target wrong: " + target);
            Assert(MarkdownLinks.IsNoteFile("chapter.md") && !MarkdownLinks.IsNoteFile("pic.png"), "note-file check wrong");
        }


        static void TestHostileInputs()
        {
            // --- Markdown rendering: attribute breakout and scheme smuggling ---
            string html = SafeMarkdown.ToHtml("![x](a.png\"onerror=\"alert(1))", "t");
            Assert(!html.Contains("\"onerror=\""), "img src quote-breakout must be encoded: " + html);
            Assert(!SafeMarkdown.ToHtml("![x](data:text/html;base64,PHNjcmlwdD4=)", "t").Contains("<img"), "data: images must not emit <img>");
            Assert(!SafeMarkdown.ToHtml("[x](javascript:alert(1))", "t").Contains("href=\"javascript:"), "javascript: links must be stripped");
            Assert(SafeMarkdown.ToHtml("![x](attachments/a.png)", "t").Contains("<img src=\"attachments/a.png\""), "local attachment must emit <img>");

            // --- Path safety: traversal and reserved names ---
            Assert(Snapshots.SanitizeTitle("../../evil") == "Chapter", "traversal title must collapse to Chapter");
            Assert(Snapshots.SanitizeTitle("..") == "Chapter", "dotdot title must collapse");
            Assert(PathSafety.SafeFileName("CON.txt") == null, "reserved device name must be rejected");
            Assert(PathSafety.SafeFileName("a/b") == null, "separator in name must be rejected");
            Assert(!PathSafety.IsWithin(@"C:\notes", @"C:\notes\..\windows\evil.md", false), "escape via .. must be outside");
            Assert(PathSafety.IsWithin(@"C:\notes", @"C:\notes\sub\a.md", false), "inside path must be within");

            // --- Image path resolution: schemes never resolve to local files ---
            Assert(ImageAttachments.ResolveImagePath("data:image/png;base64,AAAA", @"C:\notes") == null, "data: URI must not resolve");
            Assert(ImageAttachments.ResolveImagePath("https://example.com/a.png", @"C:\notes") == null, "https must not resolve locally");

            // --- Link-at-caret on a pathological line must stay fast (windowed scan) ---
            var sb = new StringBuilder();
            sb.Append('!', 30000);
            sb.Append('[', 30000);
            string hostile = sb.ToString();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            string target;
            bool isImage;
            bool found = MarkdownLinks.TryParseAt(hostile, 45000, out target, out isImage);
            watch.Stop();
            Assert(!found, "bracket flood must not parse as a link");
            Assert(watch.ElapsedMilliseconds < 2000, "link scan must stay fast on hostile lines: " + watch.ElapsedMilliseconds + "ms");

            // --- RoutineSchedule: absurd ranges clamp instead of flooding ---
            var daily = new RoutineItem { Title = "d", Kind = "daily", Minutes = 600, Enabled = true };
            List<DateTime> many = RoutineSchedule.OccurrencesBetween(daily, new DateTime(2027, 1, 1), DateTime.MaxValue);
            Assert(many.Count == 3661, "occurrences must clamp to ~10 years, got " + many.Count);
            List<DateTime> edge = RoutineSchedule.OccurrencesBetween(daily, DateTime.MaxValue.AddDays(-2), DateTime.MaxValue);
            Assert(edge.Count <= 3, "edge-of-time range must not throw or flood, got " + edge.Count);

            // --- ICS importer: hostile documents are bounded, never fatal ---
            var items = new List<RoutineItem>();
            string flood = "BEGIN:VCALENDAR\r\nBEGIN:VEVENT\r\nUID:flood1\r\nDTSTART:20270101T090000\r\nSUMMARY:Flood\r\nRRULE:FREQ=DAILY;COUNT=100000000\r\nEND:VEVENT\r\nEND:VCALENDAR";
            IcsImporter.ImportInto(items, new List<string> { flood });
            Assert(items.Count <= 1000, "COUNT flood must cap at the per-series limit, got " + items.Count);

            string[] hostileDocs =
            {
                "BEGIN:VCALENDAR\r\nBEGIN:VEVENT\r\nUID:x\r\nDTSTART:20270230T250000\r\nSUMMARY:Bad\r\nEND:VEVENT\r\nEND:VCALENDAR",
                "not a calendar at all",
                "",
                "BEGIN:VEVENT\r\nUID:unclosed\r\nDTSTART:20270101T090000\r\nSUMMARY:Never closed",
                "BEGIN:VCALENDAR\r\nBEGIN:VEVENT\r\nUID:y\r\nDTSTART:20270101T090000\r\nSUMMARY:Monthly\r\nRRULE:FREQ=MONTHLY;BYMONTHDAY=31;BYSETPOS=999\r\nEND:VEVENT\r\nEND:VCALENDAR"
            };
            foreach (string doc in hostileDocs)
            {
                var list = new List<RoutineItem>();
                IcsImporter.ImportInto(list, new List<string> { doc }); // must not throw
            }

            // --- Shell protocol handlers must never execute from note text ---
            Assert(!MarkdownLinks.IsSafeExternalUrl("msdt:/id%20PCWDiagnostic"), "msdt: must be refused");
            Assert(!MarkdownLinks.IsSafeExternalUrl("search-ms:query=foo"), "search-ms: must be refused");
            Assert(!MarkdownLinks.IsSafeExternalUrl("javascript:alert(1)"), "javascript: refused");
            Assert(!MarkdownLinks.IsSafeExternalUrl("data:text/html,<script>1</script>"), "data: refused");
            Assert(!MarkdownLinks.IsSafeExternalUrl("file:///C:/Windows/win.ini"), "file: is not an external url");
            Assert(!MarkdownLinks.IsSafeExternalUrl("custom-app://launch"), "custom protocol refused");
            Assert(!MarkdownLinks.IsSafeExternalUrl(" http://example.com"), "padded url refused");
            Assert(!MarkdownLinks.IsSafeExternalUrl("http://exa mple.com"), "space-in-url refused");
            Assert(MarkdownLinks.IsSafeExternalUrl("https://example.com/x"), "https allowed");
            Assert(MarkdownLinks.IsSafeExternalUrl("HTTPS://example.com/x"), "uppercase scheme allowed");
            Assert(MarkdownLinks.IsSafeExternalUrl("mailto:a@b.com"), "mailto allowed");
            Assert(!MarkdownLinks.IsSafeExternalUrl("example.com/path"), "relative is not external");

            // --- UNC / network paths never resolve (SMB/NTLM leak via F9 or viewer) ---
            Assert(ImageAttachments.ResolveImagePath(@"\\evil.example\share\a.png", @"C:\notes") == null, "UNC must not resolve");
            Assert(ImageAttachments.ResolveImagePath("file://evil.example/share/a.png", @"C:\notes") == null, "file:// UNC must not resolve");
            Assert(ImageAttachments.ResolveImagePath("//evil.example/share/a.png", @"C:\notes") == null, "protocol-relative UNC must not resolve");

            // --- Scoped resolution for passive rendering ---
            Assert(ImageAttachments.ResolveImagePath("../attachments/a.png", @"C:\notes\ch", @"C:\notes") == @"C:\notes\attachments\a.png", "scoped inside root ok");
            Assert(ImageAttachments.ResolveImagePath("../../secret.png", @"C:\notes\ch", @"C:\notes") == null, "scoped escape refused");
            Assert(ImageAttachments.ResolveImagePath(@"D:\media\a.png", @"C:\notes", @"C:\notes") == null, "scoped absolute outside refused");

            // --- Image bombs: pixel limit pure checks ---
            Assert(ImageAttachments.IsWithinPixelLimit(6000, 4000), "24MP ok");
            Assert(!ImageAttachments.IsWithinPixelLimit(10000, 5001), "over-50MP refused");
            Assert(!ImageAttachments.IsWithinPixelLimit(0, 100), "zero width refused");
            Assert(!ImageAttachments.IsWithinPixelLimit(-5, 100), "negative refused");

            // --- Pipe reader: overlong lines skipped, following lines still delivered ---
            using (var sr = new StringReader("short.md\n" + new string('x', 5000) + "\nnever.md\n"))
            {
                Assert(Program.ReadLimitedLine(sr) == "short.md", "pipe line 1 must pass");
                Assert(Program.ReadLimitedLine(sr) == "never.md", "one junk line must not discard the files after it");
                Assert(Program.ReadLimitedLine(sr) == null, "EOF after the skipped line");
            }
            Assert(Program.ReadLimitedLine(new StringReader("")) == null, "pipe EOF must be null");
            Assert(Program.ReadLimitedLine(new StringReader("only.md")) == "only.md", "unterminated last pipe line ok");
            var pipeSecurity = Program.CreatePipeSecurity();
            Assert(pipeSecurity == null || !pipeSecurity.AreAccessRulesProtected, "pipe security must be constructible");

            // --- JSON stores: depth bomb + oversize files fall back, never die ---
            Assert(!JsonFileStore.HasExcessiveDepth("{\"a\":[1,2,{\"b\":\"[[[[\"}]}", 100), "normal json ok");
            Assert(JsonFileStore.HasExcessiveDepth(new string('[', 5000), 100), "deep nesting detected");
            Assert(!JsonFileStore.HasExcessiveDepth("{\"a\":\"\\\"[[[[[[\"}", 100), "brackets inside strings ignored");
            string jsonRoot = TempDirectory("jsonhostile");
            try
            {
                string mainPath = Path.Combine(jsonRoot, "store.json");
                File.WriteAllText(mainPath + ".bak", "{\"a\":\"b\"}");
                using (var fs = new FileStream(mainPath, FileMode.CreateNew, FileAccess.Write))
                    fs.SetLength(JsonFileStore.MaxStoreBytes + 1);
                var fallback = JsonFileStore.LoadWithBackup<Dictionary<string, string>>(mainPath);
                Assert(fallback != null && fallback["a"] == "b", "oversize main store must fall back to .bak");

                File.WriteAllText(mainPath, new string('[', 5000) + new string(']', 5000));
                var fallback2 = JsonFileStore.LoadWithBackup<Dictionary<string, string>>(mainPath);
                Assert(fallback2 != null && fallback2["a"] == "b", "depth-bomb main store must fall back to .bak");
            }
            finally
            {
                try { Directory.Delete(jsonRoot, true); } catch { }
            }

            // --- Markdown regex floods must stay fast ---
            var mdWatch = System.Diagnostics.Stopwatch.StartNew();
            SafeMarkdown.ToHtml(new string('-', 60000) + "!", "t");
            var starText = new StringBuilder();
            for (int i = 0; i < 20000; i++) starText.Append("**a");
            SafeMarkdown.ToHtml(starText.ToString(), "t");
            var ruleText = new StringBuilder();
            for (int i = 0; i < 30000; i++) ruleText.Append("- ");
            ruleText.Append('!');
            PostingText.Convert(ruleText.ToString(), false);
            mdWatch.Stop();
            Assert(mdWatch.ElapsedMilliseconds < 5000, "markdown floods must stay fast: " + mdWatch.ElapsedMilliseconds + "ms");

            // --- ICS whole-import budgets ---
            var floodItems = new List<RoutineItem>();
            var floodSb = new StringBuilder("BEGIN:VCALENDAR\r\n");
            for (int i = 0; i < 12000; i++)
                floodSb.Append("BEGIN:VEVENT\r\nUID:e").Append(i).Append("\r\nDTSTART:20270101T090000\r\nSUMMARY:E").Append(i).Append("\r\nEND:VEVENT\r\n");
            floodSb.Append("END:VCALENDAR");
            IcsImporter.ImportInto(floodItems, new List<string> { floodSb.ToString() });
            Assert(floodItems.Count <= 10000, "event budget must cap imports, got " + floodItems.Count);

            var seriesItems = new List<RoutineItem>();
            var seriesSb = new StringBuilder("BEGIN:VCALENDAR\r\n");
            for (int i = 0; i < 100; i++)
                seriesSb.Append("BEGIN:VEVENT\r\nUID:s").Append(i).Append("\r\nDTSTART:20270101T090000\r\nSUMMARY:S").Append(i).Append("\r\nRRULE:FREQ=DAILY;COUNT=1000\r\nEND:VEVENT\r\n");
            seriesSb.Append("END:VCALENDAR");
            IcsImporter.ImportInto(seriesItems, new List<string> { seriesSb.ToString() });
            Assert(seriesItems.Count > 0 && seriesItems.Count <= 20000, "materialized budget must cap expansion, got " + seriesItems.Count);

            var lineFlood = new StringBuilder();
            for (int i = 0; i < 1000001; i++) lineFlood.Append("x\n");
            var lineItems = new List<RoutineItem>();
            IcsImporter.ImportInto(lineItems, new List<string> { lineFlood.ToString() });
            Assert(lineItems.Count == 0, "line-flood text must be skipped wholesale");

            // Year-9999 DTSTART + oversized summary: bounded, truncated, no throw.
            var edgeItems = new List<RoutineItem>();
            string edgeDoc = "BEGIN:VCALENDAR\r\nBEGIN:VEVENT\r\nUID:edge\r\nDTSTART:99991231T090000\r\nSUMMARY:" + new string('x', 5000) + "\r\nRRULE:FREQ=DAILY;COUNT=5\r\nEND:VEVENT\r\nEND:VCALENDAR";
            IcsImporter.ImportInto(edgeItems, new List<string> { edgeDoc });
            foreach (RoutineItem it in edgeItems) Assert(it.Title == null || it.Title.Length <= 500, "edge title must be truncated");

            var longItems = new List<RoutineItem>();
            IcsImporter.ImportInto(longItems, new List<string> { "BEGIN:VCALENDAR\r\nBEGIN:VEVENT\r\nUID:long\r\nDTSTART:20270101T090000\r\nSUMMARY:" + new string('y', 5000) + "\r\nEND:VEVENT\r\nEND:VCALENDAR" });
            Assert(longItems.Count == 1 && longItems[0].Title.Length <= 500, "long summary must truncate to title cap");
        }

        // Every dialog must survive construction with real layout bounds: a
        // SplitContainer whose min sizes exceed its pre-dock width throws in
        // ApplyPanel2MinSize (CalendarDialog shipped that crash once).
        static void TestMonthView()
        {
            using (var view = new MonthView(NotePalette.Create(false)))
            {
                view.SelectedDate = new DateTime(2000, 1, 1);
                var events = new List<DateTime>();
                view.SelectedDateChanged += delegate { events.Add(view.SelectedDate); };
                view.SetDate(new DateTime(2027, 1, 15, 18, 30, 0));
                Assert(view.SelectedDate == new DateTime(2027, 1, 15), "month view normalises selection to a date");
                Assert(view.DisplayedMonth == new DateTime(2027, 1, 1), "month view shows the selected month");
                Assert(events.Count == 1 && events[0] == new DateTime(2027, 1, 15), "month view raises selection change once");
                view.SetDate(new DateTime(2027, 1, 15));
                Assert(events.Count == 1, "same-day selection must not raise again");
                view.NextMonth();
                Assert(view.DisplayedMonth == new DateTime(2027, 2, 1), "next month");
                Assert(view.SelectedDate == new DateTime(2027, 1, 15) && events.Count == 1, "browsing months must not change selection");
                view.PreviousMonth();
                view.PreviousMonth();
                Assert(view.DisplayedMonth == new DateTime(2026, 12, 1), "previous month across year boundary");
                view.SetDate(new DateTime(2026, 8, 3));
                Assert(view.DisplayedMonth == new DateTime(2026, 8, 1), "SetDate brings month into view");

                view.SetDate(new DateTime(2027, 1, 1));
                DayOfWeek firstDow = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
                Assert(view.CellDate(0, 0).DayOfWeek == firstDow, "grid starts on the first day of the week");
                Assert(view.CellDate(0, 0) <= new DateTime(2027, 1, 1) && view.CellDate(0, 0) > new DateTime(2026, 12, 18), "grid leading days");
                Assert(view.CellDate(6, 5) == view.CellDate(0, 0).AddDays(41), "grid has 42 consecutive days");
                bool sawFirst = false, sawLast = false;
                for (int row = 0; row < 6; row++)
                {
                    for (int col = 0; col < 7; col++)
                    {
                        DateTime day = view.CellDate(col, row);
                        if (day == new DateTime(2027, 1, 1)) sawFirst = true;
                        if (day == new DateTime(2027, 1, 31)) sawLast = true;
                    }
                }
                Assert(sawFirst && sawLast, "grid covers first and last day of the month");

                view.MarkedDates = new[] { new DateTime(2027, 1, 5, 20, 0, 0), new DateTime(2027, 1, 5) };
                Assert(view.MarkedDates.Length == 1 && view.MarkedDates[0] == new DateTime(2027, 1, 5), "marked dates dedupe and normalise");
            }
        }

        static T FindDescendant<T>(Control root) where T : Control
        {
            if (root == null) return null;
            foreach (Control child in root.Controls)
            {
                T match = child as T;
                if (match != null) return match;
                match = FindDescendant<T>(child);
                if (match != null) return match;
            }
            return null;
        }

        static void TestDialogConstruction()
        {
            string root = TempDirectory("dialogs");
            Directory.CreateDirectory(root);
            try
            {
                NotePalette palette = NotePalette.Create(false);
                using (var dialog = new CalendarDialog(new List<RoutineItem>(), palette, null, root))
                {
                    LayoutNow(dialog);
                    bool sawSplit = false;
                    foreach (Control control in dialog.Controls)
                    {
                        SplitContainer split = control as SplitContainer;
                        if (split == null) continue;
                        sawSplit = true;
                        Assert(split.Panel1MinSize == 300 && split.Panel2MinSize == 340, "calendar split min sizes drifted");
                        Assert(split.Width >= split.Panel1MinSize + split.Panel2MinSize, "calendar split too narrow at construction: " + split.Width);
                        Assert(split.SplitterDistance >= split.Panel1MinSize && split.SplitterDistance <= split.Width - split.Panel2MinSize, "calendar splitter distance out of range: " + split.SplitterDistance);
                    }
                    Assert(sawSplit, "calendar body split missing");
                    Panel calendarHeader = null;
                    SplitContainer calendarBody = null;
                    foreach (Control c in dialog.Controls)
                    {
                        if (c is Panel && c.Dock == DockStyle.Top) calendarHeader = (Panel)c;
                        if (c is SplitContainer) calendarBody = (SplitContainer)c;
                    }
                    Assert(calendarHeader != null && calendarBody != null, "calendar header or body missing");
                    Assert(calendarBody.Top >= calendarHeader.Bottom, "calendar body must start below the header: " + calendarBody.Top + " < " + calendarHeader.Bottom);
                    Assert(calendarBody.Bottom <= dialog.ClientSize.Height, "calendar body runs past the client area");
                    MonthView month = FindDescendant<MonthView>(dialog);
                    Assert(month != null, "calendar month view missing");
                    Assert(month.Width >= 280 && month.Height >= 220, "calendar month view too small: " + month.Size);
                }
                using (new ShortcutsDialog(palette)) { }
                using (var dialog = new QuickOpenDialog(root, palette)) { }
                using (new JumpToHeadingDialog(new List<TocEntry>(), palette)) { }
                using (new PlannerDialog(null, palette)) { }
                using (new RevisionChecklistDialog(root, "key", "Chapter 1", palette)) { }
                using (var editor = new RichTextBox())
                using (new SpellCheckDialog(editor, new List<SpellingIssue>(), palette)) { }
                using (new AboutDialog("2.19.0", palette)) { }
                using (var reminder = new ReminderDialog(new RoutineItem { Title = "Write", Notes = "Three pages before noon." }, DateTime.Today.AddHours(9), false, palette))
                {
                    LayoutNow(reminder);
                    Panel reminderFooter = null;
                    FlowLayoutPanel reminderButtons = null;
                    foreach (Control c in reminder.Controls)
                    {
                        if (c is Panel && c.Dock == DockStyle.Bottom) reminderFooter = (Panel)c;
                        foreach (Control child in c.Controls)
                            if (child is FlowLayoutPanel) reminderButtons = (FlowLayoutPanel)child;
                    }
                    Assert(reminderFooter != null && reminderButtons != null, "reminder footer parts missing");
                    Assert(reminderButtons.Controls.Count == 4, "reminder expected four actions");
                    foreach (Control b in reminderButtons.Controls)
                    {
                        Assert(b.Left >= 0 && b.Right <= reminderButtons.ClientSize.Width, "reminder button clipped: " + b.Text + " bounds=" + b.Bounds + " row=" + reminderButtons.ClientSize);
                        Assert(b.Top >= 0 && b.Bottom <= reminderButtons.ClientSize.Height, "reminder button clipped vertically: " + b.Text);
                    }
                    foreach (Control c in reminder.Controls)
                    {
                        if (c is Label)
                            Assert(c.Bottom <= reminderFooter.Top, "reminder label overlaps the footer: " + c.Text);
                    }
                }
                using (var sticky = new StickyNoteForm(new StickyNoteItem { Text = "Remember: the clockmaker's bird ticks twice before dawn.", Width = 280, Height = 190 }, palette, null, null, null, null, null))
                {
                    LayoutNow(sticky);
                    Label stickyFooter = null;
                    Label stickyTitle = null;
                    foreach (Control child in sticky.Controls)
                    {
                        if (child is Label && child.Anchor == (AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right)) stickyFooter = (Label)child;
                        foreach (Control grand in child.Controls)
                            if (grand is Label && ((Label)grand).AutoEllipsis) stickyTitle = (Label)grand;
                    }
                    Assert(stickyFooter != null && stickyFooter.Text.Contains("drag title bar to move"), "sticky footer hint missing");
                    Assert(TextRenderer.MeasureText(stickyFooter.Text, stickyFooter.Font).Width <= stickyFooter.Width, "sticky footer hint must fit: " + stickyFooter.Text);
                    Assert(stickyTitle != null && stickyTitle.Text == "Remember: the clockmaker's bird ticks twice before dawn.", "sticky title must keep the full first line for ellipsis");
                }

                // Docking order and footer geometry regressions: WinForms docks the
                // last-added control first, so a late Fill panel buries Top/Fill
                // headers and footer buttons laid out from ClientSize before docking
                // used to sit outside the visible window.
                using (var settings = new SettingsDialog(new AppSettings { NotesFolder = root }, palette, false))
                {
                    LayoutNow(settings);
                    Panel top = null, bottom = null, fill = null;
                    foreach (Control c in settings.Controls)
                    {
                        if (c.Dock == DockStyle.Top) top = c as Panel;
                        else if (c.Dock == DockStyle.Bottom) bottom = c as Panel;
                        else if (c.Dock == DockStyle.Fill) fill = c as Panel;
                    }
                    Assert(top != null && bottom != null && fill != null, "settings docking panels missing");
                    Assert(fill.Top >= top.Bottom, "settings scroll must start below the header: " + fill.Top + " < " + top.Bottom);
                    Assert(fill.Bottom <= bottom.Top, "settings scroll must end above the footer: " + fill.Bottom + " > " + bottom.Top);
                    Assert(bottom.Controls.Count >= 2, "settings footer buttons missing");
                    foreach (Control b in bottom.Controls)
                    {
                        Assert(b.Left >= 0 && b.Right <= bottom.ClientSize.Width, "settings footer button outside footer: " + b.Text + " right=" + b.Right + " width=" + bottom.ClientSize.Width);
                        Assert(b.Top >= 0 && b.Bottom <= bottom.ClientSize.Height, "settings footer button outside footer height: " + b.Text);
                    }
                }

                using (var routine = new RoutineEditDialog(null, DateTime.Today, root, palette))
                {
                    LayoutNow(routine);
                    Panel body = null;
                    foreach (Control c in routine.Controls)
                        if (c.Dock == DockStyle.Fill) body = c as Panel;
                    Assert(body != null, "routine body panel missing");
                    foreach (Control c in body.Controls)
                    {
                        if (!(c is Label) && !(c is CheckBox)) continue;
                        Assert(c.Right <= body.ClientSize.Width, "routine label clipped on the right: " + c.Text + " right=" + c.Right + " width=" + body.ClientSize.Width);
                    }
                }

                using (var shortcuts = new ShortcutsDialog(palette))
                {
                    LayoutNow(shortcuts);
                    ListBox list = null;
                    Label footer = null;
                    var tops = new List<Panel>();
                    foreach (Control c in shortcuts.Controls)
                    {
                        if (c is ListBox) list = (ListBox)c;
                        else if (c.Dock == DockStyle.Bottom) footer = c as Label;
                        else if (c.Dock == DockStyle.Top) tops.Add(c as Panel);
                    }
                    Assert(list != null && footer != null && tops.Count == 2, "shortcuts docking parts missing");
                    tops.Sort(delegate(Panel a, Panel b) { return a.Top.CompareTo(b.Top); });
                    Assert(tops[0].Top == 0 && tops[1].Top >= tops[0].Bottom, "shortcuts header/filter order wrong");
                    Assert(list.Top >= tops[1].Bottom, "shortcuts list must sit below the filter box: " + list.Top + " < " + tops[1].Bottom);
                    Assert(list.Bottom <= footer.Top, "shortcuts list must end above the footer: " + list.Bottom + " > " + footer.Top);
                }

                using (var snapshots = new SnapshotsDialog("Chapter 1", new List<SnapshotEntry>(), palette))
                {
                    LayoutNow(snapshots);
                    ListBox list = null;
                    bool hasEmptyLabel = false;
                    foreach (Control c in snapshots.Controls)
                    {
                        if (c is ListBox) list = (ListBox)c;
                        if (c is Label && ((Label)c).Text.StartsWith("No snapshots yet", StringComparison.Ordinal)) hasEmptyLabel = true;
                    }
                    Assert(list != null && list.Items.Count == 0, "snapshots empty state must not add a fake list row");
                    Assert(hasEmptyLabel, "snapshots empty-state label missing");
                }

                Label titleLabel = UIHelpers.MakeDialogTitle(palette, "Calendar & routine");
                Assert(!titleLabel.UseMnemonic, "dialog titles must not eat '&' as a mnemonic");
                Button button = UIHelpers.MakeDialogButton("Save & close", palette, false);
                Assert(!button.UseMnemonic, "dialog buttons must not eat '&' as a mnemonic");
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        static void LayoutNow(Form form)
        {
            form.CreateControl();
            form.PerformLayout();
        }

    }
}
