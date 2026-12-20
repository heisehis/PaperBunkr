# App-wide redesign: status of every parity item

Audited 2026-12-13 against the eight parity tables (themes, shell, overlays, Activity Center, first impressions, editor overlays, rings/empty/loading,
tray/installer), the scraper windows and the organizer windows. Nothing is seen on a real screen. Levels:

- **Rendered**: built, unit-tested where logic exists, and a headless real-window render (1366x768 or the window's own size) was opened and looked at.
- **Built**: written and compiled, with tests where there is logic, but no render looked at.
- **Partly**: some of the row exists; the missing part is named.
- **Not built**: nothing written.

Headless renders were looked at for: Default shell with a running job and Wanted badge; the 1050 px width; the shortcut sheet; Newsprint, Matrix and Blueprint
libraries (top rail, ambient layers); Arcade library and dialog; Screentone dialog; splash effects rain and compass; the crash window. Everything else
marked Built was not looked at.

## Themes (28 rows)

| # | Item | Status |
|---|---|---|
| 1 | Entrance per theme | Not built (only the motion duration scale per character) |
| 2 | Hover per theme | Not built |
| 3 | Default stage glow | No change needed |
| 4 | Newsprint top strip with labels | Rendered |
| 5 | Masthead header and dateline | Not built (`header` preset parsed, no consumer) |
| 6 | Mounted-print cover mat, greyscale art | Partly: frame styles for mat, neon, dashed-marks and outline-shadow on `Border.cover` built (lint passes, not rendered); greyscale art not possible (Avalonia has no grayscale effect) |
| 7 | 6-column grid | Not built (`grid.columns` parsed, no consumer) |
| 8 | Halftone ambient | Rendered |
| 9 | Hard-offset sheet dialog | Partly (2 px ink frame, square corners; no offset shadow) |
| 10 | Arcade HUD header | Not built |
| 11 | Cabinet stage | Not built |
| 12 | Neon cover edge, segmented progress | Partly (neon cover frame and segmented progress built, not looked at) |
| 13 | Scanlines ambient | Built (very faint; looked at Arcade, hard to see) |
| 14 | Neon dialog | Rendered |
| 15 | Blueprint top strip, drawing stage | Partly (top rail: no render of Blueprint rail looked at beyond the first pass; drawing stage not built) |
| 16 | Dashed frame, crop marks, 10 columns | Not built |
| 17 | Graph-paper ambient, draw-in motion | Rendered (grid); motion = duration scale only |
| 18 | Title-block dialog | Partly (frame only) |
| 19 | Matrix top rail, terminal stage | Partly (top rail rendered; terminal stage not built) |
| 20 | Phosphor art, stepped wipe | Not built (stepped = shorter durations only) |
| 21 | Letter rain | Rendered (static columns in the app shell; animated rain in the splash) |
| 22 | Prompt marks | Not built |
| 23 | Screentone thick rail | Not built |
| 24 | Panel stage | Not built |
| 25 | Outline-shadow cover | Not built |
| 26 | Skewed titles | Not built |
| 27 | Speech-tail dialog, slam | Partly (thick frame rendered; no tail; slam = shorter durations) |
| 28 | Tiers B and C | Tier B: `personality` blocks written (ambient, ring, motion, icon weight, dialog); only the built consumers react. Tier C: nothing written (themes unchanged on purpose where they were faithful) |

Also built for themes: schema 3 + 14 settings + resolver fallbacks with tests (`ThemePersonalityTests`, six passing), `PersonalityRuntime`, class sync to the window,
`personality` written into 17 families. Caps/tracking and icon weight: parsed, no consumer.

## Shell (8 rows)

| # | Item | Status |
|---|---|---|
| 1 | Rail hover expand and pin | Unchanged (Pin button hidden in top-strip themes) |
| 2 | Active item accent bar + Pill/Tint | Rendered |
| 3 | Wanted dot badge | Rendered (dot from a Wanted alert in the Activity Center) |
| 4 | Top strip rail | Rendered |
| 5 | Themed title strip, native toggle | Built; strip rendered headless, caption buttons, dragging, snapping and the switch not verified on a real window |
| 6 | Status line, pulse, alert count | Rendered (gold progress line, chip ring) |
| 7 | Width steps and minimum size | Rendered at 1050 (rail collapse); 1024x640 minimum set; header shedding below 1200 is the Library's existing behaviour |
| 8 | Sidebar removed | Built; tests updated |

## Overlays (8 rows)

| # | Item | Status |
|---|---|---|
| 1 | One command box (merge) | Partly: Ctrl+K now also opens the global Quick open (Ctrl+P) on screens without their own box; the existing per-screen boxes still own Ctrl+K on their screens and were not merged or removed |
| 2 | Per-theme frame on overlays | Rendered for dialogs; dropdown and toast frames built |
| 3 | View dropdown icons, checks, counts | Not built (existing dropdown unchanged) |
| 4 | Context menu hints, danger row | Partly (danger tokens in the menu theme; `ActionId` live hints built; no existing menu entry migrated to use it) |
| 5 | Tooltip name + keycap, 600 ms | Partly (`Hint` built and used on the rail Pin button; delay not set; no other tooltip migrated) |
| 6 | Shortcut sheet | Rendered (opens on F1, not `?`: the Library already binds `?` to its own command box) |
| 7 | Confirm with safe default | Not built |
| 8 | Edit dialog frame | Same as row 2 |

## Activity Center (6 rows)

| # | Item | Status |
|---|---|---|
| 1 | Chip ring / count / alert / quiet dot | Partly (ring rendered; count and alert badge existed; quiet dot not built) |
| 2 | Peek with cover thumbs | Not built |
| 3 | Drawer on shared families | Not built |
| 4 | Toast stack, +N more, hover pause | Built (presenter code; not exercised by a test or render) |
| 5 | Severity icon tile | Not built |
| 6 | Reading quiet mode | Built, view model tests pass (hold, error exempt, flush, setting off) |

## First impressions (7 rows)

| # | Item | Status |
|---|---|---|
| 1 | Splash in the real arrangement with per-theme effect | Rendered (rain, compass looked at; ticker, arcade, speed lines rendered, not looked at). The theme cache already existed; effect stored in it |
| 2 | Welcome live look picker | Built (four looks: Default, Newsprint, Arcade, Blueprint, applies the theme at once), view model test passes; not rendered |
| 3 | Tour anchored to controls | Not built |
| 4 | What's New grouped | Already grouped by Added/Changed/Fixed badges before this work; nothing changed |
| 5 | Update inline notes + progress | Not built |
| 6 | Crash window fixed palette | Rendered (intro text added; "Open logs folder" not added) |
| 7 | Recovery window fixed palette | Rendered; backup list text contrast fixed after the render showed dark-on-dark |

## Editor overlays (10 rows), scraper windows, organizer windows

Editor overlays (10): on inspection most already sit on the Longbox `DialogCard` frame from other sessions, with covers, kept-series marking and tabs. Added here: Quick rate has 30 px stars and an "N of 5" readout (tests pass). Goal editor now has a live one-line summary (tests pass). Not done: cover-picker hover preview, paste-data old/new values, Metron "In library" badge check, list-options live poster strip. Scraper windows: **Partly**: the match screen's table area is 300 px instead of 360 so the footer should no longer fall below
the window at 1366x768 (not rendered, not seen); the run progress card, Scrape complete's four tiles are now an equal-column grid instead of a uniform grid with margins (built and its view-model tests pass, not rendered, so the clipping fix is a guess). The run progress card, the missing thumbnails, the two exits and raw score are **not fixed**. Organizer windows (9 rows): conflict window now shows two fact cards (size, pages, date, format), a hint line (larger / more pages) and a Replace danger button, rendered; profile select shows cards with mode and base folder, rendered (no sample path); preview dialog has a Simulation banner, count card and sample cards, built, not rendered. Also built (tests pass, not rendered): the profile manager has Path / Behavior / Rules tabs (all existing cards kept, regrouped; no tall live tree beside them), and a result window after an interactive Move or Copy run with done / in place / skipped / failed counts, failure reasons and Undo this run. Not built: destination-folder tree in the preview, mode cards and group builder look, import banner restyle.

## Rings, empty and loading (5 rows)

| # | Item | Status |
|---|---|---|
| 1 | Focus ring per theme | Built (ring shadow built per style; keyboard focus not looked at) |
| 2 | Selection ring per theme | Rendered (Arcade selection ring) |
| 3 | Progress token, bar and form | Rendered (gold line); segmented and thick forms built, not looked at |
| 4 | EmptyState + error with Retry | Partly: `EmptyState` control (11 illustrations, title, reason, one action, `:error` pseudo-class) built, rendered in a test sheet; used in the Activity drawer, Books empty library and the Pull list. About 40 other empty texts in other sessions' screens are not converted; no Retry wiring |
| 5 | Skeleton loading | Partly: `skeleton`/`skeletonLine` pulse styles built (still under reduced motion); not placed in any screen |

## Tray, installer, thumbnails (7 rows)

| # | Item | Status |
|---|---|---|
| 1 | Tray status line and menu | Partly (status line, Open, Scan library now, Exit; no Continue reading, no Pause) |
| 2 | Tooltip status | Built (unit-tested text) |
| 3 | Alert dot | Existed before |
| 4 | Windows notification while in tray | Built without a new package: a hidden PowerShell call shows a toast for Warning/Error alerts while the window is hidden. The toast is labelled "Windows PowerShell" because it is not a registered Paperbunkr app id; text escaping and encoding unit-tested; never shown on screen |
| 5 | Preferences switch for it | Built: General > Windows notifications from the tray (default on) |
| 6 | Installer images and wording | Not built |
| 7 | Explorer thumbnails | No change, by decision |

## Tests

Passing: new tests for personality, status bar progress, UI settings, quiet gate, shortcut sheet, splash effect mapping and cache, tray status text, welcome looks,
plus render tests for the shell, six tier-A themes and the splash/crash windows, and the lint set. Failing, not from this work: seven theme-resource tests that expect the
old default colours, `EnsureLoaded_PopulatesThemesAndFontsOnce` (43 vs 28), `EventsCardContextMenuBuilderTests.Build_EventRow_ReturnsOpenEditDeleteEntries`, and
`ScreenInputTests.Home_BumpersAndCtrlPageKeys...`.


## Later on 2026-12-13 (third batch, built, tests pending or passing as noted, none seen on a real screen)

- Title bar rewritten after the user's screenshot (Avalonia's drawn caption buttons rendered as squares and its title text doubled over mine): `WindowDecorations.BorderOnly` plus my own minimize / maximize / close buttons drawn as paths. Headless render looks right; real caption behaviour not seen.
- Cover picker: hovering a candidate in From series / Reading list shows a large preview beside the grid; External tab loading shows skeleton tiles; "No covers found" is an EmptyState.
- Organize preview groups its sample rows under their destination folder. Organizer result window, three-tab profile manager and conflict window as described above.
- List options > Tiles has a live poster preview of the checked text lines. Edit layouts rows are cards. Goal editor has a live summary line.
- Activity drawer alert rows have a severity icon tile; history and tasks empty texts are EmptyStates. Confirm dialogs that are destructive focus the secondary button by default.
- Update dialog shows the release notes from the appcast inline (plain text, first 12 lines).
- Title strip gets masthead / HUD / ruled / terminal header borders per theme.
- Tray menu has Continue reading (opens the most recent resume candidate in the reader).

