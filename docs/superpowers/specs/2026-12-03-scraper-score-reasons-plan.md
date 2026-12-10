# Scraper review dialog: explain the match score — Implementation Plan
*Implements: docs/superpowers/specs/2026-12-03-scraper-score-reasons-design.md*

## Step 1: Test the group header first
**Files:** `src/Paperbunkr.App.Tests/Scraper/ScoreGroupHeaderSpikeTests.cs` (new, temporary)
**What:** In a headless test, build a DataGrid over a `DataGridCollectionView` grouped by a string property ("" / "Unlikely for this book")
with a `DataGridRowGroupHeader` style that hides the header when the group key is "". Measure that the "" header renders at
zero height and the other at its normal height. The result decides the view in Step 5: header hidden, or the "Likely matches"
fallback. Delete the file once Step 5's real render test replaces it.
**Depends on:** none
**Verify:** the test itself, run alone.

## Step 2: Scorer reasons
**Files:** `src/Paperbunkr.Data/ComicVine/Scraping/MatchScore.cs` (new: `ScoreReasonKind`, `ScoreReason`, `MatchScore`),
`MatchScoreCalculator.cs` (edit: `Explain`, with `Compute` => `Explain(...).Total`),
`ComicFormatHints.cs` (edit: `PlainName(ComicFormatKind)`, `AgreementReason(book, candidateName)` returning a `ScoreReason?`, with `Agreement` keeping its signature)
**What:** Each term in `NameScore` / `PublisherScore` / `BookScore` / `YearScore` / `RecencyScore` emits a `ScoreReason` with the
spec's text table. Totals stay identical.
**Depends on:** none
**Verify:** `MatchScoreCalculatorTests`: every existing test unchanged and passing; new cases for each reason row, plus
`Explain(...).Total == Compute(...)` over a sweep of the existing inputs.

## Step 3: Ranked results carry the breakdown
**Files:** `MatchScore.cs` (add `ScoredVolume`, `RankedSearch`), `ScrapeOrchestrator.cs` (edit: delegate, `interactiveReview`
signature, `SearchAndRank` builds `RankedSearch` with `queryYear`, the F8 cap, `PassesCoverHashGateAsync` /
`TryCoverTieBreakAsync` parameters, auto path reads `.Candidates`); Data tests that name the tuple:
`ScrapeOrchestratorTests.cs`, `ScrapeSpeedCoreTests.cs` (type-name changes; `candidates[0].Volume` / `.Score` reads keep working
through the record's properties).
**Depends on:** Step 2
**Verify:** `ScrapeOrchestratorTests`, `ScrapeSpeedCoreTests`, `SeriesSplitTests`, `ScrapeByIdTests` all pass. New tests:
`ScoredYear` is the book year at first and the typed year after a re-search; a TPB book against a single-issue run carries a
`Format` reason.

## Step 4: Dialog view models
**Files:** `src/Paperbunkr.App/Scraper/ComicVineMatchReviewDialogViewModel.cs` (edit: candidate VM takes `ScoredVolume`, adds
`IsUnlikely`, `GroupLabel`, `ScoreReasons`, `ScoreHelpText`; dialog VM takes `RankedSearch`, adds `ScoredAsText` and
`CandidatesView`, `SetCandidates` orders by `IsUnlikely` then score), `ScoreReasonRow` (small VM: `Text`, `PointsText`, `Tone`) in the
same file, `ScrapeCoordinator.cs` (edit: `ShowMatchReviewAsync` signature); App tests that name the tuple:
`ScraperDialogViewModelTests.cs`, `ScraperTests.cs`.
**Depends on:** Step 3
**Verify:** `ScraperDialogViewModelTests`, `ScraperTests` pass. New tests: `ScoredAsText` with and without a year and after a
re-search; `IsUnlikely` / `GroupLabel`; recency is not in `ScoreReasons`; the likely group comes first even when an unlikely
run has a higher score; unlikely-only results still select row 0.

## Step 5: Dialog view
**Files:** `src/Paperbunkr.App/Scraper/ComicVineMatchReviewDialogView.axaml` (edit)
**What:** Replace the BookLabel TextBlock with `ScoredAsText` (`pbTextMeta`). Bind the grid to `CandidatesView`. Add a muted-text
row style for `IsUnlikely`, a local `RowGroupTheme` (label in `pbTextOverline`, no count, no property name, no expander,
the "" header hidden or the Step 1 fallback), and a Score template column with `ToolTip.Tip` (`*,Auto` reason rows, points in
`PbDangerBrush` / `PbSuccessBrush` / `PbTextMutedBrush`) and `AutomationProperties.HelpText`. Tokens and type classes only, no
comments. Load `avalonia` (DataGrid templating, tooltips) and `paperbunkr-design-language` before editing.
**Depends on:** Steps 1, 4
**Verify:** a render test in `src/Paperbunkr.App.Tests/Scraper/` using `FoundationStyleTests.WithFoundation` for default,
daylight and matrix (PNG out with `PB_RENDER_OUT`); lint: `XamlConsistencyLintTests`, `ThemeHardcodedColorLintTests`,
`SharedControlsStyleTests`.

## Step 6: Review, build, docs
**Files:** `docs/audits/2026-12-03-scraper-search-audit.md` (F10 → fixed), `docs/paperbunkr-todo.md` only if it's free of other
sessions' edits by then; memory note.
**What:** Run `avalonia-pro-max/review-checklist`, scan the diff for comments, build the app into `bin`, then ask the user to
check the dialog on screen. Only they can confirm the hover and the divider in the real window.
**Depends on:** Step 5
**Verify:** the checklist, a clean build, and the user's on-screen check.
