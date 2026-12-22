---
name: update-and-sync
description: >-
  Safely syncs the active local git repository with its remote GitHub branch
  (fast-forward pull), handles locked Windows tray binaries like
  ZenWriteQuickAssist.exe (stop, pull, SHA-256 verify, detached relaunch),
  and keeps this skill synced globally across Home and Office PCs. Use whenever
  the user says "update and sync", "sync this pc", "pull latest from github",
  or switches between Home PC and Office PC.
---

# Update and Sync (Multi-PC Workflow)

Use this procedure whenever the user says **`update and sync`** (or asks to sync the current workspace with GitHub after working on their other PC).

## 1. Inspect Safely First (Read-Only)

Run a single check before mutating anything:

```powershell
$branch = (git rev-parse --abbrev-ref HEAD).Trim()
git fetch origin
git log "HEAD..origin/$branch" --oneline
git log "origin/$branch..HEAD" --oneline
git status --short
```

### Safety Stop Rules
- If `origin/$branch..HEAD` has **unpushed local commits**, **STOP** and report them to the user. Never force-reset or discard local commits.
- If `git status --short` shows **uncommitted edits or untracked code files** (anything other than an auto-updated `desktop-assistant/ZenWriteQuickAssist.exe`), **STOP** and ask the user whether to commit, stash, or discard them before pulling.

## 2. Unlock Binaries & Fast-Forward Pull

### If this workspace is ZenWrite (`desktop-assistant/ZenWriteQuickAssist.exe` exists):
1. Stop any running `ZenWriteQuickAssist` process so Windows releases the file lock:
   ```powershell
   Get-Process -Name ZenWriteQuickAssist -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
   Start-Sleep -Milliseconds 300
   ```
2. If `desktop-assistant/ZenWriteQuickAssist.exe` was the **only** modified file (from the in-place auto-updater), restore it cleanly:
   ```powershell
   git checkout -- desktop-assistant/ZenWriteQuickAssist.exe
   ```
3. Fast-forward pull:
   ```powershell
   git pull --ff-only origin $branch
   ```

### For any other clean git repository:
```powershell
git pull --ff-only origin $branch
```

## 3. Verify Synced State & Relaunch Tray App (ZenWrite)

1. Confirm clean status: `git status -sb` and `git log -n 5 --oneline`.
2. If `desktop-assistant/version.json` and `desktop-assistant/ZenWriteQuickAssist.exe` exist:
   - Verify the SHA-256 of `desktop-assistant/ZenWriteQuickAssist.exe` matches `sha256` in `desktop-assistant/version.json`.
   - If `index.html` and `web-editor/editor.html` exist, confirm their SHA-256 hashes match.
   - Relaunch `desktop-assistant/ZenWriteQuickAssist.exe` **detached** via `Invoke-CimMethod` (so it survives when the shell session closes):
     ```powershell
     $exe = (Resolve-Path 'desktop-assistant\ZenWriteQuickAssist.exe').Path
     $dir = Split-Path $exe
     Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = ('"' + $exe + '"'); CurrentDirectory = $dir }
     ```
   - In a **separate** command, wait `900ms` and verify `Get-Process -Name ZenWriteQuickAssist` shows `Responding: True` and `ProductVersion` matching `desktop-assistant/version.json`.

## 4. Keep This Skill Synced Globally Across PCs

If `.agents/skills/update-and-sync/SKILL.md` exists in the workspace, copy it to `%USERPROFILE%\.gemini\config\skills\update-and-sync\SKILL.md` whenever the global copy is missing or differs, so all other projects on this PC automatically share the latest version:

```powershell
$src = '.agents\skills\update-and-sync\SKILL.md'
$dstDir = Join-Path $env:USERPROFILE '.gemini\config\skills\update-and-sync'
$dst = Join-Path $dstDir 'SKILL.md'
if (Test-Path $src) {
    New-Item -ItemType Directory -Force -Path $dstDir | Out-Null
    Copy-Item -Path $src -Destination $dst -Force
}
```

## 5. Final Report (Plain English)

Reply briefly with:
- Pulled commits (or confirm already up to date).
- Confirmation that the working tree is clean on `<branch>...origin/<branch>`.
- For ZenWrite: confirm binary SHA-256 match, synced web files, and running tray app `ProductVersion` / `PID`.