Decided not to build, with reasons:

- Greyscale cover art and text caps / tracking: Avalonia has no grayscale effect and no text transform.
- Tray "Pause background jobs": the activity service only has stop-all; a pause needs engine changes.
- Installer: the wizard images have the old background baked in; changing only the back colour would leave a seam, and rebuilding the installer was not asked for.
- Scraper match screen raw score to percent: the score is the CE-parity number; changing it is a deliberate deviation nobody approved. Pinned footer: needs a Footer slot in the modal host; the shorter table (300 px) was the fix applied instead.
- Paste-data old/new values and Metron cover thumbnails: the view models do not carry the existing values or covers.
- Tour anchoring at 1024x640, View dropdown icons, cover framing for the remaining theme families, icon weight, per-theme entrance/hover animations, stage presets, grid columns: no consumer written.

## Scraper windows fixed properly (2026-12-13, last batch)

Cause of the clipped footer, the two exits and the empty band above the title: the shared modal card (`NativePluginModalHost` in `MainWindow`) scrolled the whole dialog and drew its own empty title band and close X, while each dialog drew its own title and footer inside the scrolling body. Now a dialog can implement `IModalChrome` (title, subtitle, footer, close X on/off, body scrolls). The card shows the title and subtitle in its header and the dialog's footer pinned under the body; scraper and organizer dialogs turn the X off because they have their own exits. The match review table row now takes the remaining height instead of a fixed 300 px. "Scrape complete" tiles are an equal-column grid, so none clip. The run-progress card (batch header with no dialog on screen) is now a non-modal strip at the top instead of a blocking card. Header cells of the match table have a minimum width of 72. Verified: a headless render at 1366x768 of the match dialog and Scrape complete inside the card (footer inside the screen, no X, no empty band, four tiles whole), 223 targeted tests. In that harness the match table drew no rows because the DataGrid theme is not loaded there, so the rows themselves were not seen. Not changed: raw score (CE-parity number), thumbnails on "Check the changes".

