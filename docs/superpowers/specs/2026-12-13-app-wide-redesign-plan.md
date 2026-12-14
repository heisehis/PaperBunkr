# App-wide redesign (outside the screens) — Implementation Plan
*Implements: `2026-12-13-theme-personality-design.md`, `-shell-design.md`, `-overlays-design.md`, `-activity-center-design.md`, `-first-impressions-design.md`, `-editor-overlays-design.md`, `-rings-empty-loading-design.md`, `-tray-installer-design.md` (all in this folder; each has its own parity table)*

Written 2026-12-13. **Nothing in this plan is built.** Specs are approved by the user; the plan itself is approved to be written, and starting any step needs the user's go (see the gate).

## Ground rules (from CLAUDE.md, memory and the user)

- One session writes shared files and builds at a time. Order seen on 2026-12-13: Preferences, then Home, then Library edits. Check `git status` and the linked sessions before every step; do not edit files other sessions have uncommitted changes in (today that includes `Styles/Controls.axaml`, `AppTokens.axaml`, `Primitives.axaml`, `Typography.axaml`, `MainWindow.axaml(.cs)`, `ThemeSkinProjector.cs`, `ThemeIconRegistry.cs`, `ContextMenuHost.cs`, `ToastRequest.cs`, default and Newsprint `theme.json`).
- No comments in code, XAML or project files. Debug builds only (Release fails on a licence), scratch `OutDir` if the app is open. Never force-close the app, never migrate the user's database from a test, no commits, no stashing, no new worktrees.
- Targeted tests only: `dotnet test src/Paperbunkr.App.Tests --filter "FullyQualifiedName~<Class>"` plus the lint set (`XamlConsistencyLintTests`, `ThemeHardcodedColorLintTests`, `SharedControlsStyleTests`); the `Speed!=Slow` set once per phase end; never two builds at once; kill test and compiler processes afterwards.
- New `.axaml` always lands with its `.axaml.cs` in the same step (AVLN2000 gotcha). A new hotkey goes through `InputActionIds` / `InputActions.Core` and `ScreenInput`, never a `KeyDown` on a screen.
- Reporting: say "built" or "built and rendered", never "verified" for something not seen. Render with the `verify-paperbunkr` skill (headless real-window renders, throwaway database). Every difference from an approved mock is listed.
- Update `docs/paperbunkr-todo.md` by hand after each phase (status, what was verified, what was only built).

## Gate 0: Coordination (before any code)

**Files:** none.
**What:** (1) Ask the user to confirm the build lock is free and which phase starts. (2) Message the Library, Home, Insights, Continuity/Events, Cast/Characters, Reader and Reading Lists sessions about the command-box merge (Phase 6) and the shared tokens (Phases 1-2); agree who owns each per-screen command box. (3) Confirm the Preferences session has not already built What's New (it was told on 2026-12-13 that this plan owns it).
**Depends on:** none.
**Verify:** user's go recorded in `side-session-notes/.../app-wide-decisions.md`.

## Phase 1: Foundation (no visible change)

### Step 1: Personality vocabulary and schema v3
**Files:** `Theming/ThemeDocument.cs` (edit: `CurrentSchemaVersion` 3, accept 2 and 3, `personality` layer), `Theming/ThemeVocabulary.cs` (edit), `Theming/ThemeResolver.cs` (edit: defaults equal today, unknown preset diagnostic + fallback, 3:1 ring clamp), new `Theming/ThemePersonality.cs` (enums: shape, density, type caps/tracking, motion character, ambient, icon weight, cover, chrome rail/header/stage/dialog, ring style, progress fill), `docs/themes/` authoring notes.
**What:** parse, resolve and expose `personality.*` with defaults identical to the current look; nothing consumes it yet.
**Depends on:** Gate 0.
**Verify:** new tests in `Tests/Theming/ThemePersonalityTests.cs` (default equals today, bad preset falls back, v2 file loads, 3:1 clamp); `ThemeResolverTests`, `ThemeAuthoringTests`, `ThemeV2BuiltInTests`; goldens must be unchanged (`Goldens/theme-resources` diff is empty).

