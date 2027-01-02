# Win7Note — Lean Writer's Gadget & TOC Notepad

A lightweight, native Windows desktop app for novelists: a Win 7-style frameless desktop gadget + a TOC-driven tabbed Markdown notepad. Zero bloat, offline-first, crash-proof session recovery. Single `Win7Note.exe`, no runtime download beyond .NET Framework 4.7.2 (pre-installed on Windows 10/11).

## Core Modes

**1. Win 7 Desktop Gadget (Floating Bar)**
- Frameless, desktop-pinned widget — snaps to screen edges, never steals focus (WS_EX_NOACTIVATE)
- Toggleable always-on-top (pin button)
- System-tray docking
- One-click: New note, Show/Hide main window, Theme toggle, Menu, Hide to tray

**2. Tabbed Writer's Notepad**
- Multi-tab editing with drag-reorder, pinned tabs
- Automatic unsaved-session restore on restart (crash-proof)
- Light / Dark / System themes, custom fonts/sizes, word wrap
- Native Windows spellcheck (F7), conservative autocorrect
- Fast Find & Replace (Ctrl+F / Ctrl+H), Ctrl+P quick open, live word/char/selection counts, typewriter mode
- Focus mode (Ctrl+Shift+F) and Zen mode (Ctrl+Shift+Z)
- Clickable document outline — #, underlined and Chapter/Part headings, Ctrl+J fuzzy heading jump
- Rendered document view (F9) that syncs with the editor caret
- Calendar & routine scheduler with alarms (even from the tray) and a next-session status readout
- Writer's Zone panel — sprint timer, word target, today's agenda and novel tools together, live while you write
- Interlinked novel tools: templates link to the Story Bible (new characters auto-register in its cast list), revision checklists are per-manuscript, routines can open a linked note, and backups include routines + checklists
- Writing rhythm: net words written per day, a daily goal + streak and a last-7-days chart in the Writer's Zone
- Routine sessions: a routine carries a word goal and sprint length, its alarm offers **Start writing** (opens/creates the linked chapter note, starts the sprint, tracks the goal)
- Webnovel release kit: Writer's Zone manuscript stats (chapter count/words/average/latest), a **Next chapter** button that continues your numbering in the right folder with a hook + posting checklist page, a generated linked **Table of Contents** index, and one-click **Copy for Webnovel** (Ctrl+Alt+C): a body-only rich-text clipboard (HTML for Inkstone + RTF + plain fallback, title heading excluded) plus a separate **Copy chapter title** and an Inkstone author-zone shortcut
- Release streak: tick **Posted** in a chapter's before-posting checklist (then save) to auto-log the release day and grow your release streak in the Writer's Zone
- Inkstone-time routines: set a routine's start in GMT+8 and its alarm rings at the matching local time (12:00 Inkstone = 10:00 in Dhaka) everywhere — calendar, zone, status bar and alarm popup
- Google Calendar import: Calendar → **Import .ics…** merges an exported `.ics` (Google Calendar → Settings → Import & export → Export) into your local calendar — all-day/timed events, timezones (UTC + named zones like Asia/Dhaka), daily/weekly/monthly recurrences (bounded series expand occurrence-by-occurrence) and VALARM reminders; re-importing updates by event UID instead of duplicating, and your local ticks/goals/links are preserved; VTIMEZONE-defined zones, duplicate SEQUENCE handling, “this and following” split series and BYSETPOS monthly rules (last weekday of the month) are handled too — Google Meet links land in the notes
- Desktop sticky notes (Tools → Sticky notes / Ctrl+Alt+S / tray / floating bar): frameless always-on-top Win7-widget notes you drag anywhere and resize; position persists across restarts, they stay up when the app hides to the tray, can attach to the current note, open it, turn into calendar reminders, or go ghost-transparent
- Everything connected: the Novel planner can snapshot or schedule a writing session for any chapter, stickies link into notes and the calendar, and sticky-notes.json rides along in backups
- Modern look: neutral Windows 11-style light & dark themes (flat surfaces, one blue accent, rounded menu/tree hover states, VS Code-style tabs, accent-filled primary buttons, soft editor selection tint) plus a matching flat blue app icon
- Leak-proofing pass: floating bar tooltip/timer, About-dialog icon bitmap, main-window timers/tray/menus/stickies, a shared-font disposal hazard in menus, the app-icon HICON handle and the spellcheck COM factory all release their native resources deterministically
- Images mid-writing: paste (Ctrl+V), drag-drop or Edit → Insert image… (Ctrl+Shift+I) files the picture into an `attachments` folder beside your notes and drops a Markdown reference at the cursor; the F9 reading view renders it inline (double-click opens the file), HTML export emits a real <img>, and webnovel/Patreon pastes carry the alt text; Ctrl+click a link/image reference in the editor to open it (executable file types and non-web link schemes are refused)
- Novel planner (Novel menu): Scrivener-style binder (volumes → chapters → scenes with word counts, posting status and synopses) plus a corkboard of chapter cards — double-click to jump to a chapter or scene
- Chapter snapshots: point-in-time copies under `.snapshots\`, restored with an auto-snapshot safety copy; Export manuscript compiles the whole book to Markdown, HTML or plain text
- Patreon early access done properly: chapter template tick + Ctrl+Alt+P rich copy, patron-lead tracking ("patrons +N") in the Writer's Zone, and a "Patreon early chapter" calendar preset
- FocusWriter Zen: entering Zen turns on typewriter mode; document view can fade every paragraph except the one being written (View menu)

**3. Interactive TOC & Hybrid Organization**
- Real nested `.md`/`.txt` folders on disk (Notebooks tree)
- `[[Wiki-Links]]` resolve to Character/Story-Bible notes — double-click to jump or create
- `#tags` inline or via editor (Ctrl+T), tag filter in sidebar
- Auto-generated clickable TOC from `#`, `##`, `###` headings — click to jump cursor

