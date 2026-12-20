# Quick reader: implementation plan

Implements: [2026-12-20-quick-reader-design.md](2026-12-20-quick-reader-design.md)

Paths are under `src/Paperbunkr.App` unless noted. Four stages, one pull request each. No code comments. Run targeted test
classes, never the full App suite, and check that no `dotnet` process is already building.

## Findings that settle the spec's open items

- **Write-back.** Saving progress writes nothing into the comic file. The reader only queues a write after a rating. In
  reader mode that delegate sets `Issue.EmbeddedDirty`, which `EmbeddedSyncActions.ResumeOwedWrites` already picks up on the
  next full start.
- **Tracker sync.** `TrackerAutoSyncService` needs only an `ActivityService` and an `IToastHost`, so reader mode builds its
  own with a silent toast host and waits up to 3 s for a push in flight before exiting.
- **Settings and theme.** `ThemeService.ApplyPersistedSettings` and `GetOrCreateAppSettings` write, and can create a
  database. Reader mode needs a path that takes an already-read `AppSettings`.
- **Sentinel.** The instance check must run before `BootstrapSentinel.Evaluate`, or a forwarding process leaves a sentinel
  that puts the next launch in safe mode.

## Stage 1: reader store (no visible change)

### 1.1 Baseline
**What:** Run the reader test classes and record the results: `ReaderScreenViewModelTests`, `ReaderLongboxTests`,
`ReaderNotesAndClipsTests`, `ReaderImageQualityTests`, `ReaderInfoPanelTests`, `ReaderPinTests`, `ReaderProfileTests`,
`ReaderScreenKeyTests`, `ReaderScreenPanelTests`, `ReaderChromeTests`, `ReaderComfortTests`, `TrackerAutoSyncWiringTests`,
`RemoteLibraryUiIntegrationTests`.
**Verify:** Same results after every later step.

### 1.2 Interface and library store
**Files:** `Services/Reader/Store/IReaderStore.cs`, `LibraryReaderStore.cs`, `ReaderBook.cs`, `ReaderFeatures.cs` (new)
**What:** The store is injected into `ReaderScreenViewModel` through an optional constructor argument that defaults to
`LibraryReaderStore`, so existing tests and `MainViewModel` need no change.

| Group | Members |
|---|---|
| Books | `Open(issueId, listId, eventId, queue)` returning a `ReaderBook` snapshot, `FirstBook()`, `MarkOpened`, `SetPageCount` |
| Rows | `FindIssue`, `FindSeries`, `UpdateIssue(id, Action<Issue>)`, `UpdateSeries(id, Action<Series>)`, `Settings`, `UpdateSettings(Action<AppSettings>)` |
| Order | `ResolveContext`, `ResolveNeighbour`, `NextInOrder`, `CoverFor(issue)` |
| Pages | `SetPageOverride`, `SetCropMode`, `ReportPage`, `UndoPageReport` |
| Annotations | add, rename and delete bookmark; save and delete note; add, caption and delete clip |
| Profiles | `ResolveProfile(series, settings, sessionId)` |

`ReaderBook` holds the issue, series, settings, profile, order context, genres, tags, bookmarks, notes, clips, page and
crop overrides. `ReaderFeatures` is a flags value; the library store reports all of them.
**Depends on:** 1.1

### 1.3 Move loading
**Files:** `ViewModels/ReaderScreenViewModel.cs`, `.Info.cs`, `.Longbox.cs`, `.Notes.cs`, `.Clips.cs`, `.ImageQuality.cs`
**What:** `LoadIssue`, `EnsureIssueLoaded` and `Load` take a `ReaderBook`. `RefreshContextStrip`, `RefreshInfoPanel`,
`RefreshNextInOrder`, `LoadNotes`, `LoadClips` and `LoadCropOverrides` take values from it in place of a context.
**Depends on:** 1.2

### 1.4 Move writes and navigation
**Files:** all `ViewModels/ReaderScreenViewModel*.cs`
**What:** Replace every remaining `PaperbunkrDb.CreateContext`, including the static `ResolveStagingTarget` and
`TryPromotePageToIssueCover` and the position writer. Cover cache reads go through `CoverFor`.
**Depends on:** 1.3
**Verify:** 1.1 classes pass. A search for `PaperbunkrDb` in `ReaderScreenViewModel*` finds nothing.

## Stage 2: reader mode

### 2.1 Recent files
**Files:** `Services/Reader/RecentReaderFiles.cs` (new)
**What:** `reader-recent.json` under `AppDataPaths`; entries keyed by full path (case-insensitive) and size; newest 100;
written through a temp file and a move; unreadable means empty.
**Verify:** new `RecentReaderFilesTests`: round trip, cap, corrupt file, changed size.

### 2.2 Library lookup
**Files:** `Services/Reader/LibraryLookup.cs` (new)
**What:** Open with `Mode=ReadOnly`, only if the file exists, with a 500 ms busy timeout. Compare
`__EFMigrationsHistory` with `GetMigrations()`. Match the path case-insensitively, as `SamePathEntryMerger` does.
Return one of the spec's four outcomes with the saved page, direction and `AppSettings`. Never run `PaperbunkrDb`'s
pragmas. Log the elapsed time. If EF model start-up costs more than 300 ms, read with `Microsoft.Data.Sqlite` directly.
**Verify:** new `LibraryLookupTests`, one per outcome, plus case-different path, and no file created when none exists.

