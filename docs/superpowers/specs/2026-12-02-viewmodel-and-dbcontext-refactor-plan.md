# View-model split and DbContext configuration split — Implementation Plan
*Implements: docs/superpowers/specs/2026-12-02-viewmodel-and-dbcontext-refactor-design.md*

Neither part changes runtime behaviour or performance: partial files compile to the same class, and the EF model is built once
per process and cached. The value is maintainability: smaller files, fewer merge conflicts between concurrent sessions.

All throwaway tooling (scripts, the model-dump console, before/after dumps) lives in the session scratchpad, never in the repo.
Scripts run with `py`. Only one `dotnet build`/`dotnet test` at a time.

## Step 0: Precondition and branch mechanics
**Files:** none
**What:** Wait until the Wanted-redesign work (uncommitted edits to `PaperbunkrDbContext.cs`,
`Migrations/PaperbunkrDbContextModelSnapshot.cs`, migration `20261202140836_AddWantedRedesign`, `MainViewModel.cs`,
`PreferencesScreenViewModel.LibraryHealthTabs.cs`, `Views/Preferences/LibrarySection.axaml`) is on `master`. Check with
`git status --short` that every file a step touches is clean before starting it. The checkout is shared, so HEAD is never switched:
when the user asks to commit, each part's commit is built with a temporary index (`GIT_INDEX_FILE`), `git add` of only this part's
paths, `git write-tree`, `git commit-tree -p master`, and `git update-ref refs/heads/<branch>`. No PATCH bump fires, since no commit
is made on `master`.
**Depends on:** the Wanted-redesign session landing its work (Part 2 steps for DetailTabs, Reader and Library do not touch those
files and may start earlier).
**Verify:** `git status --short` shows the target files clean.

## Part 1 — DbContext (`refactor/dbcontext-entity-configurations`)

### Step 1: Baseline model dump
**Files:** scratchpad `ModelDump/ModelDump.csproj` + `Program.cs` (new, scratch), referencing `src/Paperbunkr.Data/Paperbunkr.Data.csproj`
**What:** Build a `PaperbunkrDbContext` with `UseSqlite("Data Source=:memory:")` (the model needs no database), write
`context.Model.ToDebugString(MetadataDebugStringOptions.LongDefault, 0)` to `before.txt`. Also run
`dotnet ef migrations has-pending-model-changes --project src/Paperbunkr.Data` and record the result.
**Depends on:** Step 0
**Verify:** dump is non-empty and lists ~120 entity types. If the baseline already has pending model changes, stop and report: the
refactor's check would be meaningless.

### Step 2: Generate the configuration classes
**Files:** `src/Paperbunkr.Data/Configurations/*Configuration.cs` (~120 new); scratchpad `gen_configs.py`
**What:** The script reads `PaperbunkrDbContext.cs` `OnModelCreating` and the two partials' `Configure*` helpers, brace-matches each
top-level `modelBuilder.Entity<T>(p => { ... });` / `model.Entity<T>(b => { ... });`, and groups bodies by `T` in source order.
For each `T` it writes `internal sealed class <SimpleName>Configuration : IEntityTypeConfiguration<T>` with
`public void Configure(EntityTypeBuilder<T> <p>)`, `<p>` being the lambda's own parameter name, and the body lines verbatim (dedented
one level). Merged `Series`/`Issue` bodies drop only the two `HasQueryFilter(...)` statements. Usings: `Microsoft.EntityFrameworkCore`,
`Microsoft.EntityFrameworkCore.Metadata.Builders`, `Paperbunkr.Data.Entities`, plus the namespaces of the context file and partials
that the body references. The script fails loudly on any top-level statement in `OnModelCreating` it cannot classify, so nothing is
dropped silently.
**Depends on:** Step 1
**Verify:** count of emitted `Configure` bodies' statements equals the count of statements removed (script prints both).

### Step 3: Slim the context
**Files:** `src/Paperbunkr.Data/PaperbunkrDbContext.cs` (edit), `PaperbunkrDbContext.EventMetadata.cs` (edit),
`PaperbunkrDbContext.EventArcSnapshots.cs` (delete)
**What:** `OnModelCreating` becomes `base.OnModelCreating`, `ApplyConfigurationsFromAssembly(typeof(PaperbunkrDbContext).Assembly)`,
then `modelBuilder.Entity<Issue>().HasQueryFilter(...)` and `modelBuilder.Entity<Series>().HasQueryFilter(...)` with the existing
lambdas. Remove `ConfigureEventMetadata`; move the `EventArcSnapshots` DbSet into the main file and delete its partial.
**Depends on:** Step 2
**Verify:** `dotnet build src/Paperbunkr.Data` with no new warnings.

### Step 4: Prove the model is unchanged
**Files:** none kept
**What:** Rebuild ModelDump, write `after.txt`, diff against `before.txt` (must be identical). Run
`dotnet ef migrations has-pending-model-changes` (must say none). Run `dotnet ef migrations add ZzScratchModelCheck`, confirm empty
`Up`/`Down` and `git diff --quiet` on the snapshot, then `dotnet ef migrations remove`. If the dump differs only by ordering-driven
naming, replace `ApplyConfigurationsFromAssembly` with explicit `ApplyConfiguration(new …())` calls in source order and repeat.
**Depends on:** Step 3
**Verify:** the three checks above; output summarised for the PR body.