**4. Lean Novel-Writing Tools (Novel menu)**
- Beat-sheet templates: 3-Act, Save the Cat, 7-Point, Hero's Journey, Romance, Mystery
- Character Sheet (asks for name → `[[Name]]` link target) and Story Bible
- 5-pass Revision Checklist (Big Picture → Proofread), atomic JSON persistence
- Status-bar Word Target (click to set) + 10–60 min Sprint Timer (right-click for presets)
- `H` / `Esc` Privacy Blur overlay (or Ctrl+Shift+H anywhere)
- One-click Backup → timestamped ZIP of notes + session + checklist

## Keyboard Shortcuts

| Shortcut | Action |
|----------|--------|
| `Ctrl+N` | New scratchpad |
| `Ctrl+O` | Open note |
| `Ctrl+P` | Quick open note by name (create if missing) |
| `Ctrl+S` / `Ctrl+Shift+S` | Save / Save as |
| `Ctrl+Shift+A` | Save all |
| `Ctrl+W` | Close tab |
| `Ctrl+Tab` / `Ctrl+Shift+Tab` | Next / Previous tab |
| `Ctrl+Shift+P` | Pin/unpin tab |
| `Ctrl+F` / `Ctrl+H` | Find / Replace |
| `F3` / `Shift+F3` | Next / Previous match |
| `F7` | Spell check |
| `Ctrl+G` | Global search (sidebar) |
| `Ctrl+T` | Tags editor |
| `Ctrl+B` | Toggle sidebar |
| `Ctrl+Shift+F` | Focus mode |
| `Ctrl+Shift+Z` | Zen mode |
| `Ctrl++` / `Ctrl+-` | Increase / Decrease font size |
| `Ctrl+0` | Reset font size |
| `F9` | Document view (rendered) |
| `Ctrl+J` | Jump to heading |
| `Ctrl+Shift+C` | Calendar & routine |
| `Ctrl+,` | Settings |
| `H` (editor unfocused) / `Ctrl+Shift+H` | Toggle privacy blur |
| `Esc` | Close dialogs/find/privacy blur |

## Wiki Links & TOC

Write `[[Character Name]]` anywhere. Double-click to follow — opens existing note, searches nested Notebooks folders, or creates a new note. Headings `#`, `##`, `###` auto-populate the Document Outline sidebar; click any entry to jump.

## Themes

Modern neutral Windows 11-style surfaces — greys carry the chrome, one blue accent does all the talking, and depth comes from 1px borders instead of gradients.

- **Light** — Neutral grey surfaces, white editor, blue accent (`#005FB8`)
- **Dark** — Charcoal grey surfaces, dark editor (`#1E1E1E`), bright blue accent (`#4DA3FF`)
- **System** — Follows Windows "Choose your mode" setting

