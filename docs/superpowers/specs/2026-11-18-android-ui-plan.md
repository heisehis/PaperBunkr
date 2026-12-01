# Android UI — Implementation Plan
*Implements: docs/superpowers/specs/2026-11-18-android-ui-design.md (approved 2026-11-18)*

Builds on the Android reader foundation (`src/Paperbunkr.Mobile*`, evidence `docs/android/foundation-evidence.md`).
Read the design doc in full first; this plan does not repeat its reasoning. Five slices (design §2), each ending with a
phone pass, a TalkBack pass and an evidence-log entry. Do the slices in order; steps inside a slice are ordered only
where a **Depends on** says so.

---

## 0. Before you start

Everything in the foundation plan's §0 still applies (`docs/superpowers/specs/2026-11-17-android-reader-foundation-plan.md`):
CE parity checks, the Avalonia subskills read off disk (`CLAUDE.md`), `paperbunkr-design-language`, the input rule, never
touching the desktop DB, no commits unless asked, no new worktrees, one `dotnet build`/`test` at a time, targeted tests
only, `dotnet build-server shutdown` after building, nothing on D:. In addition:

- **The phone.** The user's Galaxy S20 FE (Android 13) over USB; the cable drops. Follow the memory rule
  `feedback_phone_adb_screenshots`: re-check `adb devices` before anything that touches the phone; screenshot only after
  checking in the same script that `com.paperbunkr.mobile/` has focus, crop the status bar, view, delete; read and restore
  any setting you change; **ask before driving the phone's UI** (taps, key events) — the user does picker taps. Prefer
  logcat (`[Paperbunkr]` lines) over screenshots. Build Debug installs with `-p:EmbedAssembliesIntoApk=true`.
- **Existing data on the phone.** The user's real library lives in `catalog.json` on the device. Slice 1's import must
  not lose it: test the import on a copy first (pull with `adb exec-out run-as com.paperbunkr.mobile cat files/catalog.json`).
- **Evidence.** Create `docs/android/ui-evidence.md` and append per step: commands, pass counts, CE checks, deviations,
  measurements, and what was not verified.
- **Test commands** (the Mobile suites are small; run the class you touched while iterating, the whole suite at step end):
  ```bash
  dotnet test src/Paperbunkr.Mobile.Core.Tests --filter "FullyQualifiedName~<Class>"
  dotnet test src/Paperbunkr.Mobile.Tests --filter "FullyQualifiedName~<Class>"
  dotnet build src/Paperbunkr.Mobile.Android -c Debug -f net10.0-android -p:EmbedAssembliesIntoApk=true
  ```
- **Linked desktop code** goes in as `<Compile Include="..." Link="Shared\..."/>` like `ExtendedStringComparer` in
  `src/Paperbunkr.Mobile.Core/Paperbunkr.Mobile.Core.csproj`, with shims in `Shared/` and a differential test against the
  desktop assembly under `extern alias Desktop` (the pattern in `src/Paperbunkr.Mobile.Core.Tests/Differential/`). Copied
  code carries a comment naming its source file and line.

---

## Slice 1 — Foundation v2

### Step 1.1: SQLite store and schema
**Files:** `src/Paperbunkr.Mobile.Core/Paperbunkr.Mobile.Core.csproj` (add `Microsoft.Data.Sqlite` +
`SQLitePCLRaw.bundle_e_sqlite3`; survey current stable versions first and record why that version), new
`src/Paperbunkr.Mobile.Core/Data/Database.cs` (open, WAL, `PRAGMA user_version`, migration runner),
`Data/Migrations.cs` (v1 schema: `Comics`, `Series`, `Folders`, `Lists`, `ListItems`, `ReadingEvents`, `Settings`, as in
design §6), `Data/ComicRepository.cs`, `Data/SettingsRepository.cs`; tests `src/Paperbunkr.Mobile.Core.Tests/Data/*`.
**What:** hand-written SQL, parameterised, no EF. `Comics` holds every current `CatalogEntry` field (see
`Library/CatalogEntry.cs`: Id, Source ref/name/size/modified, Fingerprint, PageCount, Manga, Series, Number, Title,
Progress current/last, DirectionOverride, Inaccessible reason/since, AddedTime) plus SeriesId, FolderId, Volume, Year,
Publisher, Format, FitOverride, LastReadTime. A database that fails to open or reports a newer `user_version` is renamed
`library.corrupt-<timestamp>.db` and reported (design §7), never overwritten. The project stays `IsTrimmable`/
`IsAotCompatible`; check the trim warnings.
**Depends on:** none.
**Verify:** tests for each migration from empty, round-trip of every column, a newer-version file being preserved, a
corrupt file being preserved. Record the arm64 APK size before and after the package (Release, `unzip -l` for
`libe_sqlite3.so`).

