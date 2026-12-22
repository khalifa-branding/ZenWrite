# ZenWrite Quick Assist (Windows Desktop)

A lightweight, native Windows global quick-typing AI assistant that works directly inside **Antigravity's typing box**, **WhatsApp Desktop**, **Outlook**, **Slack**, **Microsoft Teams**, **Word**, **VS Code**, **Chrome**, and anywhere else you type.

## Quick Start
1. Double-click `ZenWriteQuickAssist.exe` (it sits quietly in your Windows System Tray — bottom-right near the clock).
2. In **Settings**, paste your Gemini API key (or multiple comma-separated keys for auto-failover) and click **Save Settings**.
3. Click inside **WhatsApp Desktop**, **Antigravity**, **Microsoft Teams**, **Outlook**, **Slack**, or any desktop app typing field — click the floating **ZenWrite AI wand icon** on the right side of the typing box (next to Mic/Send), or press **`Alt + Q`** (configurable in Settings).

## Floating ZenWrite Wand Button (Desktop Apps)
- Automatically appears on the right side of active typing boxes in **WhatsApp Desktop**, **Antigravity**, **Microsoft Teams**, **Outlook**, **Slack**, **Telegram**, **Discord**, **Word**, **Notepad**, and other Windows desktop apps (automatically skipped in Chrome/Edge/Firefox so it never duplicates the ZenWrite Chrome Extension).
- Non-activating overlay: clicking it keeps your selection/cursor intact and opens the ZenWrite menu right above the icon.
- Toggle anytime via **Settings** or right-click tray menu → **Show Floating Wand Button**.

## Keyboard Controls Inside the Quick Menu

### Main Menu
- **`↑` / `↓`** or **`Tab` / `Shift+Tab`** — Move selection up/down (automatically wraps and skips disabled items)
- **`Home` / `End`** — Jump to the first or last enabled option
- **`Enter` / `Space`** — Run the highlighted option
- **`→`** — Expand **Translate** (entering the language grid) or **Custom instruction...** (focusing the input)
- **`←`** — Collapse an open sub-panel
- **`R`** — **Write a reply** *(WhatsApp Desktop, Gmail, Outlook, Slack, Teams & chat apps)*
- **`1`** — Improve my message
- **`2`** — Fix spelling and grammar
- **`3`** — Rephrase
- **`4`** — Make it shorter
- **`5`** — Make it longer
- **`6`** — Make it friendlier
- **`7`** — Make it more formal
- **`8`** — **Turn into AI prompt** *(turns rough shorthand into crisp, actionable instructions for Antigravity)*
- **`C`** — Expand **Change case** *(instant offline `lowercase`, `UPPERCASE`, `Title Case`, `Sentence case`)*
- **`9`** — Translate (8 languages)
- **`0`** — Quick Draft / Custom instruction *(works even when the typing box is empty)*
- **`Esc`** (or press **`Alt + Q`** again) — Collapse sub-panel or close and return cursor cleanly

### Translate Language Chips
- **`←` / `→` / `↑` / `↓`** or **`Tab` / `Shift+Tab`** — Navigate the 2D language chip grid (`↑` at top or `↓` at bottom steps back out into the menu)
- **`Enter` / `Space`** — Translate immediately
- **`Backspace` / `Esc`** — Collapse back to the main menu

### Result Preview & Loading
- **`←` / `→`** or **`Tab` / `Shift+Tab`** — Switch focus between **Retry**, **Copy**, and **Replace / Insert** (and **Use clipboard** when shown)
- **`Enter` / `Space`** — Trigger the focused action button (defaults to **Replace / Insert**)
- **`↑` / `↓` / `PageUp` / `PageDown`** — Scroll preview text (`↓` at bottom or **`/`** jumps into the **Refine** box; `↑` / `↓` / `Esc` returns to action buttons)
- **`Backspace`** (or **`←`** while loading) — Return to main menu / cancel in-flight request
- **`R`** — Retry / Regenerate
- **`C`** — Copy result

### Settings Dialog
- **`Tab` / `Shift+Tab`** + arrows inside dropdowns, **`Enter`** saves, **`Esc`** closes dropdown first then dialog

## Privacy & Settings
- Settings and API keys are stored locally at `%APPDATA%\ZenWrite\quick-assist.json` (never inside the repository).
- Right-click the tray icon to toggle **Instant Replace Mode** (skip preview card), change the hotkey (`Ctrl+Alt+Space`, `Alt+Q`, `Alt+W`, `Ctrl+Alt+W`, `Ctrl+Shift+Space`), or enable **Start with Windows**.

## Rebuilding from Source
```powershell
.\build.ps1
```
Uses Windows' built-in .NET Framework 4.8 compiler (`csc.exe`) with zero external dependencies.
