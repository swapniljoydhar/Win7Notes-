using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Win7Note
{
    // Writer's Zone: one dockable panel beside the editor that gathers the scattered
    // writing tools — sprint timer, word target, today's routine agenda (with the
    // next session up) and the Novel tools — with live progress while you write.
    public sealed partial class NoteWindow
    {
        sealed class ZoneAgendaRow
        {
            public RoutineItem Item;
            public DateTime Occurrence;
            public bool Done;
        }

        static readonly int[] SprintChoices = { 10, 15, 20, 25, 30, 40, 45, 60 };

        Panel writerZonePanel;
        FlowLayoutPanel writerZoneStack;
        Label zoneSprintTime;
        Label zoneSprintState;
        ZoneBar zoneSprintBar;
        Button zoneSprintToggle;
        ComboBox zoneSprintLength;
        bool zoneSyncing;
        Label zoneTargetText;
        ZoneBar zoneTargetBar;
        Label zoneActivityText;
        ZoneBar zoneActivityBar;
        Panel zoneActivityBars;
        Label zoneActivityDetail;
        Label zoneTodayLabel;
        Label zoneNextLabel;
        ListBox zoneAgenda;
        readonly List<ZoneAgendaRow> zoneRows = new List<ZoneAgendaRow>();
        Label zoneProjectText;
        Label zoneRevisionText;
        Button zoneStoryButton;
        string zoneProjectCacheKey;
        string zoneProjectCacheText;
        string zoneRevisionCacheText;
        readonly TtlCache zoneProjectCache = new TtlCache(30);
        bool zoneStoryExists;
        string zoneStoryPath;
        Button zoneNextChapterButton;
        ManuscriptStats zoneStats;
        string zoneStatsRoot;
        readonly TtlCache zoneStatsCache = new TtlCache(30);

        // The zone caches always die together (stats feed the project text).
        // New zone caches belong in here so no call site can forget one.
        void InvalidateZoneCaches()
        {
            zoneProjectCache.Invalidate();
            zoneStatsCache.Invalidate();
        }
        DateTime? zoneNextOccurrence;
        Font zoneAgendaTimeFont;

        void BuildWriterZone()
        {
            writerZonePanel = new Panel
            {
                Dock = DockStyle.Right,
                Width = 300,
                BackColor = palette.Panel,
                Visible = settings != null && settings.ShowWriterZone
            };

            var header = new Panel { Dock = DockStyle.Top, Height = 34, BackColor = palette.Panel };
            var title = new Label
            {
                Text = "Writer's Zone",
                Font = new Font("Georgia", 12f, FontStyle.Bold),
                ForeColor = palette.Text,
                AutoSize = true,
                Location = new Point(10, 7)
            };
            header.Controls.Add(title);
            var close = new Button
            {
                Text = "×",
                FlatStyle = FlatStyle.Flat,
                Width = 28,
                Height = 24,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(writerZonePanel.Width - 36, 5)
            };
            close.FlatAppearance.BorderColor = palette.Border;
            close.FlatAppearance.MouseOverBackColor = palette.Hover;
            close.FlatAppearance.MouseDownBackColor = palette.Selected;
            close.BackColor = palette.Panel;
            close.ForeColor = palette.Text;
            close.Click += delegate { SetWriterZoneVisible(false); };
            header.Controls.Add(close);

            // No Padding on the scroll host: AutoScroll places children at (0,0)
            // and ignores Padding for absolute positions. The stack carries its
            // own 10px inset so cards sit evenly inside the 17px scrollbar gutter.
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = palette.Panel };
            writerZoneStack = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Location = new Point(10, 10),
                BackColor = palette.Panel
            };
            scroll.Controls.Add(writerZoneStack);
            // Fill first, then the header: WinForms docks the last-added control
            // first, so a late Fill panel would slide under the header.
            writerZonePanel.Controls.Add(scroll);
            writerZonePanel.Controls.Add(header);

            BuildWriterZoneContent();
        }

        void ToggleWriterZone()
        {
            SetWriterZoneVisible(settings == null || !settings.ShowWriterZone);
        }

        void SetWriterZoneVisible(bool on)
        {
            if (settings != null) settings.ShowWriterZone = on;
            if (writerZonePanel != null) writerZonePanel.Visible = on;
            if (writerZoneItem != null) writerZoneItem.Checked = on;
            sessionDirty = true;
            if (on) RefreshWriterZone();
        }

        void RefreshWriterZone()
        {
            RefreshWriterZoneSprint();
            RefreshWriterZoneTarget();
            RefreshWriterZoneActivity();
            RefreshWriterZoneAgenda();
            RefreshWriterZoneProject(false);
        }

        Panel MakeZoneCard(string title, out FlowLayoutPanel body)
        {
            var card = new Panel
            {
                Width = 264,
                Height = 10,
                BackColor = palette.Editor,
                Margin = new Padding(0, 0, 0, 10),
                Padding = new Padding(0)
            };
            body = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(12),
                BackColor = palette.Editor
            };
            body.Controls.Add(new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = palette.Accent,
                AutoSize = true,
                Margin = new Padding(0, 2, 0, 8)
            });
            card.Controls.Add(body);
            return card;
        }

        Button MakeZoneButton(string text, bool primary)
        {
            var button = new Button
            {
                Text = text,
                FlatStyle = FlatStyle.Flat,
                Height = 28,
                AutoSize = true,
                Padding = new Padding(9, 0, 9, 0),
                Margin = new Padding(0, 2, 6, 4)
            };
            button.FlatAppearance.BorderColor = palette.Border;
            button.FlatAppearance.MouseOverBackColor = palette.Hover;
            button.FlatAppearance.MouseDownBackColor = palette.Selected;
            if (primary)
            {
                button.BackColor = palette.Accent;
                button.ForeColor = palette.Dark ? Color.FromArgb(24, 24, 24) : Color.White;
                button.FlatAppearance.BorderColor = palette.Accent;
            }
            else
            {
                button.BackColor = palette.Panel;
                button.ForeColor = palette.Text;
            }
            return button;
        }

        void BuildWriterZoneContent()
        {
            if (writerZoneStack == null || palette == null) return;
            for (int i = writerZoneStack.Controls.Count - 1; i >= 0; i--)
            {
                Control card = writerZoneStack.Controls[i];
                writerZoneStack.Controls.RemoveAt(i);
                card.Dispose();
            }
            zoneRows.Clear();

            // --- Sprint ---
            FlowLayoutPanel sprintBody;
            Panel sprintCard = MakeZoneCard("Sprint timer", out sprintBody);
            zoneSprintTime = new Label
            {
                Text = "25:00",
                Font = new Font("Georgia", 20f, FontStyle.Bold),
                ForeColor = palette.Text,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 2)
            };
            sprintBody.Controls.Add(zoneSprintTime);
            zoneSprintState = new Label
            {
                Text = "Ready when you are.",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = palette.Muted,
                AutoSize = false,
                Width = 240,
                Height = 28,
                Margin = new Padding(0, 0, 0, 6)
            };
            sprintBody.Controls.Add(zoneSprintState);
            zoneSprintBar = new ZoneBar(palette)
            {
                Width = 240,
                Height = 8,
                Maximum = 100,
                Value = 0,
                Margin = new Padding(0, 0, 0, 9)
            };
            sprintBody.Controls.Add(zoneSprintBar);
            var sprintRow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = palette.Editor, Margin = new Padding(0, 0, 0, 6) };
            zoneSprintToggle = MakeZoneButton("Start sprint", true);
            zoneSprintToggle.Click += delegate { ToggleSprint(); };
            var sprintReset = MakeZoneButton("Reset", false);
            sprintReset.Click += delegate { ResetSprint(); };
            sprintRow.Controls.Add(zoneSprintToggle);
            sprintRow.Controls.Add(sprintReset);
            sprintBody.Controls.Add(sprintRow);
            var lengthRow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = palette.Editor };
            lengthRow.Controls.Add(new Label { Text = "Length", ForeColor = palette.Text, AutoSize = true, Margin = new Padding(0, 5, 8, 0) });
            zoneSprintLength = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 110,
                BackColor = palette.Editor,
                ForeColor = palette.Text,
                FlatStyle = FlatStyle.Flat
            };
            int lengthIndex = 3;
            for (int i = 0; i < SprintChoices.Length; i++)
            {
                zoneSprintLength.Items.Add(SprintChoices[i] + " minutes");
                if (settings != null && SprintChoices[i] == SprintClock.ClampMinutes(settings.SprintMinutes)) lengthIndex = i;
            }
            zoneSprintLength.SelectedIndex = lengthIndex;
            zoneSprintLength.SelectedIndexChanged += delegate
            {
                if (zoneSyncing || zoneSprintLength.SelectedIndex < 0) return;
                SetSprintMinutes(SprintChoices[zoneSprintLength.SelectedIndex]);
            };
            lengthRow.Controls.Add(zoneSprintLength);
            sprintBody.Controls.Add(lengthRow);
            writerZoneStack.Controls.Add(sprintCard);

            // --- Word target ---
            FlowLayoutPanel targetBody;
            Panel targetCard = MakeZoneCard("Word target", out targetBody);
            zoneTargetText = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = palette.Text,
                AutoSize = false,
                Width = 240,
                Height = 20,
                Margin = new Padding(0, 0, 0, 4)
            };
            targetBody.Controls.Add(zoneTargetText);
            zoneTargetBar = new ZoneBar(palette)
            {
                Width = 240,
                Height = 8,
                Maximum = 100,
                Value = 0,
                Margin = new Padding(0, 0, 0, 9)
            };
            targetBody.Controls.Add(zoneTargetBar);
            var targetButton = MakeZoneButton("Set word target…", false);
            targetButton.Click += delegate { PromptWordTarget(); };
            targetBody.Controls.Add(targetButton);
            writerZoneStack.Controls.Add(targetCard);

            // --- Writing rhythm ---
            FlowLayoutPanel activityBody;
            Panel activityCard = MakeZoneCard("Writing rhythm", out activityBody);
            zoneActivityText = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = palette.Text,
                AutoSize = false,
                Width = 240,
                Height = 20,
                Margin = new Padding(0, 0, 0, 4)
            };
            activityBody.Controls.Add(zoneActivityText);
            zoneActivityBar = new ZoneBar(palette)
            {
                Width = 240,
                Height = 8,
                Maximum = 100,
                Value = 0,
                Margin = new Padding(0, 0, 0, 9)
            };
            activityBody.Controls.Add(zoneActivityBar);
            zoneActivityBars = new Panel
            {
                Width = 240,
                Height = 36,
                BackColor = palette.Editor,
                Margin = new Padding(0, 0, 0, 6)
            };
            zoneActivityBars.Paint += DrawActivityBars;
            activityBody.Controls.Add(zoneActivityBars);
            zoneActivityDetail = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = palette.Muted,
                AutoSize = false,
                Width = 240,
                Height = 28,
                Margin = new Padding(0, 0, 0, 6)
            };
            activityBody.Controls.Add(zoneActivityDetail);
            var dailyGoalButton = MakeZoneButton("Set daily goal…", false);
            dailyGoalButton.Width = 240;
            dailyGoalButton.Click += delegate { PromptDailyWordGoal(); };
            activityBody.Controls.Add(dailyGoalButton);
            writerZoneStack.Controls.Add(activityCard);

            // --- Today ---
            FlowLayoutPanel todayBody;
            Panel todayCard = MakeZoneCard("Today's schedule", out todayBody);
            zoneTodayLabel = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = palette.Text,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 6)
            };
            todayBody.Controls.Add(zoneTodayLabel);
            if (zoneAgendaTimeFont == null) zoneAgendaTimeFont = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            zoneAgenda = new ListBox
            {
                Width = 240,
                Height = 60,
                IntegralHeight = false,
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 26,
                BackColor = palette.Editor,
                ForeColor = palette.Text,
                Margin = new Padding(0, 0, 0, 6)
            };
            zoneAgenda.DrawItem += DrawZoneAgendaItem;
            zoneAgenda.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                int index = zoneAgenda.IndexFromPoint(e.Location);
                if (index < 0 || index >= zoneRows.Count) return;
                zoneAgenda.SelectedIndex = index;
                if (e.Button == MouseButtons.Left && e.X < 28)
                {
                    ZoneAgendaRow row = zoneRows[index];
                    row.Item.MarkDone(row.Occurrence, !row.Done);
                    PersistRoutines();
                }
            };
            zoneAgenda.MouseDoubleClick += delegate
            {
                ZoneAgendaRow clicked = zoneAgenda.SelectedItem as ZoneAgendaRow;
                if (clicked == null) return;
                StartRoutineSession(clicked.Item, clicked.Occurrence, clicked.Item.GoalWords > 0 || clicked.Item.SprintMinutes > 0);
            };
            todayBody.Controls.Add(zoneAgenda);
            zoneNextLabel = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = palette.Muted,
                AutoSize = false,
                Width = 240,
                Height = 28,
                Margin = new Padding(0, 0, 0, 6)
            };
            todayBody.Controls.Add(zoneNextLabel);
            var calendarButton = MakeZoneButton("Open calendar…", false);
            calendarButton.Click += delegate { OpenCalendar(); };
            todayBody.Controls.Add(calendarButton);
            writerZoneStack.Controls.Add(todayCard);

            // --- Novel tools ---
            FlowLayoutPanel toolsBody;
            Panel toolsCard = MakeZoneCard("Novel tools", out toolsBody);
            zoneProjectText = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = palette.Muted,
                AutoSize = false,
                Width = 240,
                Height = 68,
                Margin = new Padding(0, 0, 0, 2)
            };
            toolsBody.Controls.Add(zoneProjectText);
            zoneRevisionText = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = palette.Text,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 6)
            };
            toolsBody.Controls.Add(zoneRevisionText);
            zoneStoryButton = MakeZoneButton("Open Story Bible", true);
            zoneStoryButton.Margin = new Padding(0, 0, 0, 8);
            zoneStoryButton.Click += delegate { OpenOrCreateStoryBible(); };
            toolsBody.Controls.Add(zoneStoryButton);
            zoneNextChapterButton = MakeZoneButton("Next chapter", false);
            zoneNextChapterButton.Width = 240;
            zoneNextChapterButton.Margin = new Padding(0, 0, 0, 4);
            zoneNextChapterButton.Click += delegate { CreateNextChapter(); };
            toolsBody.Controls.Add(zoneNextChapterButton);
            var indexButton = MakeZoneButton("Update chapter index", false);
            indexButton.Width = 240;
            indexButton.Margin = new Padding(0, 0, 0, 4);
            indexButton.Click += delegate { UpdateChapterIndex(); };
            toolsBody.Controls.Add(indexButton);
            var plannerButton = MakeZoneButton("Novel planner (binder)", false);
            plannerButton.Width = 240;
            plannerButton.Margin = new Padding(0, 0, 0, 4);
            plannerButton.Click += delegate { OpenNovelPlanner(); };
            toolsBody.Controls.Add(plannerButton);
            var postingButton = MakeZoneButton("Copy for Webnovel (body only)", false);
            postingButton.Width = 240;
            postingButton.Margin = new Padding(0, 0, 0, 4);
            postingButton.Click += delegate { CopyChapterForPosting(); };
            toolsBody.Controls.Add(postingButton);
            var titleButton = MakeZoneButton("Copy chapter title", false);
            titleButton.Width = 240;
            titleButton.Margin = new Padding(0, 0, 0, 4);
            titleButton.Click += delegate { CopyChapterTitle(); };
            toolsBody.Controls.Add(titleButton);
            var patreonButton = MakeZoneButton("Copy for Patreon (early access)", false);
            patreonButton.Width = 240;
            patreonButton.Margin = new Padding(0, 0, 0, 4);
            patreonButton.Click += delegate { CopyChapterForPatreon(); };
            toolsBody.Controls.Add(patreonButton);
            var authorButton = MakeZoneButton("Open Webnovel author zone", false);
            authorButton.Width = 240;
            authorButton.Margin = new Padding(0, 0, 0, 8);
            authorButton.Click += delegate { OpenWebnovelAuthorZone(); };
            toolsBody.Controls.Add(authorButton);
            toolsBody.Controls.Add(new Label
            {
                Text = "New from template",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = palette.Muted,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 4)
            });
            var templateRow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Width = 240,
                BackColor = palette.Editor,
                Margin = new Padding(0, 0, 0, 6)
            };
            foreach (NoteTemplate template in NoteTemplates.All())
            {
                NoteTemplate captured = template;
                var templateButton = MakeZoneButton(captured.Name, false);
                templateButton.Click += delegate { CreateFromTemplate(captured); };
                templateRow.Controls.Add(templateButton);
            }
            toolsBody.Controls.Add(templateRow);
            var checklistButton = MakeZoneButton("Revision checklist (5 passes)…", false);
            checklistButton.Width = 240;
            checklistButton.Click += delegate { OpenRevisionChecklist(); };
            toolsBody.Controls.Add(checklistButton);
            var backupButton = MakeZoneButton("Back up notebooks folder…", false);
            backupButton.Width = 240;
            backupButton.Click += delegate { RunBackupNow(); };
            toolsBody.Controls.Add(backupButton);
            writerZoneStack.Controls.Add(toolsCard);

            FixZoneCardHeights();
            RefreshWriterZone();
        }

        void FixZoneCardHeights()
        {
            foreach (Control card in writerZoneStack.Controls)
                if (card.Controls.Count > 0)
                    card.Height = Math.Max(10, card.Controls[0].GetPreferredSize(new Size(264, 0)).Height);
        }

        void RefreshWriterZoneSprint()
        {
            if (zoneSprintTime == null || settings == null) return;
            int total = sprint.TotalSeconds > 0 ? sprint.TotalSeconds : SprintClock.ClampMinutes(settings.SprintMinutes) * 60;
            int remaining = sprint.Remaining > 0 ? sprint.Remaining : total;
            zoneSprintTime.Text = SprintClock.Format(remaining);
            int done = total - remaining;
            if (done < 0) done = 0;
            if (done > total) done = total;
            zoneSprintBar.Maximum = Math.Max(1, total);
            zoneSprintBar.Value = done;
            if (zoneSprintToggle != null)
                zoneSprintToggle.Text = sprint.Running ? "Pause" : (sprint.Remaining > 0 ? "Resume" : "Start sprint");
            bool hasSession = routineSessionGoalWords > 0 && routineSessionDocument != null;
            bool sessionHere = hasSession && current == routineSessionDocument;
            int sessionDelta = sessionHere ? RoutineSessionDelta() : 0;
            bool goalMet = sessionHere && sessionDelta >= routineSessionGoalWords;
            if (goalMet && !routineSessionCelebrated)
            {
                routineSessionCelebrated = true;
                ShowStatusMessage("Session goal reached — " + sessionDelta.ToString("N0") + " of " + routineSessionGoalWords.ToString("N0") + " words for \"" + (routineSessionTitle ?? "") + "\".");
            }
            string sessionSuffix = !hasSession ? "" : sessionHere
                ? (goalMet ? " · goal reached ✓" : " · goal " + sessionDelta.ToString("N0") + "/" + routineSessionGoalWords.ToString("N0"))
                : " · goal is set in " + routineSessionDocument.Title;
            if (!string.IsNullOrEmpty(sprint.Result) && sprint.IsIdle)
                zoneSprintState.Text = sprint.Result;
            else if (sprint.Running)
            {
                int delta = (current == null ? 0 : current.WordCount) - sprint.StartWords;
                zoneSprintState.Text = "Writing… " + SprintSession.FormatDelta(delta) + " this sprint" + sessionSuffix;
            }
            else if (sprint.Remaining > 0)
                zoneSprintState.Text = "Paused — resume when ready." + sessionSuffix;
            else
                zoneSprintState.Text = sessionHere ? "Session goal: " + sessionDelta.ToString("N0") + " / " + routineSessionGoalWords.ToString("N0") + " words" + (goalMet ? " ✓" : "") : "Ready when you are.";
            zoneSyncing = true;
            int want = SprintClock.ClampMinutes(settings.SprintMinutes);
            for (int i = 0; i < SprintChoices.Length; i++)
                if (SprintChoices[i] == want && zoneSprintLength.SelectedIndex != i) zoneSprintLength.SelectedIndex = i;
            zoneSyncing = false;
        }

        void RefreshWriterZoneTarget()
        {
            if (zoneTargetText == null || settings == null) return;
            int words = current == null ? 0 : current.WordCount;
            int target = settings.WordTarget;
            if (target <= 0)
            {
                zoneTargetText.Text = words.ToString("N0") + " words in this note";
                zoneTargetBar.Value = 0;
            }
            else
            {
                int percent = (int)Math.Min(999, Math.Round(100.0 * words / target));
                zoneTargetText.Text = words.ToString("N0") + " / " + target.ToString("N0") + " words · " + percent + "%";
                zoneTargetBar.Value = Math.Min(100, percent);
            }
        }

        void RefreshWriterZoneAgenda()
        {
            if (zoneAgenda == null) return;
            DateTime today = DateTime.Today;
            zoneRows.Clear();
            foreach (RoutineItem item in routines)
            {
                if (item == null || !item.Enabled) continue;
                if (!RoutineSchedule.OccursOn(item, today)) continue;
                List<DateTime> occ = RoutineSchedule.OccurrencesBetween(item, today, today);
                if (occ.Count == 0) continue;
                zoneRows.Add(new ZoneAgendaRow { Item = item, Occurrence = occ[0], Done = item.IsDone(today) });
            }
            zoneRows.Sort(delegate(ZoneAgendaRow a, ZoneAgendaRow b)
            {
                int byTime = a.Occurrence.CompareTo(b.Occurrence);
                return byTime != 0 ? byTime : string.Compare(a.Item.Title, b.Item.Title, StringComparison.OrdinalIgnoreCase);
            });
            zoneNextOccurrence = null;
            foreach (ZoneAgendaRow row in zoneRows)
            {
                if (row.Done) continue;
                if (row.Occurrence >= DateTime.Now) { zoneNextOccurrence = row.Occurrence; break; }
            }
            int doneCount = 0;
            foreach (ZoneAgendaRow row in zoneRows) if (row.Done) doneCount++;
            zoneTodayLabel.Text = today.ToString("dddd, MMM d") + "  ·  " + doneCount + " of " + zoneRows.Count + " done";

            zoneAgenda.BeginUpdate();
            zoneAgenda.Items.Clear();
            foreach (ZoneAgendaRow row in zoneRows) zoneAgenda.Items.Add(row);
            if (zoneRows.Count == 0) zoneAgenda.Items.Add("(nothing scheduled today)");
            zoneAgenda.EndUpdate();
            zoneAgenda.Height = zoneRows.Count == 0 ? 28 : Math.Min(190, zoneRows.Count * 26 + 4);
            zoneAgenda.Invalidate();

            string next = UpdateNextRoutineStatus(false);
            zoneNextLabel.Text = next;
            zoneNextLabel.Visible = next.Length > 0;
            FixZoneCardHeightsSoon();
        }

        void FixZoneCardHeightsSoon()
        {
            // Agenda height changes can squeeze the card; re-measure after layout settles.
            if (writerZoneStack == null) return;
            if (!writerZoneStack.IsHandleCreated)
            {
                FixZoneCardHeights();
                return;
            }
            writerZoneStack.BeginInvoke((MethodInvoker)delegate { FixZoneCardHeights(); });
        }

        void RefreshWriterZoneProject(bool force)
        {
            if (zoneProjectText == null || settings == null) return;
            string root = PathSafety.NormalizeRoot(settings.NotesFolder);
            string docPath = current == null ? "" : (current.FilePath ?? "");
            string cacheKey = root + "|" + docPath;
            if (!force && cacheKey == zoneProjectCacheKey && zoneProjectCacheText != null &&
                zoneProjectCache.IsFresh)
            {
                zoneProjectText.Text = zoneProjectCacheText;
                zoneRevisionText.Text = zoneRevisionCacheText;
                if (zoneStoryButton != null) zoneStoryButton.Text = zoneStoryExists ? "Open Story Bible" : "Create Story Bible";
                if (zoneNextChapterButton != null && zoneStats != null) zoneNextChapterButton.Text = "Next chapter — Chapter " + zoneStats.NextChapterNumber;
                return;
            }

            bool rootOk = root.Length > 0 && System.IO.Directory.Exists(root);
            ManuscriptStats stats = null;
            if (rootOk)
            {
                if (force || zoneStats == null || zoneStatsRoot != root || zoneStatsCache.IsStale)
                {
                    zoneStats = ManuscriptStats.Compute(root);
                    zoneStatsRoot = root;
                    zoneStatsCache.Store();
                }
                stats = zoneStats;
            }
            SyncReleaseLog(stats);
            zoneStoryExists = stats != null && stats.HasStoryBible;
            zoneStoryPath = stats == null ? null : stats.StoryBiblePath;

            string projectText;
            if (!rootOk)
            {
                projectText = "Set a notebooks folder in Settings to see your project here.";
            }
            else if (stats.Chapters.Count == 0)
            {
                projectText = (zoneStoryExists ? "Story Bible ✓" : "Story Bible — not created") + " · No chapters yet — use Next chapter below";
            }
            else
            {
                projectText = (zoneStoryExists ? "Story Bible ✓" : "Story Bible — not created")
                    + " · " + stats.Chapters.Count + " chapters · " + stats.ChapterWords.ToString("N0") + " words"
                    + "\navg " + stats.AverageChapterWords.ToString("N0") + " words/ch · latest " + stats.LatestChapterTitle + " · posted " + stats.PostedCount + "/" + stats.Chapters.Count + (stats.PatronLead > 0 ? " · patrons +" + stats.PatronLead : "") + (stats.WrittenAhead > 0 ? " · ahead " + stats.WrittenAhead : "")
                    + (releaseStreakDays > 0 ? "\nrelease streak: " + releaseStreakDays + (releaseStreakDays == 1 ? " day" : " days") : "");
            }

            string revisionText;
            try
            {
                RevisionChecklist checklist = RevisionStore.LoadFor(dataDirectory, RevisionStore.KeyFor(docPath));
                int total = checklist.Passes == null ? 0 : checklist.Passes.Count;
                int done = checklist.Completed;
                if (total == 0) revisionText = "Revision: —";
                else if (done >= total) revisionText = "Revision: all " + total + " passes done ✓";
                else
                {
                    int currentPass = total;
                    for (int i = 0; i < checklist.Passes.Count; i++)
                        if (checklist.Passes[i] != null && !checklist.Passes[i].Done) { currentPass = i + 1; break; }
                    revisionText = "Revision: pass " + currentPass + " of " + total + " · " + done + " done";
                }
                if (!string.IsNullOrEmpty(docPath))
                    revisionText += "  ·  " + System.IO.Path.GetFileNameWithoutExtension(docPath);
            }
            catch { revisionText = "Revision: —"; }

            zoneProjectCacheKey = cacheKey;
            zoneProjectCache.Store();
            zoneProjectCacheText = projectText;
            zoneRevisionCacheText = revisionText;
            zoneProjectText.Text = projectText;
            zoneRevisionText.Text = revisionText;
            if (zoneStoryButton != null) zoneStoryButton.Text = zoneStoryExists ? "Open Story Bible" : "Create Story Bible";
            if (zoneNextChapterButton != null) zoneNextChapterButton.Text = "Next chapter — Chapter " + (stats == null ? 1 : stats.NextChapterNumber);
        }

        void OpenOrCreateStoryBible()
        {
            if (zoneStoryExists && !string.IsNullOrEmpty(zoneStoryPath))
            {
                OpenFile(zoneStoryPath);
                return;
            }
            NoteTemplate template = NoteTemplates.Find("story-bible");
            if (template != null) CreateFromTemplate(template);
            zoneProjectCache.Invalidate();
            RefreshWriterZoneProject(true);
        }

        void DrawZoneAgendaItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || palette == null) return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (var brush = new SolidBrush(selected ? palette.Selected : palette.Editor))
                e.Graphics.FillRectangle(brush, e.Bounds);
            if (e.Index >= zoneRows.Count)
            {
                TextRenderer.DrawText(e.Graphics, "(nothing scheduled today)", Font,
                    new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 12, e.Bounds.Height),
                    palette.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                return;
            }
            ZoneAgendaRow row = zoneRows[e.Index];
            bool isNext = zoneNextOccurrence.HasValue && row.Occurrence == zoneNextOccurrence.Value && !row.Done;
            bool isSession = !row.Done && routineSessionId != null && routineSessionId == row.Item.Id && routineSessionDate == row.Occurrence.Date;
            if (isNext || isSession)
            {
                using (var pen = new Pen(palette.Accent, 2f))
                    e.Graphics.DrawLine(pen, e.Bounds.Left + 1, e.Bounds.Top + 4, e.Bounds.Left + 1, e.Bounds.Bottom - 5);
            }
            Rectangle check = new Rectangle(e.Bounds.X + 4, e.Bounds.Y + (e.Bounds.Height - 13) / 2, 13, 13);
            using (var pen = new Pen(row.Done ? palette.Accent : palette.Border, 1.3f))
            {
                e.Graphics.DrawRectangle(pen, check);
                if (row.Done)
                {
                    e.Graphics.DrawLine(pen, check.Left + 2, check.Top + 7, check.Left + 6, check.Bottom - 2);
                    e.Graphics.DrawLine(pen, check.Left + 6, check.Top + 7, check.Right - 2, check.Top + 2);
                }
            }
            TextRenderer.DrawText(e.Graphics, RoutineSchedule.OccurrenceTimeLabel(row.Item, row.Occurrence), zoneAgendaTimeFont,
                new Rectangle(e.Bounds.X + 24, e.Bounds.Y, 52, e.Bounds.Height),
                palette.Accent, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            string agendaTitle = row.Item.Title;
            if (row.Item.GoalWords > 0) agendaTitle += " · " + row.Item.GoalWords.ToString("N0") + "w goal";
            if (row.Item.SprintMinutes > 0) agendaTitle += " · " + row.Item.SprintMinutes + "m";
            TextRenderer.DrawText(e.Graphics, agendaTitle, Font,
                new Rectangle(e.Bounds.X + 80, e.Bounds.Y, e.Bounds.Width - 88, e.Bounds.Height),
                row.Done ? palette.Muted : palette.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }
}