### Step 1.2: Move `LibraryService` onto the store and import `catalog.json`
**Files:** `src/Paperbunkr.Mobile.Core/Library/LibraryService.cs` (edit: replace `CatalogStore`/`Catalog` with the
repositories; keep every public method and result type), new `Data/CatalogJsonImporter.cs`, keep `CatalogStore.cs` only as
the importer's reader; tests `Library/LibraryServiceTests.cs` (re-point at the DB; all 538 lines of existing cases must
still pass), `Data/CatalogJsonImporterTests.cs`.
**What:** first launch with a `catalog.json` and no database: import in one transaction, then rename the file
`catalog.v1.imported.json`. Failure: report, keep the file, retry next launch. `LastUsedDirection` moves to `Settings`.
`ReconcileGrantsAsync` keeps working off the DB.
**Depends on:** 1.1.
**Verify:** the existing `LibraryServiceTests` unchanged in intent and passing; importer tests with a v1 file written by the
foundation's own `CatalogStore`, a corrupt file, and a crash mid-import (no half state). On the phone: install over the
existing build, confirm logcat reports the import count equal to the user's entries and that progress is unchanged.

### Step 1.3: Palettes, theme switching, icons
**Files:** `src/Paperbunkr.Mobile/Styles/MobileTokens.axaml` (split into `ThemeDictionaries` Dark/Light; light values
from `src/Paperbunkr.App/Assets/Skins/daylight/theme.json`, danger and cover-scrim light values from the desktop if
defined, else derived and recorded), `Services/ThemeService.cs` (System/Light/Dark from `Settings`, sets
`RequestedThemeVariant`), `App.axaml`, and current views using the icon package; tests `Paperbunkr.Mobile.Tests/MobileTokenLintTests.cs` (extend:
both variants define every key; no hex outside tokens; only `pbText*` classes set type; no text glyph icons; icon-only
buttons have `AutomationProperties.Name`).
**Icons:** use `FluentIcons.Avalonia` and `FluentIcons.Avalonia.Fluent` 2.1.337 (the desktop's pinned version, MIT);
the arm64 Release comparison is recorded in `docs/android/ui-evidence.md`. Do not add copied icon paths.
**What:** type tokens stay the desktop values (10/11/12/13/15/18/22). Check on the phone whether Avalonia applies
Android's font scale; if not, scale the type tokens by `Configuration.FontScale` from the Android head at start and on
configuration change.
**Depends on:** none (parallel with 1.1/1.2).
**Verify:** lint tests; a headless render of LibraryView in both variants (write PNGs under the scratchpad, look at them);
on the phone, switch the system theme and see the app follow; largest system font size doesn't clip the library.

### Step 1.4: Shared control families
**Files:** `src/Paperbunkr.Mobile/Styles/MobileControls.axaml` (edit): primary/secondary/ghost/danger buttons, icon button,
filter chip, card, tab bar item, bottom sheet, confirm card, list row, cover tile — desktop-sized visuals (28 dp controls,
40 dp primary) with a 48 dp hit area (`MinHeight`/`MinWidth` on the hit-tested element, transparent padding), desktop
radii via `DynamicResource`, motion tokens per role; new `Controls/BottomSheet.cs` (+ template), `Controls/ConfirmCard.cs`;
tests `Paperbunkr.Mobile.Tests/ControlFamilyTests.cs` (every family's hit area ≥ 48 dp; reduced motion zeroes movement).
**What:** read `avalonia-pro-max/components`, `motion`, `accessibility` first. Sheets and confirm cards trap focus while open,
close on Android back through the navigation service (not their own key handler), and defer their close one dispatcher tick
when closed from a button inside them (`CLAUDE.md` detach rule).
**Depends on:** 1.3.
**Verify:** tests; review-checklist pass; a phone look at a sheet and a confirm card.

### Step 1.5: Tab shell and navigation
**Files:** `src/Paperbunkr.Mobile/Services/INavigationService.cs` (edit: per-tab stacks, `SelectTab`, re-tap behaviour,
modal layer for the reader/sheets/confirm cards, back order: open sheet → active search/selection → tab stack → leave app),
`ViewModels/MainViewModel.cs` (tabs, visibility rules), `Views/MainView.axaml(.cs)` (tab bar from the family, hidden in the
reader and on Welcome, safe-area insets kept), new `ViewModels/WelcomeViewModel.cs` + `Views/WelcomeView.axaml(.cs)`,
`App.axaml.cs` (root selection: Welcome when the library is empty and never added to, else Home/Library);
tests `Paperbunkr.Mobile.Tests/ShellTests.cs` (extend).
**What:** tabs present in slice 1: Library only plus Settings gear (Home arrives in slice 3, Lists in 4, Insights in 5;
with one tab, hide the bar). `IBackHandler` lets a page claim back (search, selection) without a key handler.
**Remember the build gotcha:** each new `.axaml` lands with its code-behind.
**Depends on:** 1.4.
**Verify:** headless tests: tab switch keeps each stack; re-tap scrolls then pops to root; back order above; reader hides the
bar. Phone: back gesture walks the stacks and leaves the app from the root.

### Step 1.6: Settings screen
**Files:** new `ViewModels/SettingsViewModel.cs`, `Views/SettingsView.axaml(.cs)`; tests `SettingsViewModelTests.cs`.
**What:** Appearance (theme), Reader (default direction, default fit, page-turn animation None/Slide/Crossfade, keep screen
on), Library (folders section appears in slice 2), Storage (thumbnail cache size, clear thumbnails), About (version from the
assembly, licences: list the third-party notices Mobile actually ships — SQLite, Avalonia, CommunityToolkit, Fluent icons).
**Depends on:** 1.2, 1.5.
**Verify:** headless tests that each setting persists and takes effect; phone pass; TalkBack pass for slice 1 screens.

---

## Slice 2 — Library

### Step 2.1: Series rule (linked desktop code)
**Files:** `Paperbunkr.Mobile.Core.csproj` (link `src/Paperbunkr.Data/Metadata/TitleNormalizer.cs` and
`src/Paperbunkr.Engine/ComicNameInfo.cs`), `Shared/` shims for `ComicNameInfo`'s `EngineConfiguration.Default.OfValues` /
`.LegacyFilenameParser` (pin them to the desktop defaults and say so) and `StringUtility.TrimStrings/ToListString/IsNumber`
(copied verbatim), new `Library/SeriesRule.cs` (key = ComicInfo Series ?? filename series; exact case-insensitive match,
then `TitleNormalizer.NamesMatch`; TPB folding copied from `LibraryFolderScanner.StripCollectionWording`/`IsTradePaperback`,
`src/Paperbunkr.App/Services/LibraryFolderScanner.cs:1019-1048`); tests `Library/SeriesRuleTests.cs`,
`Differential/SeriesRuleDifferentialTests.cs` (same file names and ComicInfo values through the desktop
`ComicNameInfo.FromFilePath` + `TitleNormalizer`).
**What:** volume shown, never part of the key (CE `ComicBookGroupSeries.cs:9`). Log the mismatch-proposal deviation.
**Depends on:** slice 1.
**Verify:** tests, including names with articles, punctuation, "Vol. 2", "(2019)", TPBs, and no-ComicInfo files.

### Step 2.2: Issue order and "finished"
**Files:** new `Library/IssueNumberOrder.cs` (copy the desktop `SortKey`/`EffectiveNumber` logic from
`src/Paperbunkr.Data/Metadata/IssueMetadataExtensions.cs`, which is entity-bound), `Library/ReadState.cs`
(`ReadPercentage` = CE formula `(LastPageRead+1)*100/PageCount` clamped 1..100, 0 when nothing read; finished at ≥ 95, the
desktop's `ReadThresholdPercent`; MarkRead/MarkUnread per CE `MarkAsRead`/`MarkAsNotRead`); tests + differential tests.
**Depends on:** none in this slice.
**Verify:** tests; differential order on numbers like `1, 1.5, 1A, 10, ½, -1, Annual 1`.

### Step 2.3: Library folders and scanning
**Files:** `src/Paperbunkr.Mobile/Services/IPlatformStorage.cs` (add `PickFolderAsync`, folder grants, a recursive
`EnumerateAsync(folderRef)` yielding `IComicSource` + relative path), `src/Paperbunkr.Mobile.Android/Storage/AndroidPlatformStorage.cs`
(implement on Avalonia folder bookmarks), new `src/Paperbunkr.Mobile.Core/Library/FolderScanner.cs` (incremental: skip
unchanged ref+size+modified; fingerprint + ComicInfo for new/changed; identity rules from `LibraryService`; missing marked,
never deleted; cancellable; progress events), `Data/FolderRepository.cs`; tests with a fake folder tree.
**What:** **first** verify on the phone that a folder bookmark survives force-stop and reboot; if not, implement
`ACTION_OPEN_DOCUMENT_TREE` + `TakePersistableUriPermission` + `DocumentsContract` children queries in the Android head
behind the same interface. Then time a 5,000-file folder (generate small CBZs with a script in the scratchpad, push to a
test folder the user approves); if the Avalonia walk is too slow, switch to the `DocumentsContract` query path.
**Depends on:** 2.1, 2.2.
**Verify:** scanner tests (new, changed, unchanged, moved within the folder, deleted, duplicate of a single-file entry,
cancellation, folder access lost → folder marked, comics kept); phone timings recorded.

### Step 2.4: Library screen
**Files:** `ViewModels/LibraryViewModel.cs`, `ViewModels/ComicTileViewModel.cs`, new `ViewModels/SeriesTileViewModel.cs`,
`Views/LibraryView.axaml(.cs)` (rebuild: header with search/sort/add, chips Series / All issues / Unread / In progress,
virtualised grid, pull to refresh, missing-file scrim kept), `Data/ComicRepository.cs` (queries for both views with filter,
sort and search), tests `LibraryViewModelTests.cs` (extend).
**What:** sort per view remembered in `Settings`; search clears on back via `IBackHandler`. All list mutations triggered from
a row defer one tick.
**Depends on:** 2.3.
**Verify:** headless tests (filters × views, sort persistence, search, empty state, scrolling 5,000 rows without
materialising them all); phone: scroll smoothness with the 5,000-file folder, logged.

### Step 2.5: Series page, issue sheet, multi-select
**Files:** new `ViewModels/SeriesViewModel.cs`, `Views/SeriesView.axaml(.cs)`, `ViewModels/IssueSheetViewModel.cs`,
`Views/IssueSheet.axaml(.cs)`, `ViewModels/SelectionViewModel.cs` (selection bar replaces the tab bar); tests.
**What:** design §5 exactly: Continue #n / Read again, issue order from 2.2, Mark series read/unread, sheet actions, Remove
behind a confirm card, Add to list hidden until slice 4.
**Depends on:** 2.4.
**Verify:** headless tests; phone pass; TalkBack pass for slice 2.

---

## Slice 3 — Home and Reader v2

### Step 3.1: Reader bar, fit modes, system bars, keep-awake
**Files:** `ViewModels/ReaderViewModel.cs`, `Views/ReaderView.axaml(.cs)`, `Controls/PageView.cs` (fit modes Fit page /
Fit width / Original — check CE `Display/ImageFitMode.cs` semantics for Fit/FitWidth/Original and match them),
`Controls/PageGestureModel.cs`, new `Services/IReaderWindow.cs` (immersive + keep-screen-on), Android implementation in
`src/Paperbunkr.Mobile.Android/` (`WindowInsetsControllerCompat`, `FLAG_KEEP_SCREEN_ON`); tests `ReaderTests.cs` (extend).
**What:** slider shows the target page while dragging and jumps on release; fit override per comic (`Comics.FitOverride`);
system bars restored when the reader closes or the app backgrounds.
**Depends on:** slice 2.
**Verify:** tests; phone: each fit mode on a portrait and a landscape page, rotation keeps page and fit.

### Step 3.2: Page-turn animation and end card
**Files:** `Controls/PageView.cs`, `ViewModels/ReaderViewModel.cs`, `Views/ReaderView.axaml`.
**What:** None / Slide (default) / Crossfade from Settings, Travel/Replace tokens, zeroed by Android's animator scale
(read it in the head) — the desktop's `MotionPolicy` idea, not its code. End card on the last page: "Next issue" (next by
issue order in the series) and "Back to series".
**Depends on:** 3.1.
**Verify:** tests for the next-issue choice; phone with animations on and with "Remove animations".

### Step 3.3: Home
**Files:** new `ViewModels/HomeViewModel.cs`, `Views/HomeView.axaml(.cs)`, `Data/ComicRepository.cs` (resume, continue
reading, recently added queries; `LastReadTime` written by the reader); `MainViewModel` (Home tab added, becomes the start
tab once the library isn't empty).
**Depends on:** 3.1.
**Verify:** headless tests for each row's rules (design §5); phone pass; TalkBack pass for slice 3.

---

## Slice 4 — Lists

### Step 4.1: `.cbl` parsing and matching
**Files:** `Paperbunkr.Mobile.Core.csproj` (link `src/Paperbunkr.Data/ReadingLists/CblFile.cs`,
`ReadingLists/Matching/ComicReference.cs`, `SeriesKeys.cs`, `IssueNumberKey.cs`), new `Lists/CblParser.cs` (XDocument
`<Book Series Number Volume Year Format>` + provider ids, as the desktop's private `ReadProviderIds` does,
`CblReadingListIO.cs:80-120`), `Lists/ListMatcher.cs` (extracted from `MatchEngine.cs` with a mobile `LibraryIssue`
equivalent; copy, don't link); differential tests against the desktop `CblImport` on the same `.cbl` fixtures and library.
**What:** check how the desktop shows unmatched entries and copy that behaviour into the spec's greyed rows.
**Depends on:** slice 2 (series rule, issue order).
**Verify:** tests; the differential match sets agree.

### Step 4.2: Lists screens
**Files:** `Data/ListRepository.cs`, new `ViewModels/ListsViewModel.cs`, `Views/ListsView.axaml(.cs)`,
`ViewModels/ListDetailViewModel.cs`, `Views/ListDetailView.axaml(.cs)`; built-in smart lists as queries (Unread, In progress,
Recently read); Add to list in the issue sheet and selection bar; Home's "Up next" row; Lists tab in `MainViewModel`.
**What:** collections reorder by drag handle (control mechanics, deferred list mutation); reading lists keep imported order.
**Depends on:** 4.1.
**Verify:** headless tests; phone: import a real `.cbl` the user supplies; TalkBack pass for slice 4.

---

## Slice 5 — Insights

### Step 5.1: Reading events
**Files:** new `src/Paperbunkr.Mobile.Core/Insights/ReadingEventRecorder.cs` (mirror `src/Paperbunkr.App/Services/ReadingEventRecorder.cs`:
RecordOpened, RecordFinished once per session, UpdateSessionPages with active seconds), `Data/EventRepository.cs`;
`ReaderViewModel` calls it on load, on becoming finished, and on leave/background.
**Depends on:** slice 3.
**Verify:** tests for each trigger, including background → kill → relaunch not double-counting.

### Step 5.2: Insights screen
**Files:** new `Insights/InsightsCalculator.cs` (today's pages and time, streak, week/month totals per the desktop
`StatsResolver`; goal progress per `GoalResolver` — read both and record which rules were reproduced), `ViewModels/InsightsViewModel.cs`,
`Views/InsightsView.axaml(.cs)` (simple bars from tokens, no chart package), goal editor in a sheet; Insights tab.
**Depends on:** 5.1.
**Verify:** calculator tests against hand-built event sets (day boundaries in local time, streak across midnight, empty
history); differential tests where the desktop resolvers can run on the same events; phone pass; TalkBack pass for slice 5.

---

## Finish

- Run both Mobile test suites in full and `avalonia-pro-max/review-checklist` over every new view.
- Release measurements on the phone: APK and installed size against the foundation's 21.1 MiB / 66.5 MiB, cold start, scan of
  5,000 files, library scroll, memory over 10 minutes; observations, not targets.
- Update `docs/paperbunkr-todo.md`'s Android entry by hand with what was verified, after the user has seen it.
- Nothing is committed unless the user asks.
