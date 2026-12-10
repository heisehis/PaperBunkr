# View-model split and DbContext configuration split — design

Date: 2026-12-02 · Status: approved (Q1–Q17, spec review 2026-12-03), **on hold**: the user stopped before implementation on
2026-12-03 once it was clear the gain is maintainability only, not runtime performance. Plan: [2026-12-02-viewmodel-and-dbcontext-refactor-plan.md](2026-12-02-viewmodel-and-dbcontext-refactor-plan.md) · Version: no bump

Follows the "Next" section of [docs/refactor/2026-12-01-dead-code-survey.md](../../refactor/2026-12-01-dead-code-survey.md). Both parts are pure
structural refactors: **no behaviour, EF model, public surface, XAML binding or test change**.

## Measurements (2026-12-02, HEAD 23d7d7b)

`PaperbunkrDbContext.cs` is 2,293 lines. `OnModelCreating` runs L607–2278 (~1,670 lines): 122 `modelBuilder.Entity<>` blocks for
116 entities, plus 4 entities configured by static `Configure*` helpers in `PaperbunkrDbContext.EventMetadata.cs` and
`PaperbunkrDbContext.EventArcSnapshots.cs`. `Series` and `Issue` are each configured in four separate blocks (Series L730, L1231,
L1625, L1765; Issue L793, L1223, L1633, L1755). 111 entities live in the flat `Entities/` folder, 3 in `Organizing/`, 2 in
`ComicVine/Scraping/`. There is one DbContext in the assembly, no `HasData` and no explicit `ValueComparer`. Two query filters read
the context instance property `IncludeRemote`.

View models, all files including existing partials:

| View model | Main file | All files | Files | Slow test class |
|---|---|---|---|---|
| `LibraryScreenViewModel` | 4,453 | 6,008 | 9 | – |
| `PreferencesScreenViewModel` | 4,204 | 5,607 | 9 | `PreferencesScreenViewModelTests` |
| `ReaderScreenViewModel` | 2,831 | 4,992 | 12 | – |
| `DetailTabsViewModel` | 2,863 | 3,329 | 3 | – |
| `MainViewModel` | 3,060 | 3,186 | 3 | `MainViewModelTests` |

All five use CommunityToolkit `[ObservableProperty]` on private fields and `[RelayCommand]`. `Paperbunkr.App` has
`InternalsVisibleTo Paperbunkr.App.Tests`. `TrackerAutoSyncWiringTests` reads the private field `_trackerAutoSync` by reflection on
Library, Reader and DetailTabs, so that field must stay a field of the root class (any partial file is fine).

**No XAML in `Paperbunkr.App` uses compiled bindings** (no `AvaloniaUseCompiledBindingsByDefault`, no `x:CompileBindings`). Every
`{Binding}` is reflection-based, so a wrong path after a refactor fails silently at runtime. This is why this pass does no
child-view-model extraction (see Follow-ups).

## Delivery

Two branches, two PRs (Q1, Q9):

1. `refactor/dbcontext-entity-configurations`: the DbContext part, first.
2. `refactor/split-large-viewmodels`: the view-model part, one commit per view model.

Neither is committed until the user asks. Commits go on the feature branch so the `.githooks/pre-commit` PATCH bump on `master` does
not fire.

**Precondition:** the Wanted-redesign session currently has uncommitted edits to `PaperbunkrDbContext.cs`, the model snapshot, a new
migration `20261202140836_AddWantedRedesign`, `MainViewModel.cs` and `PreferencesScreenViewModel.LibraryHealthTabs.cs`. Implementation
of each part starts only once those files have landed on `master` (or the user says otherwise), so the moves are made against the
final text and nobody's work is overwritten. The measurements and line numbers above are refreshed at that point.

## Part 1 — `PaperbunkrDbContext` → `IEntityTypeConfiguration<T>`

- **One configuration class per entity** (Q2), ~120 classes. The four `Series` blocks merge into one `SeriesConfiguration` and the
  four `Issue` blocks into one `IssueConfiguration`, statements kept in their current relative order.
- **Shape and place** (Q3): `internal sealed class <Entity>Configuration : IEntityTypeConfiguration<<Entity>>` in a flat
  `src/Paperbunkr.Data/Configurations/` folder, namespace `Paperbunkr.Data.Configurations`, one file each. The body is the existing
  lambda body verbatim, inside `public void Configure(EntityTypeBuilder<T> builder)`. Lambda parameter names that were not `builder`
  (`b`, `model`) are renamed to `builder` only where the method parameter requires it.