### Step 2: Runtime resources for personality
**Files:** `Theming/Runtime/ThemeSkinProjector.cs` (edit), `Theming/Runtime/ThemeRuntimeApplier.cs` (edit), `Styles/AppTokens.axaml` (edit: `PbRingStyle*`, `PbShadow*`, `PbBorderStyle*`, `PbProgressBrush`, `PbProgressTrackBrush`, motion character set), `ThemeStateStyleHost` untouched.
**What:** project personality into `PbPersonality.*` app resources with default values equal to current look; add `PbProgress*` defaulting to the Longbox gold. Do not yet restyle consumers.
**Depends on:** Step 1.
**Verify:** `ThemeApplyTransactionTests`, `ThemeStateStyleLeakTests`, `ThemeSkinTests`; golden snapshots regenerated only for the intended new keys, one filtered theory at a time (`PB_UPDATE_GOLDENS=1`).

## Phase 2: Shell (spec: shell design)

### Step 3: Remove the empty sidebar, set the minimum size
**Files:** `Views/MainWindow.axaml(.cs)`, `ViewModels/MainViewModel.cs` (remove `ShowContextualSidebar`, notifications, `OnSidebarKeyDown`), `Services/ThemeService.Personalization.cs` (description only: Sidebar style now styles the rail).
**What:** delete the 236 px shell; `MinWidth=1024`, `MinHeight=640`; width classes for 1200 and 1100 (command box to icon, pinned rail collapses, header keeps one tab).
**Depends on:** Gate 0 (MainWindow is shared).
**Verify:** `RealWindowKeyboardTests` (rail reach), new `MainWindowWidthClassTests`, headless render at 1366, 1100, 1024 wide in default and Daylight; lint set.

### Step 4: Rail active item, Wanted badge, status-bar progress line
**Files:** `Views/MainWindow.axaml` (rail styles), `ViewModels/MainViewModel.cs` (new-release count), `Views/StatusBar.axaml`, `ViewModels/StatusBarViewModel.cs`.
**What:** accent bar plus Pill/Tint on the rail's active item; dot badge on Wanted; 2 px progress line along the status bar top while a job runs.
**Depends on:** Step 3.
**Verify:** view model tests for the badge count and progress value; render; lint set.