### Step 5: Tests and clean-up
**Files:** none
**What:** Run targeted classes one at a time: Data `RemoteMirrorSyncTests` (query filter), `AcquisitionEntityTests`,
`AdPageDetectionEntitiesTests`, one recent migration test class; App `RemoteLibraryServiceTests`. Scan the diff for comments
(none allowed). Stop leftover `testhost`/`dotnet` build-server processes.
**Depends on:** Step 4
**Verify:** all pass; `git diff | grep -E '^\+.*(//|/\*)'` finds nothing in new code.

## Part 2 — View models (`refactor/split-large-viewmodels`, one commit per view model)

Shared tooling, written once in the scratchpad:

- `split_partial.py <main.cs> <cutmap.json>`: moves the given line ranges verbatim into `<Vm>.<Concern>.cs` (appending to an existing
  partial when the cut map says so), each new file headed by the main file's `using`s, its namespace and `public partial class <Vm>`.
  It reports every moved field declaration that has an initializer, for review against the "non-trivial initializers stay" rule.
- `move_check.py <before-dir> <after-dir> <Vm>`: compares the multiset of trimmed non-empty lines across all `<Vm>*.cs` files,
  excluding `using` lines, namespace lines, class headers and lone braces. Must be identical.
- Usings: try `dotnet format style --diagnostics IDE0005 --include <new files>`; if it reports nothing in this project, the new
  files keep the main file's using list (harmless, no warnings configured).

Per view model, the same four sub-steps: (a) re-measure and read the main file's member outline, write the cut map following the
design's layout table, honouring the field rules; (b) copy the class's files to a scratch `before/` folder, run `split_partial.py`;
(c) trim usings; (d) `move_check.py`, `dotnet build src/Paperbunkr.App`, the targeted test classes, comment scan.

### Step 6: DetailTabsViewModel
**Files:** `ViewModels/DetailTabsViewModel.cs` (edit); new `.Links.cs`, `.Metadata.cs`, `.Tracker.cs`, `.ReadingMode.cs`, `.Issues.cs`
**Depends on:** tooling only
**Verify:** `DetailTabsViewModelTests`, `DetailTabsFocusTests`, `DetailLayoutsV2Tests`, `SeriesMissingIssuesViewModelTests`

### Step 7: ReaderScreenViewModel
**Files:** `ViewModels/ReaderScreenViewModel.cs` (edit); new `.Adjustments.cs`, `.ReadingMode.cs`, `.Bookmarks.cs`,
`.PageOverrides.cs`, `.Navigation.cs`, `.PositionSave.cs`, `.StoryEnd.cs`, `.EndCard.cs`
**Depends on:** tooling only
**Verify:** `ReaderScreenViewModelTests`, `ReaderScreenPanelTests`, `ReaderScreenKeyTests`

### Step 8: LibraryScreenViewModel
**Files:** `ViewModels/LibraryScreenViewModel.cs` (edit); new `.Settings.cs`, `.Load.cs`, `.ViewProjection.cs`, `.Collections.cs`,
`.Search.cs`, `.Filters.cs`, `.Workspaces.cs`, `.Commands.cs`, `.ItemActions.cs`, `.ViewMode.cs`, `.PreviewPanel.cs`
**Depends on:** tooling only
**Verify:** `LibraryScreenViewModelTests`, `LibraryPreviewPanelViewModelTests`, `LibrarySearchPipelineViewModelTests`,
`LibraryWorkspaceTests`, `LibraryLensTests`, `CollectionBannerTests`, `CollectionSidebarTests`

### Step 9: PreferencesScreenViewModel
**Files:** `ViewModels/PreferencesScreenViewModel.cs` (edit), `.Appearance.cs` and `.Connections.cs` (append); new `.Behavior.cs`,
`.VirtualTags.cs`, `.WatchedFolders.cs`, `.Covers.cs`, `.Maintenance.cs`, `.ScheduledTasks.cs`, `.LibraryHealth.cs`
**Depends on:** Step 0 (`.LibraryHealthTabs.cs` and `LibrarySection.axaml` landed)
**Verify:** `PreferenceIndexTests`, then `PreferencesScreenViewModelTests` (slow, run alone)

### Step 10: MainViewModel
**Files:** `ViewModels/MainViewModel.cs` (edit); new `.Overlays.cs`, `.Navigation.cs`, `.UndoRedo.cs`, `.Updates.cs`, `.DeepLinks.cs`,
`.Escape.cs`
**Depends on:** Step 0 (`MainViewModel.cs` landed)
**Verify:** `NavRailKeyboardTests`, `WantedNavigationTests`, then `MainViewModelTests` (slow, run alone)

### Step 11: Wrap-up
**Files:** `docs/paperbunkr-todo.md` (edit, once it is clean), `docs/refactor/2026-12-01-dead-code-survey.md` "Next" section (edit)
**What:** Run `TrackerAutoSyncWiringTests` once. Record both refactors with what was verified (model-dump diff, empty migration,
move-check, test classes). Stop leftover `testhost`/`dotnet` processes. Commit/push/PR only when the user asks (Step 0 mechanics).
**Depends on:** Steps 5 and 6–10
**Verify:** final file-size table shows no touched file over ~1,200 lines.