- **What stays in `OnModelCreating`** (Q4): `base.OnModelCreating`, `modelBuilder.ApplyConfigurationsFromAssembly(typeof(PaperbunkrDbContext).Assembly)`,
  and the two `HasQueryFilter(x => IncludeRemote || x.RemoteSourceId == null)` calls for `Issue` and `Series`. EF caches the model per
  context type, so a configuration class must not capture a context instance; the filters stay where `IncludeRemote` resolves to
  the querying context.
- **Partials** (Q5): `ConfigureEventMetadata`/`ConfigureEventArcSnapshots` become configuration classes. `PaperbunkrDbContext.EventMetadata.cs`
  keeps its DbSets, `EventMetadataWriteManaged` and methods. `PaperbunkrDbContext.EventArcSnapshots.cs` would hold only a DbSet, so the
  DbSet moves into the main file and the partial is deleted.
- DbSets, `OnConfiguring`, `SaveChanges` overrides and helpers stay where they are.

**Verification** (Q6), one-off, results in the PR body, no permanent test:

1. Before touching anything, dump `context.Model.ToDebugString(MetadataDebugStringOptions.LongDefault)` from the design-time factory
   to a scratch file; dump again after; the two must be identical. This also covers query filters, sentinels and ignored properties,
   which migrations do not see.
2. `dotnet ef migrations has-pending-model-changes` reports no changes.
3. `dotnet ef migrations add ZzScratchModelCheck` produces empty `Up`/`Down` and leaves `PaperbunkrDbContextModelSnapshot.cs`
   byte-identical; then `dotnet ef migrations remove`.
4. `Paperbunkr.Data` builds and the Data test classes that construct the context pass (targeted, not the whole App suite).

`ApplyConfigurationsFromAssembly` applies classes in its own type order rather than today's source order. If step 1 shows any
difference, fall back to explicit `modelBuilder.ApplyConfiguration(new XConfiguration())` calls in today's order.

## Part 2 — split the five largest view models into partial files

**Strategy** (Q7, Q8, Q10): partial files only, following the existing `<ViewModel>.<Concern>.cs` convention. Public and internal
surface, XAML and tests stay untouched. Target: no file over ~1,200 lines. Existing partials stay unless named below.

**Move rules** (Q16):

- Members move verbatim: no renames, no accessibility changes, no reformatting.
- A field moves with its cluster only if no other cluster uses it; shared fields stay in the main file.
- Fields with non-trivial initializers stay in the main file. C# does not define initializer order across partial files, so moving
  them could reorder side effects.
- `[ObservableProperty]` fields and their `OnXChanged` partial methods move with their cluster.
- Each new file has only the `using`s it needs. No comments anywhere (CLAUDE.md hard rule).

**Layouts** (line ranges are 2026-12-02 approximations; sizes are the expected file size after the split):

### `LibraryScreenViewModel` (Q11), main → ~600

Main keeps fields, constructor, option lists and granularity. New partials:

| File | Content |
|---|---|
| `.Settings` | settings load/save, details columns, badges, language display, continue-reading button |
| `.Load` | `LoadFromDatabaseAsync`, `ReadLibrary`, `ApplyLibrary`, suggestion index |
| `.ViewProjection` | `RebuildSidebar`, `RebuildView`, `CaptureViewRequest`, `ApplyView`, selection sync, sort/group cards, browse history |
| `.Collections` | collection sidebar, create/reorder/pin/delete, banner |
| `.Search` | query, history debounce, suggestions |
| `.Filters` | filters, lens, continue strip, publisher/content-type/source chips, source filter, clear filters |
| `.Workspaces` | workspaces, `ApplyLibraryState` |
| `.Commands` | write metadata, scrape, organize, plugins |
| `.ItemActions` | per-item actions, issue/series selection commands, series status, placeholder issue, add/resync/import (~720) |
| `.ViewMode` | view mode, grid cover fit, entrance animation, toolbar dropdowns |
| `.PreviewPanel` | preview panel |

### `PreferencesScreenViewModel` (Q12), main → ~500