## Two user-reported bugs (2026-12-13, evening)

1. **Activity Center drawer opened invisible** (opacity stayed 0 while it took up space). Reproduced in a headless test (`ShellRenderTests.TheActivityDrawer_OpensWithVisibleContent`): the style `UserControl.open Border#DrawerRoot` never took effect. Fix: the drawer view copies its `open` / `closing` classes onto its panel and the styles select `Border#DrawerRoot.open` / `.closing`. Test passes and the render shows the drawer. Not seen in the real app.
2. **Focus ring drawn above the Activity peek.** Rings are adorners, which draw above every overlay. `FocusRingAdorner` now hides itself when something other than its own control (or a part of it) sits at the control's centre. Covered by `FocusRingRenderTests.AFocusRing_IsHiddenWhileAnOverlayCoversItsControl`. Not seen in the real app. Limit: only the control's centre is sampled, so a ring is hidden only when the centre is covered.

Also built after the third batch: tour callout clamps inside the window at 1024x640; "Check the changes" rows show cover thumbnails; Paste data shows "old → new" (old value only when pasting onto one book).

## Final pass (2026-12-13, night): the leftover list

- **Command box.** Already merged in practice: every per-screen Ctrl+K box is the one shared Quick open overlay opened with that screen's own action list (`QuickOpenService.Actions`). Ctrl+K now also opens it on screens with no box of their own. No separate boxes remain to remove; deleting the per-screen actions would remove other sessions' features, so they stay.
- **Entrance and hover animation per theme.** `PbMotionEase` and `PbMotionMoveEase` are now `ThemedEasing` objects that read the active theme's motion character at run time (spring unchanged; linear, stepped quarter-steps, slam, draw). Every transition that already referenced them follows the theme, which fixes the earlier limit where the replacement only applied to later loads. Unit-tested; not seen.
- **Stage looks.** A non-clickable frame over the content area: cabinet (4 px soft accent), terminal (1 px accent), drawing (inset hairline), panel (3 px ink), front page (3 px top rule). Not seen.
- **Icon weight.** Themes with an icon weight of 2.3 or more draw the nav rail icons filled (`pbIconBold`). FluentIcons has only regular and filled, so a continuous stroke weight is not possible. Not seen.
- **Grid columns.** Not built: the Library's tile grid is sized by its cover-size control (Library session); wiring `grid.columns` into it needs that session.
- **View dropdown icons, tooltips and menu entries on live hints.** The Library View and filter menus already belong to the Library redesign (filter chips, option rows); `Hint` and `ActionId` exist and are used by the rail Pin button, so any screen can adopt them, but no other screen was changed.
- **Empty states.** Converted: Books, Pull list, Activity drawer (3), OPDS, Sharing, Cover picker, Continuity timeline, Home Because you read, Home reading lists, Detail related and activity, Library preview. Left as inline captions on purpose: texts inside tight cards, tab bodies and Preferences, which another session owns.
- **Metron thumbnails.** Not built: the Metron series row has no cover data.

