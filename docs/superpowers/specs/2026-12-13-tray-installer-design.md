# Tray, Windows notifications, installer, Explorer thumbnails

## Background

Last part of the app-wide redesign. Design reference: `side-session-notes/.../extras-mock.html` (also published privately). Where the mock and this document differ, this document wins.

Facts from the code (2026-12-13): `TrayIconService` has the tooltip "Paperbunkr", a left-click that restores the window and a native menu of Restore and Exit (`MinimizeToTray` setting in Preferences > General). The installer is Inno Setup
(`installer/Installer.iss`, `WizardStyle=modern dynamic`, brand images, Welcome copy, "Make it yours" tasks with per-format comic and book associations, startup launch, all off by default). Explorer thumbnails are a native shell
handler (`src/Paperbunkr.ShellThumbnails`, layout B chosen by the user). The OS draws the tray menu, tooltip, notifications and the installer pages, so themes do not apply to any of them.

## Decisions (user, 2026-12-13, all as recommended)

1. Tray menu: status line (Idle / Scanning 42%), Open Paperbunkr, Continue reading with series and issue, Scan library now, Pause background jobs, separator, Exit. Tooltip shows the same status; the icon gets a small dot when alerts wait.
2. Windows notifications while minimised to the tray: a finished job or an error only, on by default, with a Preferences > General switch. New behaviour.
3. Installer: keep Inno and the Finished page (confirmed on screen 2026-09-09). Refresh the side image and small badge to the current logo and Longbox colours and tidy wording; task grouping stays as it is (all off by default). The installer is not built unless the user asks.
4. Explorer thumbnails: no change (layout B stays; a reading-progress badge would be a new feature and the handler cannot cheaply read the database).

## Design

- `TrayIconService` builds the menu from `IActivityService` and the continue-reading source (same source as the Library stage); items update on activity change; Pause toggles `IActivityService` background pause (existing `StopAll` semantics are not reused: Pause must resume).
- Tray icon dot: second icon resource, swapped when `AlertCount > 0`.
- Notifications: `IWindowsNotifier` (Avalonia has no cross-platform API; use the Windows toast API on Windows only, no-op elsewhere), fired from `CompletionToastRequested` and error alerts only while the window is hidden; clicking opens the library or Library Health.
- Setting `NotifyWhenInTray` (default true) in `AppSettings` (migration) and Preferences > General.
- Installer: new `Assets/WizardImage.png` / `WizardSmallImage.png` (keep the pre-padded 900×1723 aspect rule from the 2026-09-09 notes); wording edits in `[Messages]` only.

## Files

`Services/TrayIconService.cs`, `Views/MainWindow.axaml.cs` (tray wiring), `Services/ActivityService*.cs`, new `Services/WindowsNotifier.cs`, `Views/Preferences/GeneralSection.axaml`, `AppSettings` + migration, `installer/Installer.iss` and `installer/Assets/*`.
Collision: `MainWindow.axaml.cs` and the Preferences General section are touched by other sessions.

## Testing

Menu-builder unit tests (items per state), notifier gating tests (hidden vs visible, setting off), settings migration test; the installer assets and wording are checked by compiling with `ISCC` only when the user asks; tray and notifications need the real app on screen.

## Parity checklist (all not built)

| # | Mock element | App implementation | Status |
|---|---|---|---|
| 1 | Tray status line + new menu items | `TrayIconService` | not built |
| 2 | Tooltip status | `TrayIcon.ToolTipText` | not built |
| 3 | Alert dot on icon | second icon resource | not built |
| 4 | Windows notification for finished/error | `WindowsNotifier` + setting | not built |
| 5 | Preferences switch | `GeneralSection` | not built |
| 6 | Installer Welcome/Tasks/Finished look | `Installer.iss` assets + wording | not built, no installer built |
| 7 | Explorer thumbnails | none | no change |

Differences from the mock: menu, tooltip and toast are drawn from memory of Windows 11; the Inno pages are drawn approximations (the Finished page is not modified); the tray icon is the splash logo scaled; checked only in headless Chrome.