## Behavior Notes

- **First run** creates a real `Getting Started.md` in your notebooks folder (`Documents\Win7Notes` by default) and opens it. Delete it any time — it is not recreated once a session exists.
- **Close button** minimizes to the tray (toggle under View → *Close button minimizes to tray*). A one-time tray hint explains where the app went; exit from the tray icon menu or File → Exit.
- **Start with Windows** is opt-in via the tray menu — the app never registers itself silently.
- **Second launch** (e.g. double-clicking a `.md` while Win7Note is running) hands the file to the running instance over a named pipe and shows its window.
- The version shown in Help → About comes from the assembly version, which is defined once in `Directory.Build.props`.

## Security & Data Integrity

- **Atomic writes**: Every `.md`/`.txt` and session save uses temp-file + `File.Replace` with `.bak` fallback
- **Path safety**: All file/folder ops confined to Notes root; reparse-point and reserved-name guarded
- **Markdown preview**: HTML-encode-first renderer, allowlisted tags only, `http/https/mailto` URLs only, CSP meta
- **No external deps**: Pure .NET Framework 4.7.2, single executable

## Project Layout

```
Win7Note.sln                  solution (app + self-tests)
Directory.Build.props         version + assembly identity (single source of truth)
build.ps1 / build.cmd         canonical build: compile, test, stage dist\
src\Win7Note\                 the app (SDK-style net472 WinForms)
  Core\                       word count, tags, path safety, wiki links, TOC, safe Markdown, ICS import, image attachments, backup
  Models\                     settings, session, documents, revision checklist model
  Services\                   JSON stores (session/routines/stickies/...), spellcheck COM adapter, startup registrar
  Templates\                  novel beat-sheet / character / story-bible templates
  UI\                         palette, tab strip, floating bar, dialogs, controls
  Windows\                    NoteWindow partials: shell, menus, tray, files, editing, images, novel tools
  Assets\                     icon + application manifest (embedded by the SDK build)
tests\Win7Note.SelfTests\     self-test exe (session recovery, path safety, XSS, TOC, stress fixture)
packaging\Install-Win7Note.ps1  per-user / all-users installer + uninstaller
tools\CreateIcon.ps1          regenerates Assets\Win7Note.ico
.github\workflows\build.yml   CI: build + self-tests on windows-latest, uploads the exe
```

## Tests

The self-test project exercises session recovery, atomic writes, path safety, wiki-link resolution, tag parsing, the safe-Markdown XSS battery, templates, themes, image attachments, backups, and a stress fixture (20 tabs / 120k+ words / 140 TOC jumps) with timing bounds asserted in code — the test log prints measured numbers for your machine. Run it directly:

```powershell
.\tests\Win7Note.SelfTests\bin\Release\net472\Win7Note.SelfTests.exe selftest.log
```

Exit code 0 means all tests passed (the Windows spellchecker test reports SKIP when no dictionary is installed).

## Installation

Build first (stages `dist\Win7Note.exe` + installer), then:

### Quick Install (Current User)
```powershell
.\dist\Install-Win7Note.ps1
```

### Install for All Users (Admin)
```powershell
# Run PowerShell as Administrator
.\dist\Install-Win7Note.ps1 -AllUsers
```

The .md file association is **opt-in** (it changes the default editor for every `.md` file):

```powershell
.\dist\Install-Win7Note.ps1 -RegisterFileAssociation
```

### Uninstall
```powershell
.\dist\Install-Win7Note.ps1 -Uninstall
# Or with -AllUsers if installed for all users. The installed copy in the
# install folder also works via Add/Remove Programs.
```

## Requirements

- Windows 10/11 (x64)
- .NET Framework 4.7.2+ (pre-installed on Windows 10/11)

## Build from Source

Requires the .NET SDK (`dotnet`) **or** Visual Studio 2022 with MSBuild. The projects are SDK-style targeting .NET Framework 4.7.2 and pull reference assemblies from NuGet, so no targeting pack install is needed.

```powershell
.\build.ps1            # build Release + run self-tests + stage dist\
.\build.cmd            # same, from cmd.exe
```

Or directly:

```powershell
dotnet build Win7Note.sln -c Release
```

Outputs: `src\Win7Note\bin\Release\net472\Win7Note.exe`.

## License

MIT License — see [LICENSE](LICENSE).