## Last items (2026-12-13, late), built, tested where noted, none seen on a real screen

- **Tile size.** One setting, Preferences > General > Tile size (Theme default, Small 0.85, Medium 1.0, Large 1.2), stored in `ui-settings.json`. Theme default uses the theme's `grid.columns` (8 / columns, clamped to 0.8 to 1.3, 1.0 when the theme sets none). The Library's poster and Tiles sizes and the Events cards multiply by it and refresh when it changes. Books, Home and Detail tiles do not follow it yet.
- **Menu shortcut hints.** Context menu entries whose header is Open, Rename, Delete, Remove or Refresh show the user's current key from the input service, whatever builder made the menu; an entry's own `InputGesture` or `ActionId` still wins.
- **Cover art filter.** Grayscale (Newsprint, Screentone) and tint (Matrix, Arcade) are applied to each cover as it loads (`CoverArtFilterer`); covers already on screen change on their next load. Earlier "impossible" was wrong: only Avalonia's built-in effects lack it.
- **Metron series rows** show the library's cover for series already in the library; Metron's series list carries no image.
- **Installer.** Wizard image regenerated (gold stripes, "Your comics. Your machine."), wizard background colours changed from #0A0B0D to the app's #0F0D0B. The installer was not rebuilt.
- **Test isolation fix.** A theme render test had overwritten the real `splash-theme.json`; it now writes to its own temp copy, and the polluted file was deleted.

