# Shell: nav rail, title bar, status bar, window

## Background

Part of the app-wide redesign (see `2026-12-13-theme-personality-design.md`). Audit rating 4-5/10. Design reference: the Shell mock
(`side-session-notes/.../shell-mock.html`, also published privately as https://claude.ai/artifact/NXX6g3YBvnSrG82A6EhhNi). Where the mock and this
document differ, this document wins.

Facts from the code (2026-12-13): `MainViewModel.ShowContextualSidebar` is hard-coded `false`, so the 236 px `ContextualSidebar` border in
`MainWindow.axaml`, its `OnSidebarKeyDown` handler and the Personalize "Sidebar style" (Pill/Tint) style nothing. `MainWindow` sets no
`MinWidth`/`MinHeight` (opens 1200×760). The title bar is the native Windows one. The rail is 64 px, hover-expands to 200 px, has a Pin
button and ten fixed items. `StatusBar` is 26 px: context text left, Activity chip right.

## Decisions (user, 2026-12-13, all as recommended)

1. Remove the empty `ContextualSidebar`, `ShowContextualSidebar` and `OnSidebarKeyDown`.
2. Keep Personalize "Sidebar style" Pill/Tint and apply it to the rail's active item; the accent bar is always on.
3. Themed 32 px title strip (logo, "Paperbunkr", current screen, system buttons), with a Preferences switch back to the native bar.
4. A dot badge on Wanted for new releases; no other badges unless asked. No new rail items.
5. Status bar keeps its 26 px frame and gains a 2 px accent progress line along its top edge while a job runs.
6. Minimum window 1024×640. Below 1200 the command box becomes an icon; below 1100 a pinned rail collapses and the header keeps one tab.

## Design

- **Rail.** Behaviour unchanged (hover expand, pin, tooltips when collapsed, `AutomationId`s kept). Active item: 3 px accent bar plus soft tint
  (Pill = rounded tint, Tint = full-row tint). Chrome preset `rail = top` (themes) renders the same ten items as a labelled top strip; the
  Pin button is hidden there. Width animation stays a documented reflow.
- **Title bar.** Avalonia `ExtendClientAreaToDecorationsHint` with system caption buttons kept (drag, snap, double-click maximise stay native).
  The strip takes `PbChrome` colours and the theme's header preset borders. Setting `ThemedTitleBar` (default on), stored with the other
  window settings; native bar when off. The splash and overlay host windows are unaffected.
- **Status bar.** Frame and context text unchanged; the Activity chip is restyled in the Activity slice. Progress line shows determinate or
  indeterminate state from `StatusBarViewModel`; the pulse follows the motion setting.
- **Min size.** `MinWidth=1024`, `MinHeight=640`; the shed steps are `Window` width classes driven in `MainWindow.axaml.cs`.
- **Removal.** Delete the `ContextualSidebar` border, `ShowContextualSidebar` and its notifications, and the sidebar key handler; keep
  `PersonalizationRuntime.IsSidebarPill/Tint` and retarget `Classes.sidebarPill/Tint` to the rail items.

## Files

`Views/MainWindow.axaml(.cs)`, `ViewModels/MainViewModel.cs`, `Views/StatusBar.axaml`, `ViewModels/StatusBarViewModel.cs`,
`Services/ThemeService.Personalization.cs` (description text only), Preferences > Appearance (title bar switch, sidebar-style wording),
tests (`MainWindow` headless, `XamlConsistencyLintTests`). Collision: `MainWindow.axaml(.cs)` is modified by other sessions today.

## Testing

Headless real-window render at 1366×768, 1100 and 1024 wide in default and Daylight plus a top-strip theme; keyboard reach of the rail;
`RealWindowKeyboardTests` still pass; lint set. Title bar on screen needs the real app (native caption behaviour cannot be proven headless).

## Parity checklist (all not built)

| # | Mock element | App implementation | Status |
|---|---|---|---|
| 1 | Rail hover expand and pin | unchanged | not built (no change) |
| 2 | Active item bar + tint | accent bar, Pill/Tint classes on rail | not built |
| 3 | Wanted dot badge | badge on Wanted rail item bound to new-release count | not built |
| 4 | Top strip rail (themes) | `rail = top` preset | not built (themes slice) |
| 5 | Themed title strip, native toggle | extend client area + setting | not built |
| 6 | Status line, pulse, alert count | `StatusBar` progress line | not built |
| 7 | Width steps 1200 / 1100 / 1024 | width classes + MinWidth/MinHeight | not built |
| 8 | Sidebar removed | delete border, property, handler | not built |

Differences from the mock: native bar drawn from memory; rail width swaps instantly in the mock; Activity chip panel not mocked; nothing seen on screen.
