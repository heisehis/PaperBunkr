# Scraper redesign — Implementation Plan
*Implements: docs/superpowers/specs/2026-12-03-scraper-redesign-design.md*

Every UI step loads `avalonia` (and the subskill it names) plus `paperbunkr-design-language` before editing, and ends with the
lints in step 1.9. No code comments (CLAUDE.md). Tests run per class, never the whole App suite, and never two `dotnet` runs at once.

## Phase 1: the match screen

### 1.1 Data: end year and run kind
**Files:** `src/Paperbunkr.Data/ComicVine/ComicVineClient.cs` (`ComicVineVolume` gains `int? EndYear { get; init; }`),
`MetronClient.cs` (`ParseSeries` reads `year_end`), `Scraping/ScrapeComicVine.cs` (`ComicVineVolumeSearchResult` gains
`int? EndYear = null`, mapped by the adapter), `Scraping/RunKind.cs` (new: `enum RunKind`, `static RunKindClassifier.Classify(result,
searchedTitle)` and `GroupOrder(ComicFormatKind book)`), `Scraping/MatchScoreCalculator.cs` (public `IsMirrorPublisher`).
**Depends on:** none
**Verify:** new `RunKindClassifierTests` (each rule, precedence, group order for a TPB book); `MetronClientTests` for `year_end`;
existing `MatchScoreCalculatorTests`.

### 1.2 Data: settings, book facts, match choice
**Files:** `Scraping/ScrapeSettings.cs` (`MatchGroupMode { Kind, Likely, None }`, `MatchGroupMode MatchGroupMode`,
`List<string> MatchColumns`), `Scraping/MatchScore.cs` (`BookFacts(string? Number, int? Year)`,
`MatchChoice(ComicVineVolumeSearchResult Volume, ComicVineIssueSummary? Issue, BookFacts? CorrectedFacts)`),
`Scraping/ScrapeOrchestrator.cs`:
- `SearchAndRankDelegate(string query, CancellationToken ct, BookFacts? overrides = null)`; `SearchAndRank` uses the overrides'
  number and year in place of the resolved ones.
- A `ScrapeAsync` overload taking `Func<string, string, RankedSearch, SearchAndRankDelegate, CancellationToken, Task<MatchChoice?>>`;
  the existing signature wraps into it, so current tests stay unchanged.
- When the choice has an `Issue`, apply it through `GetIssueDetailsAsync(issue.Id)` and skip the issue-review step. When it has
  `CorrectedFacts`, write `Number` / `Year` to the book with the match.
- `public static FindByNumber` and a public `CoverSimilarityAsync(int issueId, ComicVineIssueSummary? issue, string? fallbackUrl, ct)`
  (Metron published hash first, else perceptual hash of the remote image against the local cover; null when no local cover).
**Depends on:** none
**Verify:** `ScrapeOrchestratorTests`: an issue choice skips the issue step and applies that issue; corrected facts are written
and re-scored; the old-signature tests still pass; `ScrapeSettings` round-trips the new fields.

### 1.3 Input actions
**Files:** `src/Paperbunkr.App/Services/Input/InputScope.cs` (`ScrapeMatch = new("ScrapeMatch", OverlayPriority, IsModal: true)`),
`InputAction.cs` (`InputActionIds.ScrapeMatchNext/Previous/Expand/Collapse/Accept`), `InputActions.cs` (a "Scraper" group: J / K,
→ / ←, Enter; `InputScopeDisplay` name).
**Depends on:** none
**Verify:** the existing keymap catalog and conflict tests (`InputActionCatalog*`, `InputKeymap*`) pick the new actions up with no
conflicts.