## 2026-12-19: audit after Codex, and the nav rail

Codex (15 to 16 December, uncommitted) added: a `personality.splash.effect` setting with 22 per-theme splash effects, per-theme navigation glyph overrides in 17 skins, and a framed tile around every rail glyph.

Fixed here:

- **Nav rail.** The nine framed tiles are gone. One highlight plate with an accent bar slides between destinations (left rail and top strip), glyphs grow on hover and when active, groups are split by thin dividers, labels are 12 to 13 px, the pin button no longer competes with the selected destination. The plate takes each theme's dialog shape. Covered by `RailRenderTests` (the plate sits on the active button after navigation).
- **Glyphs.** Six themes drew Insights as a plain grid; they now use chart symbols.
- **Splash setting.** Built-in themes ignored their own `splash.effect` JSON because a table in `ThemeService.Splash.cs` overrode it. The JSON now wins; the table is the fallback.

Still open, not from this pass: `SharedFamiliesAreNotRestyledLocally` fails on `SelectionActionBar.axaml` (Library session). The other Library dialogs have not been audited for the Longbox look.

## 2026-12-20: splash screens redone, Library dialogs restyled

- Every non-default theme splash is now its own composition (`Views/Splash/*Scenes.cs`, hosted by `SplashEffectLayer`): 21 scenes, one class each. Default keeps the glow and dots splash. Codex's particle effects are gone.
- When a scene is active the XAML hero, footer and progress bar stay in the tree (opacity 0) and the scene draws name, progress, status and version.
- `SplashSceneRenderTests` renders every built-in theme mid-entrance and settled. Two `CosmeticsPitchSliceTests` splash tests now pass `SplashPalette.Default` instead of reading the real `splash-theme.json`.
- Longbox style (class, capital titles) applied to Edit collection, List options, Edit layouts, Merge series, Paste data and Name workspace (`LibraryDialogRenderTests`). Book property dialogs are the Books session's and were left alone.
- Seen as headless renders only. Not seen: splash motion in the real app, the dialogs on screen.

## 2026-12-20: welcome screen and tour redesigned

- Welcome is a two-pane card: a live splash preview of the chosen look beside the three setup cards. Default previews `ShelfScene`.
- Tour: ring and arrow on the real rail button, counter, progress bar, section icon; works with the side rail and the top rail. A Wanted step was added (9 steps).
- Bug fixed: only Smart Lists and Reading Lists had `x:Name` on their rail buttons, so the tour skipped every other step.
- `FirstRunRenderTests` drives both in the real `MainWindow` at 1366x768 and 1024x640. It runs the tour with no-op navigation, because opening Insights headless throws a cross-thread dispatcher error (not investigated; the tour navigates there in the app).
- Not seen on screen. What's New was not redesigned.
