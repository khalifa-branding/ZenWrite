# ZenWrite Quick Assist (Windows Desktop)

A lightweight, native Windows global quick-typing AI assistant that works directly inside **Antigravity's typing box**, **WhatsApp Desktop**, **Outlook**, **Slack**, **Microsoft Teams**, **Word**, **VS Code**, **Chrome**, and anywhere else you type.

## Quick Start
1. Double-click `ZenWriteQuickAssist.exe` (it sits quietly in your Windows System Tray — bottom-right near the clock).
2. In **Settings**, paste your Gemini API key (or multiple comma-separated keys for auto-failover) and click **Save Settings**.
3. Click inside **Antigravity's typing field** (or any desktop app), type rough text (or leave it empty for a quick draft), and press **`Alt + Q`** (configurable in Settings).

## Keyboard Shortcuts Inside the Quick Menu
- **`1`** — Improve my message
- **`2`** — Fix spelling and grammar
- **`3`** — Rephrase
- **`4`** — Make it shorter
- **`5`** — Make it longer
- **`6`** — Make it friendlier
- **`7`** — Make it more formal
- **`8`** — **Clear AI Prompt** *(turns rough shorthand into crisp, actionable instructions for Antigravity)*
- **`9`** — Translate (8 languages)
- **`0`** — Quick Draft / Custom instruction *(works even when the typing box is empty)*
- **`Enter`** — Insert / Replace directly into the typing box
- **`R`** — Retry / Regenerate
- **`C`** — Copy result
- **`Esc`** — Cancel and return cursor cleanly

## Privacy & Settings
- Settings and API keys are stored locally at `%APPDATA%\ZenWrite\quick-assist.json` (never inside the repository).
- Right-click the tray icon to toggle **Instant Replace Mode** (skip preview card), change the hotkey (`Ctrl+Alt+Space`, `Alt+Q`, `Alt+W`, `Ctrl+Alt+W`, `Ctrl+Shift+Space`), or enable **Start with Windows**.

## Rebuilding from Source
```powershell
.\build.ps1
```
Uses Windows' built-in .NET Framework 4.8 compiler (`csc.exe`) with zero external dependencies.