### 1.4 Match screen view model
**Files:** `src/Paperbunkr.App/Scraper/ComicVineMatchReviewDialogViewModel.cs` (grows per the spec: `GroupMode`, facets and
`ActiveFilters`, `IsGridView`, `Columns`, `ExpandedCandidate`, `SelectedRunIssues` / `SelectedIssue`, `EditFacts` / `ApplyFacts`,
the result as `MatchChoice`), `Scraper/MatchFacetViewModels.cs` (new: facet group, facet, filter chip),
`Scraper/CoverMatchQueue.cs` (new: hashes the selected run plus the top three likely runs, cancels on change),
`Scraper/ScrapeCoordinator.cs` (passes the new delegates; uses the `MatchChoice` overload).
The candidate VM gains `Kind`, `YearsText`, `FormatText`, `CoverMatchText`, `IsExpanded`.
**Depends on:** 1.1, 1.2
**Verify:** `ScraperDialogViewModelTests` (adapted) and new `MatchScreenViewModelTests`: facet counts and filtering; each group
mode; issue preselection by number; one expanded row; the cover queue's choice of runs and cancellation (a fake similarity
delegate); ✎ fix re-search and the corrected facts in the result; columns saved to settings.

### 1.5 Match screen view
**Files:** `Scraper/ComicVineMatchReviewDialogView.axaml` + `.axaml.cs` (rebuilt on `DialogCard Size="XLarge"`: toolbar, Filters
popup with `PopupFit` + ScrollViewer, chips, group `segGroup`, view toggle, column picker; DataGrid with group headers and
`RowDetailsTemplate`; grid view over the app's `VirtualizingWrapPanel`; side pane with cover carousel and issue list; footer;
`AttachedInputRegistration` for `InputScope.ScrapeMatch`). The F10 row tooltip goes; expand-in-place replaces it.
Subskills: `avalonia-controls/data-display`, `avalonia-pro-max/layout-patterns`, `avalonia-input-interaction`.
**Depends on:** 1.3, 1.4
**Verify:** `MatchReviewScoreReasonsRenderTests` rewritten as `MatchScreenRenderTests` (default, daylight, matrix at 1366×768:
groups, an expanded row, the side pane, grid view, a filter chip); 1.9 lints.

### 1.6 Issue dialog fallback
**Files:** `ScrapeCoordinator.cs`; `Scraper/ComicVineIssueReviewDialogView*` stays only for a choice made without an issue (a run
whose issues failed to load). The "Show issues" peek is removed.
**Depends on:** 1.4
**Verify:** `ScraperTests` view-construction test updated; orchestrator test for the fallback.

### 1.7 Docs and hand-over
**Files:** `docs/paperbunkr-todo.md` (only if free of other sessions' edits), audit doc, memory.
**Verify:** app built into `bin` (after the user closes Paperbunkr); the user checks the screen.

### 1.9 Checks for every UI step
`dotnet test src/Paperbunkr.App.Tests --filter "FullyQualifiedName~XamlConsistencyLintTests|FullyQualifiedName~ThemeHardcodedColorLintTests|FullyQualifiedName~SharedControlsStyleTests"`,
then `avalonia-pro-max/review-checklist`, then a scan of the diff for comments.

## Phase 2: progress header, Scrape complete, Waiting for review
**Files:** `ScrapeBatchHeaderView*` + its VM (Pause, counts, time left); `ScrapeOrchestrator.cs` (a pause gate awaited between
books); `ScrapeBatchSummaryDialogView*` + VM (`DialogCard Large`, tiles, Needs you actions, Undo via
`ScrapeCoordinator.UndoBatch`); `ScrapeReviewQueueDialogView*` + VM (`DialogCard Large`, multi-select).
**Verify:** VM tests (pause gate holds, time-left appears from the fourth book, summary actions, multi-select Skip / Never);
render tests; lints.

## Phase 3: Check the changes
**Files:** `ScrapePreviewDialogView*` + VM (`DialogCard XLarge`, per-field ticks, returns issue → excluded fields);
`ScrapeOrchestrator.ApplyProposalsAsync` / `ApplyVolumeAndIssueAsync` (honour exclusions); `ScrapeFieldChange.Field` → `ScrapeField`
mapping; `ScrapeCoordinator.ApplyPreviewedAsync`.
**Verify:** orchestrator test (excluded fields untouched, others written); VM tests; render tests; lints.

## Phase 4: series panel
**Files:** `SeriesScraperPanelView*` + VM (link card, cached pull-list "new issues", Change match… re-linking through the match
screen); `ScrapeCoordinator.cs`.
**Verify:** VM tests (no provider call on open); render tests; lints; on-screen check.
