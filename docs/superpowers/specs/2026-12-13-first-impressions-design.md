# First impressions: splash, welcome, tour, What's New, update, crash and recovery

## Background

Part of the app-wide redesign. Audit 4-5/10. Design reference: `side-session-notes/.../first-mock.html` (also published privately). Where the mock and this document differ, this
document wins. Builds on `2026-09-09-startup-onboarding-whats-new-design.md`.

Facts from the code (2026-12-13): `SplashWindow` 512×372 borderless with a fixed dark colour; `WelcomeOverlay` 560×460 with three equal cards (comic folder, book folder, CE import)
and "Skip for now"; `WelcomeTourOverlay` coach marks laid out for 1200×760; `WhatsNewOverlay` 560×460 list; `UpdateAvailableOverlay` 480×360 (link to notes, startup checkbox);
`CrashReportWindow` 640×480 and `DatabaseRecoveryWindow` 560×440 as separate windows.

## Decisions (user, 2026-12-13, all as recommended)

1. Splash takes the last-used theme (accent, type, ambient layer, progress style) from a small cache file written whenever the theme changes; it never reads the database.
2. Welcome gains a row of four live looks (Default, Newsprint, Arcade, Blueprint) that applies immediately; the three folder/import cards stay.
3. What's New groups the changelog Added / Improved / Fixed with no links; the Update dialog shows the first release-note bullets inline and the download progress inside the dialog.
4. Crash and Database recovery windows get a fixed brand palette (Longbox colours, logo, plain-language steps), never a theme; all current actions stay.
5. (No decision needed) The tour anchors to the real controls and repositions for any window size down to the new 1024×640 minimum.

## Splash correction (user, 2026-12-13)

The first mock's splash did not match the current arrangement and dropped the existing bubble effect. Corrected in `splash-mock.html` (also published privately): the layout is copied from
`SplashWindow.axaml` (512×372 transparent window, 16 px margin card, 152 px emblem box with glow and breathing beside the hero title and tagline, status left and version right, 3 px loading bar,
the real `paperbunkr-logo-splash.png`). Every theme keeps the breathing emblem and glow and gets its own ambient effect, replacing the rising dots only where noted:

| Theme | Effect (custom Avalonia control, like `AmbientDotsOverlay` / `MatrixRainOverlay`) |
|---|---|
| Default | Rising dots, unchanged |
| Newsprint | Ticker tape of headlines drifting left, halftone wave, emblem stamps in |
| Arcade | Twinkling pixel stars, scanline sweep, scrolling grid floor, segmented progress |
| Blueprint | Graph paper, compass circle drawn around the emblem, dimension line |
| Matrix | Letter rain behind the content (reuses `MatrixRainOverlay`), text on a dark plate |
| Screentone | Speed lines from the emblem over a shifting screentone |

Reduced motion (and `GetSplashAmbientMotion` off) draws one static frame. Splash effects read the theme's `personality.ambient` preset via the startup cache.

## Design

- **Splash cache.** `startup-theme.json` next to the database: theme key, accent, background, ambient preset, progress style, display font. Written by `ThemeService` on apply; read by `App.axaml.cs` before the
  splash shows; missing or invalid falls back to the Longbox default. Splash uses the same personality presets as the app (themes spec).
- **Welcome theme row.** `ThemeService.Apply` live; also written to settings as the user's choice. Reuses `ThemeGalleryTile`'s mini preview.
- **What's New / Update.** `ChangelogEntryView` groups by heading in `CHANGELOG.md`; Update parses the first 4 bullets of the release notes it already downloads; progress via `IUpdateService` events.
- **Crash / recovery.** `FirstLookShell`-style fixed styles in the window's own resources (no `DynamicResource` to theme tokens); same buttons plus "Open logs folder" on crash.
- **Tour.** Targets resolved by `AutomationId`, popover positioned with `PopupFit`; skip/next keyboard handled by the shared tab handling.

## Files

`Views/SplashWindow.axaml(.cs)`, `ViewModels/SplashViewModel.cs`, `App.axaml.cs`, `Services/ThemeService*.cs` (cache write), `Views/WelcomeOverlay.axaml`, `Views/WelcomeTourOverlay.axaml`,
`Views/WhatsNewOverlay.axaml`, `Views/ChangelogEntryView.axaml`, `Views/UpdateAvailableOverlay.axaml`, `Views/CrashReportWindow.axaml`, `Views/DatabaseRecoveryWindow.axaml`.

## Testing

Splash cache round-trip and corrupt-file fallback; Welcome theme apply; changelog grouping parser; update progress states; headless renders of each window/overlay (default, Daylight, one tier-A theme,
Reduced); tour at 1024×640; crash and recovery windows render without the theme resources loaded.

## Parity checklist (all not built)

| # | Mock element | App implementation | Status |
|---|---|---|---|
| 1 | Splash in the real arrangement, per-theme effect, segmented progress (Arcade, Matrix) | cache file + splash presets + effect controls | not built |
| 2 | Welcome live look picker | theme row in `WelcomeOverlay` | not built |
| 3 | Tour anchored to controls | anchors + `PopupFit` | not built (tour not looked at in the mock beyond one step) |
| 4 | What's New grouped | `ChangelogEntryView` grouping | not built |
| 5 | Update inline notes + progress | `UpdateAvailableOverlay` | not built |
| 6 | Crash fixed-palette window, steps, Open logs folder | `CrashReportWindow` | not built |
| 7 | Recovery fixed-palette window, backup list | `DatabaseRecoveryWindow` | not built |

Differences from the mock: progress and step text are a timer; crash/recovery text is invented; frames drawn, real windows use the OS frame (splash none); tour anchors fixed; checked only in headless Chrome
(splash Arcade, Welcome Newsprint, Update and Crash Default, What's New Blueprint); the Recovery and Tour screens and the Matrix/Screentone themes were not looked at.