Main keeps constructors, option lists, update check, search, `Go*` navigation, `EnsureLoaded`/`Reload`. New partials: `.Behavior`
(general/reader setting declarations, the one-line persistence `OnXChanged` hooks, metadata write, skins; ~600), `.VirtualTags`,
`.WatchedFolders`, `.Covers`, `.Maintenance` (sync/classify, file associations, backups), `.ScheduledTasks`, `.LibraryHealth` (~850).
Theme/appearance code joins the existing `.Appearance` (→ ~670); ComicVine/Metron credentials and the tracker connect/disconnect code
join the existing `.Connections` (→ ~760). `.LibraryHealthTabs` stays separate.

### `MainViewModel` (Q13), main → ~650

Main keeps fields, the constructor unchanged, child view-model properties and the cover-cache reconcile. New partials: `.Overlays`
(overlay/dialog flags, open/close, event/goal/book dialogs, list-layout wiring; ~700), `.Navigation` (route intent, drill/theme
transition, `Go*`, `Navigate*Core`, history, root screen, back/forward, breadcrumb; ~860), `.UndoRedo`, `.Updates` (update check,
What's New, first look), `.DeepLinks` (deep link, file open, restore last screen, `ResolveActivityLink`), `.Escape`.

### `DetailTabsViewModel` (Q14), main → ~600

Main keeps fields, constructor, list layouts and `LoadSeries`. New partials: `.Links` (relations, continuity and collections pickers,
external links, activity), `.Metadata` (plugin host, metadata search/link/unlink, apply cover), `.Tracker`, `.ReadingMode` (reading
mode, series reader defaults, tab/sub-tab navigation, comic info panels), `.Issues` (issue selection/actions/tiles, rails, More Like
This). The three near-identical pickers are not merged: that would be a behaviour-level change.

### `ReaderScreenViewModel` (Q15), main → ~500

Main keeps constructors, page/counter display state and `Load`. New partials: `.Adjustments` (continuous mode, rotation, colour
adjustments, canvas background), `.ReadingMode` (mode, fit, double page, rotate commands, chrome hover, fullscreen, cursor, clock,
zoom, auto-scroll), `.Bookmarks`, `.PageOverrides` (page overrides, ad seeder, page as cover, report bad page), `.Navigation`
(thumbnails, `GoToPage`, prev/next, adjacent issue, chapter labels, next-issue staging), `.PositionSave`, `.StoryEnd` (story end,
skipped-pages hint, jump-back, context strip, review prompt), `.EndCard` (end card, chapter transitions). The 17 internal test seams
keep their names and accessibility.

**Verification** (Q17), per view model, before its commit:

1. A move-check script (scratchpad, not committed) compares, for the class's files before and after, the multiset of trimmed
   non-empty lines excluding `using` lines and partial class headers/braces. It must be identical, which proves a pure move.
2. `Paperbunkr.App` builds with no new warnings.
3. That view model's test classes pass, one `dotnet test` at a time, never the full App suite: Library (`LibraryScreenViewModelTests`,
   `LibraryPreviewPanelViewModelTests`, `LibrarySearchPipelineViewModelTests`, `LibraryWorkspaceTests`, `LibraryLensTests`,
   `CollectionBannerTests`, `CollectionSidebarTests`), Preferences (`PreferencesScreenViewModelTests` (slow), `PreferenceIndexTests`),
   Main (`MainViewModelTests` (slow), `NavRailKeyboardTests`, `WantedNavigationTests`), DetailTabs (`DetailTabsViewModelTests`,
   `DetailTabsFocusTests`, `DetailLayoutsV2Tests`), Reader (`ReaderScreenViewModelTests`, `ReaderScreenPanelTests`,
   `ReaderScreenKeyTests`), plus `TrackerAutoSyncWiringTests` once at the end.
4. Leftover `testhost`/`dotnet` build-server processes are stopped afterwards (never a running Paperbunkr app).

No on-screen check: nothing reaches XAML.

## Out of scope / follow-ups

- **Child-view-model extractions**, each needing first a headless test that renders the view and fails on any Avalonia binding
  error: Library preview panel (`LibraryPreviewPanel.axaml`, ~155 bindings, ~89 test refs), Preferences Library Health (~182 bindings
  in `LibrarySection.axaml`, ~198 refs in the slow test class), DetailTabs Tracker (~25 bindings, ~60 test refs).
- Turning on compiled bindings app-wide, which would make every future extraction build-checked.
- Splitting the next tier: `ContinuityPageViewModel` (1,226), `EventPageViewModel` (1,162), `CollectionPropertiesScreenViewModel`
  (1,103), `BookReaderScreenViewModel` main file (1,203), `NeedsReviewViewModel` main file (1,163).
- A permanent "no pending model changes" test.