### Step 5: Themed title bar
**Files:** `Views/MainWindow.axaml(.cs)` (extend client area, caption buttons kept), `Views/Preferences/GeneralSection.axaml` (switch back to native), settings column + migration.
**What:** 32 px strip with logo, "Paperbunkr", current screen name, system buttons; setting `ThemedTitleBar` default on.
**Depends on:** Step 3.
**Verify:** headless render; on-screen check by the user (caption behaviour, drag, snap cannot be proven headless); migration test (never against the user's database).

## Phase 3: Theme personality consumers (spec: theme personality design)

### Step 6: Chrome presets
**Files:** `Views/MainWindow.axaml` (rail left/top), `Views/LibraryScreen.axaml` and `Views/LibraryToolbar.axaml` (header and stage presets: coordinate with the Library session), `Styles/Controls.axaml` (preset classes), `Controls/DialogCard.cs` (dialog presets).
**What:** header (flat, ruled, masthead, hud, sheet, terminal), stage (flat, front-page, cabinet, drawing, terminal, panel), rail left/top.
**Depends on:** Steps 2, 4.
**Verify:** headless render of the Library and one dialog per tier-A theme and Reduced; `XamlConsistencyLintTests`.

### Step 7: Cover framing, grid density, icon weight, caps and tracking
**Files:** cover card templates (`Views/PosterTile.axaml`, Library tiles), `Controls/ThemedIcon.cs`, `Styles/Typography.axaml`, `Controls/VirtualizingWrapPanel*` column hints.
**What:** `cover` presets (bare, mat, neon, dashed-marks, outline-shadow), `artFilter`, column counts bounded by the user's Density, stroke weight, caps/tracking.
**Depends on:** Step 6.
**Verify:** `DensityPresetTests` (Slow class: run once at phase end), render per tier-A theme; contrast tests.

### Step 8: Motion character and ambient layer
**Files:** `Controls/MotionTokens.cs`, `Theming/Motion/*`, new `Controls/AmbientLayer.cs` (static textures; replaces `AtmosphereBackdrop` usage where needed), `Styles/Controls.axaml` motion sets.
**What:** spring, linear, stepped, slam, draw character sets (no overshoot easings: damped settle only); one static ambient layer per theme; Reduced and high-contrast switch them off.
**Depends on:** Steps 2, 6.
**Verify:** `Tests/Theming/Motion/*`, lint (`NoOvershootEasings`, `TransitionTokensOnly`, `LayoutTransitionsJustified`), reduced-motion renders.

## Phase 4: Overlay family (spec: overlays design)

### Step 9: Menus, tooltips, dialog presets, confirm
**Files:** `Styles/Menu.axaml` (danger via tokens), `Styles/Controls.axaml` (`menuKeys` slot), `Styles/Overlays.axaml` (tooltip template), `Controls/ContextMenuHost.cs`, `ContextMenus/ContextMenuEntry.cs` (`ActionId`), new `Controls/Hint.cs`, `Views/ConfirmDialogView.axaml`.
**What:** one menu family with live shortcut hints from `IInputService`, tooltip name + keycap (600 ms), safe-default confirm with danger token.
**Depends on:** Steps 2, 6.
**Verify:** tests that hint text follows a remap; `ContextMenuHostTests`; lint (`ThemeHardcodedColorLintTests` baseline must go down); render.

### Step 10: Shortcut sheet (`?`)
**Files:** new `Views/ShortcutSheetOverlay.axaml` + `.axaml.cs`, `Services/Input/InputActions.cs` (new `OpenShortcutSheet`), `MainWindow.axaml` (host).
**What:** read-only sheet for the focused scope. **Depends on:** Step 9. **Verify:** `RealWindowKeyboardTests`, sheet content equals keymap after remap.

### Step 11: Shared command box (the merge)
**Files:** new `Views/CommandBoxOverlay.axaml(.cs)` and `ViewModels/CommandBoxViewModel.cs`, new `ICommandSource`, `Services/Input/InputActions.cs` (`OpenCommandBox`), per-screen sources replacing `LibraryCommandBox`, `HomeCommandBox`, `InsightsCommandBox`, Continuity, Cast and the reader palette contents; remove `Views/QuickOpenOverlay.axaml`.
**What:** one Ctrl+K box on every screen, Ctrl+P alias, cover preview, groups. **Depends on:** Steps 9, 10 and the Gate 0 agreement with each screen session.
**Verify:** command source and ranking tests; keyboard test of Ctrl+K on every screen in the real `MainWindow`; Quick Open parity (everything it found still found).

## Phase 5: Activity Center (spec: activity center design)

### Step 12: Chip, peek, drawer, toasts, quiet mode
**Files:** `Views/StatusBar.axaml`, `Views/ActivityDrawerView.axaml`, `Views/ActivityTemplates.axaml`, `Views/PbToastView.axaml`, `Controls/ToastPresenter.cs`, `Models/ToastRequest.cs`, `ViewModels/StatusBarViewModel.cs`, `ViewModels/ActivityCenterViewModel.cs`, `Services/ActivityService*.cs` (`CoverKey`), new `Services/ToastQuietGate.cs`, Preferences General (setting `HoldToastsWhileReading`).
**What:** ring on the chip, cover thumbs on job rows, toast hover pause and "+N more", quiet mode in readers (errors exempt, flush on leave).
**Depends on:** Steps 2, 9.
**Verify:** view model tests (ring state, quiet gate bypass and flush order, overflow count, fake-clock pause); render; lint.

## Phase 6: First impressions (spec: first impressions design)

### Step 13: Startup cache and splash
**Files:** `Services/ThemeService*.cs` (write `startup-theme.json`), `App.axaml.cs` (read before splash), `Views/SplashWindow.axaml(.cs)`, `ViewModels/SplashViewModel.cs`, new splash effect controls (rising dots stays; ticker/halftone, stars/scanlines/grid floor, compass, letter rain reusing `MatrixRainOverlay`, speed lines).
**What:** splash in the real arrangement with the per-theme effect; Reduced or `GetSplashAmbientMotion` off = one static frame.
**Depends on:** Steps 1, 2.
**Verify:** cache round-trip and corrupt-file fallback tests; headless render per theme; user confirms on screen (startup timing cannot be proven headless).

### Step 14: Welcome, tour, What's New, Update, crash, recovery
**Files:** `Views/WelcomeOverlay.axaml`, `Views/WelcomeTourOverlay.axaml`, `Views/WhatsNewOverlay.axaml`, `Views/ChangelogEntryView.axaml`, `Views/UpdateAvailableOverlay.axaml`, `Views/CrashReportWindow.axaml`, `Views/DatabaseRecoveryWindow.axaml`, update service progress events.
**What:** theme look row on Welcome; tour anchored to controls (1024×640 safe); What's New grouped Added/Improved/Fixed; Update shows first bullets and inline progress; crash and recovery in a fixed brand palette.
**Depends on:** Steps 9, 13.
**Verify:** changelog grouping parser tests; render each window without theme resources loaded; tour at 1024×640.

## Phase 7: Editor overlays (spec: editor overlays design)

### Step 15: Ten editor overlays
**Files:** `Views/CoverPickerView`, `PasteDataOverlay`, `MergeSeriesOverlay`, `MetronSeriesOverlay`, `QuickRateOverlay`, `WorkspaceNameOverlay`, `ListOptionsOverlay`, `EditLayoutsOverlay`, `DetailListOptionsOverlay`, `GoalEditorOverlay` (each `.axaml` + `.axaml.cs`), their view models for summaries, `Styles/Controls.axaml` (star rating, check row if missing).
**What:** layout and clarity changes only; wording and behaviour stay.
**Depends on:** Step 9. Independent of Steps 12-14, so it can run in parallel once the build lock allows.
**Verify:** view model tests (merge summary, paste-field count, goal summary); render per overlay; lint (`DialogsUseDialogCard`).

### Step 15b: Scraper and organizer windows (revised 2026-12-13; spec: `2026-12-13-scrape-windows-design.md`, correction at its top)
**Files (first, from the user's screenshot of the match screen, see the spec's "On-screen look" section):** `Scraper/ComicVineMatchReviewDialogView.axaml(.cs)` (pin the footer, table row takes remaining height so it fits 1366x768, header cell widths, one exit), `Views/MainWindow.axaml` and `ViewModels/NativePluginModalHostViewModel.cs` (Footer slot; shared with plugin modals). Then, once the user has seen the remaining windows, Afterwards, only the frame/preset wiring in the host (`Scraper/ScrapeCoordinator.cs` modal host, `Controls/DialogCard.cs` presets) and whatever fixes the on-screen look finds in the eleven views in `Scraper/`.
**What:** no layout redesign (the 2026-12-03 scraper redesign is already built and committed, never seen). Apply theme dialog presets and the shared overlay family; leave match and score rules untouched.
**Depends on:** Step 9 and the user's on-screen look at the windows.
**Verify:** render each window in default, Daylight, a tier-A theme and Reduced; the 2026-12-03 spec's own tests keep passing; lint.

### Step 15c: Organizer windows (free redesign; spec: `2026-12-13-organizer-windows-design.md`)
**Files:** `Scraper/ProfileManagerView.axaml(.cs)` + view model, `OrganizePreviewDialogView`, `FileConflictDialogView`, `ProfileSelectDialogView` (+ view models), a new result view, `Scraper/OrganizeCoordinator.cs` (coordinate: uncommitted one-line diff).
**What:** three-tab profile manager with live template tree, destination-tree preview, conflict comparison cards, profile cards, result with Undo. Behaviour and template syntax untouched.
**Depends on:** Step 9; first ask the user for screenshots of the current organizer windows (never seen); check `<number2>` and `<count2>` against ComicRack CE.
**Verify:** view model tests (preview, grouped plan, conflict hint), render per window in default, Daylight, a tier-A theme and Reduced; lint; the user looks.

## Phase 8: Rings, empty, loading (spec: rings design)

### Step 16: Rings and progress
**Files:** `Controls/FocusRingAdorner.cs`, `Controls/ProgressRing.cs`, `Controls/ProgressArcRing.cs`, selected-cover ring, `Styles/Controls.axaml` (`progressBar` family), `Theming/ThemeVocabulary.cs` (`progress.fill` derived from `badge.background`).
**What:** theme ring styles (never removable, 3:1 floor); one `PbProgress` token everywhere. **Depends on:** Step 2.
**Verify:** `FocusRingRenderTests`, `ThemeBuiltInContrastTests`, resolver clamp tests; render per ring state.

### Step 17: EmptyState and Skeleton, rolled out screen by screen
**Files:** new `Controls/EmptyState.cs`, `Controls/EmptyIllustration.cs` (new kinds), `Styles/Primitives.axaml` (`skeletonCover`, `skeletonLine`), then each view with an ad-hoc empty text (about 45) and each loading spinner.
**What:** replace per screen, after that screen's own session has finished building; shimmer only when `MotionPolicy.AllowsContinuous()`.
**Depends on:** Steps 2, 16 and per-screen availability.
**Verify:** wording tests per condition; render; lint.

## Phase 9: Tray and installer (spec: tray and installer design)

### Step 18: Tray menu, notifier, setting
**Files:** `Services/TrayIconService.cs`, `Views/MainWindow.axaml.cs` (tray wiring), new `Services/WindowsNotifier.cs`, `Services/ActivityService*.cs` (pause/resume), `Views/Preferences/GeneralSection.axaml`, `AppSettings` + migration (`NotifyWhenInTray`), icon resource with alert dot.
**What:** status line, continue reading, scan now, pause, exit; notifications for finished or failed jobs while hidden. **Depends on:** Step 12 (activity source).
**Verify:** menu builder and notifier gating tests, migration test (never the user's database); tray and toast need the real app on screen.

### Step 19: Installer assets and wording
**Files:** `installer/Assets/WizardImage.png`, `installer/Assets/WizardSmallImage.png`, `installer/Installer.iss` (`[Messages]` only).
**What:** refreshed images and tidied wording; tasks and defaults unchanged. **Depends on:** none.
**Verify:** not built: **no installer build unless the user asks** (standing rule). Compile with `ISCC` only on request.

## Phase 10: Roster and wrap-up

### Step 20: Write `personality` for the 22 families
**Files:** `Assets/Skins/*/theme.json` (tier A first: Newsprint, Arcade, Blueprint, Matrix, Screentone, Kraft; then tier B; tier C only where needed), `tools/themes/build_roster_2026_11.py` if it still generates them, `Goldens/theme-resources/*.json` (regenerate one family at a time), `Views/Preferences/ThemeGalleryTile.axaml` (preview shows presets).
**Depends on:** Steps 6-8, 13, 16.
**Verify:** `ThemeV2BuiltInTests`, `ThemeBuiltInContrastTests`, golden diffs reviewed per family; render the Library and one dialog per tier-A theme; the user looks at each.

### Step 21: Sweep, docs, hand-over
**Files:** `docs/paperbunkr-todo.md` (status per phase), `CHANGELOG.md`, parity tables in each spec (mark each row built and rendered / built only), `docs/themes/` authoring guide.
**What:** `Speed!=Slow` once, then `Speed=Slow` once; the lint set; a final list of every difference from the approved mocks; the on-screen checklist for the user (title bar, splash timing, tray, notifications, focus ring in each theme).
**Depends on:** all.
**Verify:** nothing is called verified that was only built.

## Order and parallelism

Strict: 1 → 2 → {3, 4 → 5}; 6 → 7, 8; 9 → 10 → 11; 12; 13 → 14; 16 → 17; 20 last. Independent once the build lock is free: Step 15, Step 19, Step 18 (after 12). Per the lock rule, only one session builds at a time; sessions may run read-only work (writing tests, assets) in parallel. Step 17 and Step 11 depend on the other screen sessions finishing their own Longbox builds.

## Risks and open items

- Shared files are being edited by other sessions now (see rules); the first real action is Gate 0.
- Several specs rely on APIs not yet checked in Avalonia (title bar client area chrome, Windows toast from Avalonia, per-theme `FocusAdorner`): each step's first task is a 30-minute spike with `avalonia-docs`; if a spike fails the step is re-planned, not forced.
- Matrix, Screentone, Kraft and Tier B themes were only mocked as stand-ins; their personalities need the user's eyes (Step 20).
- The tour, recovery window, and several themed overlays were not looked at in the mock renders; treat them as unreviewed.
- Colour change: progress becomes gold everywhere (Step 16) — the user approved, but it is the most visible side effect.
