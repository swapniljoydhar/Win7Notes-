# Win7Note — Lean Writer's Gadget & TOC Notepad

A lightweight, native Windows desktop app for novelists: a Win 7-style frameless desktop gadget + a TOC-driven tabbed Markdown notepad. Zero bloat, offline-first, crash-proof session recovery.

## Core Modes

**1. Win 7 Desktop Gadget (Floating Bar)**
- Frameless, desktop-pinned widget — snaps to screen edges, never steals focus (WS_EX_NOACTIVATE)
- Toggleable always-on-top (pin button ★/☆)
- System-tray docking, low idle RAM (~45 MB)
- One-click: New note, Show/Hide main window, Theme toggle, Menu, Hide to tray

**2. Tabbed Writer's Notepad**
- Multi-tab editing with drag-reorder, pinned tabs (★)
- Automatic unsaved-session restore on restart (crash-proof)
- Light / Dark / System themes, custom fonts/sizes, word wrap
- Native Windows spellcheck (F7), conservative autocorrect
- Fast Find & Replace (Ctrl+F / Ctrl+H), live word/char/selection counts
- Focus mode (Ctrl+Shift+F) and Zen mode (Ctrl+Shift+Z)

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
| `F9` | Markdown preview |
| `H` (editor unfocused) / `Ctrl+Shift+H` | Toggle privacy blur |
| `Esc` | Close dialogs/find/privacy blur |

## Wiki Links & TOC

Write `[[Character Name]]` anywhere. Double-click to follow — opens existing note, searches nested Notebooks folders, or creates a new note. Headings `#`, `##`, `###` auto-populate the Document Outline sidebar; click any entry to jump.

## Themes

- **Light** — Warm cream paper, walnut ink, amber accent
- **Dark** — Warm charcoal, parchment editor, amber accent
- **System** — Follows Windows "Choose your mode" setting

## Security & Data Integrity

- **Atomic writes**: Every `.md`/`.txt` and session save uses temp-file + `File.Replace` with `.bak` fallback
- **Path safety**: All file/folder ops confined to Notes root; reparse-point and reserved-name guarded
- **Markdown preview**: HTML-encode-first renderer, allowlisted tags only, `http/https/mailto` URLs only, CSP meta
- **No external deps**: Pure .NET Framework 4.7.2+, ~150 KB executable

## Performance

- Stress-tested: 122,724 words across 20 tabs, 140 TOC jumps
- Startup ~110 ms, tab switch + TOC avg ~7 ms, jump avg ~0.4 ms
- Working set ~62 MB under load, managed heap ~4 MB

## Installation

### Quick Install (Current User)
```powershell
# From Release folder
.\Install-Win7Note.ps1
```

### Install for All Users (Admin)
```powershell
# Run PowerShell as Administrator
.\Install-Win7Note.ps1 -AllUsers
```

### Uninstall
```powershell
.\Install-Win7Note.ps1 -Uninstall
# Or with -AllUsers if installed for all users
```

## Requirements

- Windows 10/11 (x64)
- .NET Framework 4.7.2+ (pre-installed on Windows 10/11)
- ~150 KB executable

## Build from Source

Requires: .NET Framework SDK (`csc.exe`), Windows SDK (`rc.exe` for version resource)

```cmd
build.bat
```

Or use `build-release.bat` which embeds version resource and manifest and copies to `Release\`.

## License

MIT License