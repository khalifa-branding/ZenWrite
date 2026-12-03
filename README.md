# ZenWrite AI Editor & Browser Extension Bundle

This repository contains the complete source code for **ZenWrite AI**, featuring a distraction-free web document editor, Progressive Web App (PWA), and a companion Chrome/Edge extension.

**Live Production URL:** [https://khalifa-branding.github.io/ZenWrite/](https://khalifa-branding.github.io/ZenWrite/)

---

## 📁 Directory Structure

*   `index.html` — Production Web Application and PWA root.
*   `sw.js` & `manifest.json` — PWA Service Worker (v2.6.8) and web manifest.
*   `web-editor/`
    *   `editor.html` — Standalone portable text editor interface.
    *   `config.js` — Global configuration script for pre-baked corporate keys.
    *   `sw.js` & `manifest.json` — Standalone PWA assets (v2.6.8).
    *   `favicon.ico` & `favicon.jpg` — High-resolution icons.
*   `chrome-extension/` *(v2.0)*
    *   `manifest.json` — Manifest V3 extension configuration (`v2.0`).
    *   `background.js` — Context menus builder, channel-aware inline AI engine, and multi-key Gemini failover router.
    *   `inline-assistant.js` — Native inline magic-wand adapters for WhatsApp Web, Gmail, Outlook Web, Yahoo Mail, Telegram Web, LinkedIn, Slack, Teams, Discord, and universal compose fallback with Shadow DOM popover UI.
    *   `content.js` & `content.css` — Right-click diff viewer, scoped inline compose-bar button styles, and settings bridge.
    *   `popup.html`, `popup.js`, `popup.css` — Multi-key API settings, model selector, and global/per-site inline wand toggles.
*   `chrome-extension.zip` & `ZenWrite-Bundle.zip` — Pre-packaged 1-click distribution bundles.

---

## 🚀 Key Features & AI Suite

### 1. 🤖 AI Agent Next-Turn Counter-Prompt Engine
* **Automatic Smart Paste Detection**: Pasting terminal outputs, code walkthroughs, test runs, or diffs displays a non-intrusive banner (`🤖 AI Agent Response detected` -> `[ ⚡ Counter-Prompt ]`).
* **Silent Auto-Inference Engine**: Automatically classifies the agent's last turn (plan approval, bug/error fix, test verification, cleanup/refactor, or commit & sync) and drafts a decisive, context-aware next-turn command for coding agents (Antigravity, Cursor, Claude Code, Aider, Codex) without manual directive chips.
* **1-Click Copy for Terminal**: Formatted for direct `Ctrl+V` back into agent CLIs with universal clipboard fallbacks.

### 2. ✨ 5-Part Master Prompt Studio
* Transforms rough, vague task ideas into deterministic, production-ready prompts using the gold-standard 5-part architecture:
  1. `# PERSONA & ROLE`
  2. `# TASK OBJECTIVE`
  3. `# CONTEXT & BACKGROUND`
  4. `# SPECIFIC RULES & CONSTRAINTS`
  5. `# EXPECTED OUTPUT FORMAT`

### 3. 🪄 Inline Magic Wand & Everywhere Extension (`chrome-extension/` v2.0)
* **Native Inline Compose-Bar Magic Wand**: Embeds a theme-matched magic-wand button directly inside the typing bar of **WhatsApp Web**, **Gmail**, **Outlook Web**, **Yahoo Mail**, **Telegram Web**, **LinkedIn Messaging**, **Slack**, **Microsoft Teams**, and **Discord**, plus a subtle floating corner wand for other webmail and messaging fields (with live global & per-site toggles in the popup).
* **Anchored Shadow DOM Action Menu**: Opens right above the compose box with zero host-CSS conflicts or clipping:
  * **Write a reply** *(enabled even on an empty box)* — reads the latest unanswered incoming message burst (including quoted replies and composer reply targets) to draft a directly relevant reply, with a 1-line `↳ Replying to:` indicator and inline note steering.
  * **Polish & Tone Actions** *(enabled automatically when text is typed)* — `Improve my message`, `Fix spelling and grammar`, `Rephrase`, `Make it shorter`, `Make it longer`, `Make it friendlier`, `Make it more formal`, plus `Translate` (8 languages) and `Custom instruction...`.
  * **Channel-Aware Output & Safe Insertion**: Outputs WhatsApp-native formatting (`*bold*`, `_italic_`, `- bullets`, zero broken Markdown `#` / `**`) on WhatsApp and clean email prose on Gmail/Outlook; handles WhatsApp Web Lexical paste cleanly, preserves Gmail (`.gmail_signature`) and Outlook (`#Signature`) signatures, and provides a post-insert **Undo** toast.
* **Right-Click Context Menus Everywhere**: Highlight text on any site (GitHub PRs, Cursor Web, Claude, ChatGPT, Jira, Notion) to trigger `🤖 Agent Counter-Prompt`, `✨ 5-Part Master Prompt`, `🎭 Change Tone`, `🌐 Translate To`, `💡 Explain This`, or `🤖 Run Custom Prompt...`.

### 4. 📂 Native Drag-and-Drop File Import & Multi-Format Export
* Drag any `.md`, `.txt`, `.json`, or code file over the editor to trigger a visual drop-zone overlay (`.drag-active`) and load the file into the active document.
* Export cleanly to **Markdown (`.md`)**, **Plain Text (`.txt`)**, **HTML (`.html`)**, **Word (`.doc`)**, or **PDF Document (`.pdf`)**.

### 5. ⚡ PWA v2.6.8 Offline Shell & Auto-Collapsed Zen Canvas
* **Service Worker v2.6.8**: Network-First navigation with Stale-While-Revalidate static caching and instant stale-cache cleanup on upgrade.
* **Auto-Collapsed Left Panel**: The document sidebar starts collapsed on launch for a distraction-free writing canvas, auto-collapsing smoothly on document switch.
* **Mobile Floating Selection Pill**: 1-tap thumb-zone actions (AI, Counter-Prompt, Copy, Cut, Delete, Select All) with WCAG 44×44px touch compliance.

### 6. ↩️ Enterprise Undo / Redo History Engine & Word-Style Smart Lists
* **Persistent Document History Manager (`DocumentHistoryManager`)**:
  * Maintains bounded snapshot stacks (`undoStack`, `redoStack`, up to 120 depth) that survive programmatic formatting and DOM mutations.
  * Captures full cursor and range selection offsets (`{ value, start, end }`), accurately restoring highlight ranges on undo/redo.
  * Debounced typing burst grouping (word boundaries and 400ms pause thresholds) ensures natural multi-character undo steps.
  * State invalidation: Typing directly over highlighted text clears the redo stack and isolates subsequent history branches.
* **Word-Style Smart List Intelligence**:
  * **Auto-continue**: Pressing <kbd>Enter</kbd> on Bullet (`- `), Numbered (`1. `), Task (`- [ ] `), or Blockquote (`> `) lines automatically spawns the next list item.
  * **Sequential Renumbering**: Inserting an intermediate numbered item automatically shifts subsequent numbers in sequence.
  * **Auto-exit & Outdent**: Pressing <kbd>Enter</kbd> on an empty item removes the marker (or outdents sub-bullets by 2 spaces).
  * **1-Tap Smart Backspace**: Deletes empty list markers and restores cursor cleanly in a single keystroke.
  * **Smart Tab / Shift-Tab**: Indents and outdents list items or multi-line blocks with preserved selection ranges.
* **UI Controls & Shortcuts**:
  * Toolbar **Undo** (`#formatUndoBtn`) and **Redo** (`#formatRedoBtn`) buttons with dynamic disabled/enabled visual sync.
  * Native shortcuts: <kbd>Ctrl+Z</kbd> / <kbd>Cmd+Z</kbd> (Undo), <kbd>Ctrl+Y</kbd> / <kbd>Ctrl+Shift+Z</kbd> / <kbd>Cmd+Shift+Z</kbd> (Redo).

---

## 👥 Installation & Distribution

### Web Editor & PWA
1. Open [https://khalifa-branding.github.io/ZenWrite/](https://khalifa-branding.github.io/ZenWrite/) in any modern browser.
2. Click **Install App** in the sidebar footer or browser address bar to install as a standalone desktop/mobile app.

### Chrome / Edge Extension (v2.0)
1. Download or extract `chrome-extension.zip` (also available from the **Get Extension** button inside ZenWrite Web).
2. Open Chrome/Edge and navigate to **`chrome://extensions`** (or **`edge://extensions`**).
3. Enable **Developer mode** (top-right toggle).
4. Click **Load unpacked** (top-left) and select the `chrome-extension` folder (or click **Reload** if upgrading).
5. Click the **ZenWrite AI** toolbar icon, paste one or more free Gemini API keys (comma-separated for auto-failover), and click **Save Settings**.
6. Open **WhatsApp Web**, **Gmail**, **Outlook**, **LinkedIn**, **Slack**, or **Telegram** — click the inline **✨ magic wand** inside the compose bar, or right-click highlighted text on any site!

### Windows Desktop Quick Assist (`Alt + Q`)
1. Download and unzip `ZenWrite-QuickAssist-Windows.zip` (also available from the **Get Windows App** button in the ZenWrite sidebar).
2. Double-click `ZenWriteQuickAssist.exe` (it runs silently in your Windows System Tray).
3. Paste your free Gemini API key in **Settings** and click **Save Settings**.
4. Press **`Alt + Q`** inside **Antigravity**, **WhatsApp Desktop**, **Outlook**, **Slack**, **Word**, or any Windows typing field to polish, rewrite, shorten, translate, or turn rough notes into a Clear AI Prompt in place.

---

## 🛡️ API Resiliency & Smart Key Ring Failover

* **Multi-Key Load Balancing**: Store one or more free Gemini API keys (comma-separated) in ZenWrite Web or the Chrome Extension popup. Requests automatically fail over across keys on 429 quota limits.
* **Cross-Model Independent Quota Ladder**: Automatically routes across **`gemini-3.5-flash-lite`**, **`gemini-3.8-flash`**, **`gemini-3.6-flash`**, **`gemini-3.5-flash`**, **`gemini-2.5-flash`**, and **`gemini-2.5-flash-lite`** to maximize free-tier availability on Google AI Studio.

---

## 🧪 Quality Assurance & Verification Matrix

ZenWrite maintains a rigorous automated testing and verification pipeline across both Web Application (`index.html`) and Standalone Web Editor (`web-editor/editor.html`). All **96 / 96 checks passed with 100% integrity** for refactoring commit `57392c9`:

| Test Suite | Purpose | Tests | Status |
| :--- | :--- | :---: | :---: |
| `validate_syntax.js` | JavaScript AST / Syntax Compilation across all script blocks | 4 / 4 | **PASSED** |
| `audit_cross_file.js` | Cross-File Parity & Zero Code Drift (100% byte-for-byte identical) | 2 / 2 | **PASSED** |
| `audit_bundle_integrity.js` | SHA256 Checksums, Missing Files & Private Asset Exclusions | 33 / 33 | **PASSED** |
| `test_undo_redo.js` | Persistent Undo/Redo Engine Unit Tests & Stack Invalidation | 5 / 5 | **PASSED** |
| `test_list_behavior.js` | Word-Style Smart List Intelligence & Sequential Renumbering | 17 / 17 | **PASSED** |
| `test_agent_prompt_engine.js` | AI Agent Prompt Detection, Scenario Directives & UI Parity | 17 / 17 | **PASSED** |
| `test_dom_simulation.js` | DOM Selection Ranges, Audio Playback & Markdown Render Hooks | 12 / 12 | **PASSED** |
| `run_chrome_test.js` | Real Headless Chromium Browser Integration & Event Dispatching | 6 / 6 | **PASSED** |
| **Total** | **Full Automated Verification Matrix** | **96 / 96** | **100% PASSED** |

