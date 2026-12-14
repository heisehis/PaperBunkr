---
name: verify-paperbunkr
description: Prove a Paperbunkr feature works by running it, not by reading it - headless real-window renders and keyboard drives against a throwaway database, or an isolated launch of the real desktop app. Use before calling UI or behaviour work done, when something is "built, not seen on screen", or when asked to check, verify or screenshot a feature.
---

# Verify Paperbunkr

Avalonia desktop app. Everything here runs against a throwaway database. The real library in `%APPDATA%\Paperbunkr` is never read or written.

## Rules that always apply

- **No computer-use, ever.** Permanently denied for this project.
- **No UI automation (FlaUI, `Paperbunkr.App.UiTests`) unless the user asks for it for this task.** A request to "verify" is not that request.
- **Never force-kill Paperbunkr.** No `Stop-Process -Force`, no `taskkill /F`. Ask the user to close it.
- **One build or test at a time**, including other sessions'. If one is running, wait.
- **Targeted test filters only.** Never the whole App or Data suite.
- **Compile errors in files you did not touch** usually mean another session is mid-edit in this shared tree. Do not fix or revert them. Wait, then rerun.
- **No comments** in any probe or script you write.
- A reported visual bug with a screenshot is already evidence: diagnose from it and the code first, do not build a repro here unasked.

## Pick the level

| Level | Proves | Does not prove | Permission |
|---|---|---|---|
| 1. Headless | layout at 1366x768, bindings, commands, keyboard and focus, database effects | GPU compositor, animation timing, WebView book reader, native file dialogs, OS shell integration | none |
| 2. Isolated launch | everything, judged by the user looking at it | nothing is automated | tell the user before opening a window |
| 3. FlaUI | real input on the real exe | WebView gestures are unreliable under it | the user must ask |

Report which level you reached. "Tests pass" at level 1 is not "seen on screen".

## Doctor

Read-only. Run first, and again when anything looks off.

```powershell
powershell -NoProfile -File .claude/skills/verify-paperbunkr/scripts/verify.ps1 -Mode doctor
```

## Level 1: headless

An existing class, if one covers the feature (see `features/`):

```powershell
powershell -NoProfile -File .claude/skills/verify-paperbunkr/scripts/verify.ps1 -Mode headless -Filter CollectionBannerRenderTests
```

Otherwise copy `references/Probe.cs.txt` to your scratchpad, change the seed data and the steps, and run it:

```powershell
powershell -NoProfile -File .claude/skills/verify-paperbunkr/scripts/verify.ps1 -Mode headless -Probe <path to your probe>
```

The script copies the probe into `Paperbunkr.App.Tests`, runs it, deletes the copy, and writes PNGs and `test-output.txt` to `TestResults/verify/<stamp>/` (gitignored).

Probe standards:

- Use the real `MainWindow` and reach the feature the way a user does: navigation command, then key presses or the bound command of a visible control. Do not set view-model flags to jump to the end state.
- Assert the resulting state **and** its side effect (database row, file on disk). Snap before and after.
- Keep the database, `AppDataPaths.RootOverride` and cover-cache redirects in the template. Without them the test reads the real profile.
- A faint or washed-out panel may have been captured mid-transition. Settle layout again or snap later before calling it a defect.
- Open every PNG with Read and look at it. A passing assert with a blank or clipped render is a failure. Cover art may be missing in headless renders; that alone is not a bug.

## Level 2: isolated launch

Build first if doctor says the build is stale, then tell the user a second Paperbunkr window is about to open with a fake library.

```powershell
dotnet build src/Paperbunkr.App/Paperbunkr.App.csproj
```

```powershell
powershell -NoProfile -File .claude/skills/verify-paperbunkr/scripts/verify.ps1 -Mode launch
```

It seeds three series of four issues, a collection ("Verify shelf") and a reading list ("Verify reading order") with generated pages, then starts the app with `PAPERBUNKR_DATA_DIR` and `PAPERBUNKR_DB_PATH` pointing at the run folder under `%TEMP%\paperbunkr-verify\`. Ready means the main window is up; check `data\logs\startup.log` in the run folder if not. Give the user the exact steps and the expected result from the feature file, and wait for their answer. Pass `-Run <folder>` to reopen the same data, for checks that need a restart.

The isolated app shares nothing with the real one on disk, but it may check for updates online, and Preferences actions such as file associations or thumbnail registration change the real machine. Do not exercise those here.

## Level 3: FlaUI

Only when asked. `src/Paperbunkr.App.UiTests/AppFixture.cs` already launches an isolated instance. Run one class at a time, and warn that it takes over mouse and keyboard focus.

## Cleanup

After the user has closed the isolated window:

```powershell
powershell -NoProfile -File .claude/skills/verify-paperbunkr/scripts/verify.ps1 -Mode cleanup -Run <run folder>
```

Evidence under `TestResults/verify/` stays.

## Reporting

State the level, what you drove, what you saw, the evidence paths, and what is still unproven.