### 2.3 File store
**Files:** `Services/Reader/Store/FileReaderStore.cs` (new)
**What:** Books are the supported comic files in the folder, in natural name order, with negative ids. Issue and series
come from the file name and embedded ComicInfo (title, number, series, manga direction), matching what the import path
shows today. Position, direction, fit and layout go to the recent files. Settings changes last for the session.
`CoverFor` returns a decoded first page held in memory, never the thumbnail cache. `ReaderFeatures` reports only paging,
zoom, layout, direction and file navigation.
**Depends on:** 1.4, 2.1
**Verify:** new `FileReaderStoreTests` with a database path that does not exist: open, turn, resume, next and previous,
and the path still does not exist.

### 2.4 Hide unsupported features
**Files:** `ViewModels/ReaderScreenViewModel*.cs`, `Views/ReaderScreen.axaml`, `Views/ReaderScreen.axaml.cs`,
`ContextMenus` builder for reader pages
**What:** One bindable flag per hidden feature; commands and input handlers for them decline. The end card shows the next
file. Load the `paperbunkr-design-language` and `avalonia` skills first.
**Depends on:** 2.3
**Verify:** new `ReaderFeatureVisibilityTests` in a real headless window; `ReaderPageContextMenuBuilderTests`.

### 2.5 Startup branch
**Files:** `Program.cs`, `App.axaml.cs`, `Services/StartupMode.cs` (new), `Views/QuickReaderWindow.axaml` and `.cs` (new,
added together), `ViewModels/QuickReaderViewModel.cs` (new), `Services/ThemeService.Engine.cs`
**What:**
- `StartupMode.Parse(args)`: reader mode for one existing path whose extension is in `ComicAssociationExtensions` except
  `.pdf`; otherwise full.
- Split `ApplyPersistedSettings` so an `ApplySettings(AppSettings)` half writes nothing.
- Reader branch in `OnFrameworkInitializationCompleted`: `BootstrapSentinel.Clear`, lookup, input service (keymap and
  gamepad, no legacy key import), theme, window. `InputHost` and `AppGamepadHost` attach to the window.
- Library outcome gives `LibraryReaderStore` with `ReadingEventRecorder`, tracker sync and the dirty-marking delegate.
- Window close flushes the position and ends the reading session. Back closes; Esc leaves full screen first.
- `[t+Nms]` milestones for lookup, window and first page.
**Depends on:** 2.2, 2.4
**Verify:** new `StartupModeTests` and `QuickReaderWindowTests` (keyboard, Esc twice, no database created). Then launch a
build against a throwaway `PAPERBUNKR_DATA_DIR` (`verify-paperbunkr` skill) and time it.

## Stage 3: one instance

### 3.1 Gate and pipe
**Files:** `Services/SingleInstance.cs` (new), `Program.cs`
**What:** Mutex and named pipe named from user and database path hash. The check sits after the registration arguments and
before the sentinel. A second process sends its arguments as JSON with absolute paths, allows the owner to take the
foreground, and exits; with no reply in 2 s it starts normally.
**Verify:** new `SingleInstanceTests` with unique names: send, receive, timeout, different database path.

### 3.2 Dispatch
**Files:** `App.axaml.cs`, `ViewModels/MainViewModel.cs`, `ViewModels/QuickReaderViewModel.cs`
**What:** Route a received message by the spec's table and bring the window forward, restoring from the tray. Until stage
4, a quick reader that would have to become the full app starts it as a new process after releasing the lock.
`MainViewModel.OpenFilePath` stops importing comic archives not in the library and reads them with `FileReaderStore`.
Queue messages that arrive before startup finishes.
**Depends on:** 2.5, 3.1
**Verify:** new `InstanceDispatchTests`, one per table row.

### 3.3 Restart paths
**Files:** every caller that launches the app again (search for `Process.Start` with the app's own path, and the updater)
**What:** Release the lock before starting the new process.
**Verify:** restart from Preferences on a real build opens exactly one window.

## Stage 4: open and add to library

### 4.1 Reusable full startup
**Files:** `App.axaml.cs`
**What:** Split `RunStartupSequenceAsync` into services initialisation and window construction, taking a progress
reporter, so it can run with either the splash or an in-window progress strip. Skip what reader mode already did (input
service, theme).
**Verify:** normal launch unchanged: `MainViewModelTests` once, and one real launch.

### 4.2 Upgrade
**Files:** `ViewModels/QuickReaderViewModel.cs`, `Views/QuickReaderWindow.axaml`, `Services/Reader/QuickReaderUpgrade.cs` (new)
**What:** "Open in library" or "Add to library" runs 4.1, imports the file if it is new, carries page and direction,
removes the recent entry, gives `MainWindow` the quick window's bounds and state, opens the reader and closes the quick
window. A failure keeps the quick window, shows the error and imports nothing. Replace 3.2's new-process fallback with
this.
**Depends on:** 3.2, 4.1
**Verify:** new `QuickReaderUpgradeTests` (both buttons, failure); manual run for placement and full screen.

## Finish

Update `docs/paperbunkr-todo.md` and `CHANGELOG.md`, build into `bin`, and compare a real installed launch with the 12 s
baseline against the 3.5 s target. Scan each diff for comments before its pull request.

## Risks

- 1.3 is the hardest step: `Load` saves the open count part way through and reads related rows lazily. Keep the order of
  writes as it is.
- A lazy navigation property on a snapshot entity will be empty after its context closes. Load everything `Load` reads.
- The clips and page-report services create files as well as rows. They stay library-only.
