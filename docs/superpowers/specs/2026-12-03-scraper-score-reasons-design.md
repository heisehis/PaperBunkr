# Scraper review dialog: explain the match score (F10)

Date: 2026-12-03. Follows the scraper search audit (`docs/audits/2026-12-03-scraper-search-audit.md`, finding F10).

## Problem

The series review dialog ("Which ComicVine series is this?") shows each candidate's match score as a bare number. The
score is mostly two hard rules, not name similarity: **±100** for whether the book's issue number fits in the run, and
**−500** when the run started after the book's year (see `MatchScoreCalculator`). So same-name runs land at about 105
or about −395 with no visible reason. Users read that as a broken scorer. Usually the book's year is wrong, or the run
really is the wrong one, and nothing in the dialog says which.

## Decisions (grilling round, 2026-12-03)

| # | Question | Decision |
|---|----------|----------|
| Q1 | Layout | **C**: runs that fail the issue or year rule move under an "Unlikely for this book" divider. Hovering a score shows its breakdown. |
| Q2 | Wording | Plain words with points, e.g. "Starts 2027, after this book's 2024 −500". The recency fraction is not listed. |
| Q3 | Book facts | A "Scored as Avengers #30 · 2024" line under the title, showing the number and year the scorer used (a typed year included). |
| Q4 | Scope | The review dialog only. Not the Activity Center log, not the Missing-issues or Pull-list volume pickers. |
| Q5 | Data flow | The scorer returns its parts with the total, and the ranked results carry them to the dialog. |

## Design

### 1. Scorer: `MatchScoreCalculator.Explain`

New types in `Paperbunkr.Data.ComicVine.Scraping`:

- `enum ScoreReasonKind { Name, PreviouslyChosen, MirrorPublisher, IssueFits, IssueBeyondCount, SeriesHasNoYear, SeriesStartsAfterBook, CoverDateLead, Format, Recency }`
- `sealed record ScoreReason(ScoreReasonKind Kind, double Points, string Text)`
- `sealed record MatchScore(double Total, IReadOnlyList<ScoreReason> Reasons)`, with
  `bool IsUnlikely => Reasons.Any(r => r.Kind is ScoreReasonKind.IssueBeyondCount or ScoreReasonKind.SeriesStartsAfterBook)`.

`Explain(...)` takes the same arguments as `Compute` and returns a `MatchScore` whose `Total` equals today's
`Compute` exactly. `Compute` becomes `Explain(...).Total`, so `VolumeMatchRanker` and every existing caller are
unchanged. Each scoring term adds one reason:

| Kind | Points | Text |
|------|-------:|------|
| Name, every word matches, none extra | +5 per word | "Name matches" |
| Name, otherwise | net name points | "Name: {m} of {n} words match, {e} extra" (omit the parts that are 0) |
| PreviouslyChosen | +7 | "You picked this series for a similar book" |
| MirrorPublisher | −6 | "{Publisher} is a reprint publisher" |
| IssueFits, count ≤ 100 | +100 | "#{n} fits in {count} issues" |
| IssueFits, count > 100 | +100 | "Long run ({count} issues)" |
| IssueFits, number or count unknown | +100 | "No issue count to check against" |
| IssueBeyondCount | −100 | "Only {count} issues, this is #{n}" |
| SeriesHasNoYear | −100 | "No start year listed" |
| SeriesStartsAfterBook | −500 | "Starts {sy}, after this book's {by}" |
| CoverDateLead | 0 | "Starts {sy}, a year after this book's {by}: allowed, cover dates run ahead" |
| Recency | fraction | Carried for the total, never shown |

A book year that is missing or out of range adds no year reason, as today. A series starting in or before the book's
year adds none either.

### 2. Orchestrator: ranked results carry the breakdown

- `sealed record ScoredVolume(ComicVineVolumeSearchResult Volume, MatchScore Match)` with `double Score => Match.Total`.
  It replaces the `(ComicVineVolumeSearchResult Volume, double Score)` tuple. `.Volume` and `.Score` keep their names, so
  most call sites only change the type name.
- `sealed record RankedSearch(IReadOnlyList<ScoredVolume> Candidates, string BookLabel, int? ScoredYear)`.
  `SearchAndRankDelegate` returns `RankedSearch`, and `interactiveReview` receives the initial `RankedSearch`.
  `ScoredYear` is the `queryYear` that `SearchAndRank` actually used, so a typed "(2027)" shows up.
- The format agreement the orchestrator adds (`ComicFormatHints.Agreement`) becomes a `Format` reason. Text:
  "Same format ({kind})" for +15, "Single-issue run for a collected edition" for −5, "Different format: {candidate} vs
  {book}" for −15. `ComicFormatKind` gets a plain-name helper (TPB → "trade paperback", and so on).
- The F8 cap rule and auto-choose are unchanged: they read `Score`.

### 3. Dialog view model

`ComicVineMatchCandidateViewModel` takes the `ScoredVolume` and exposes:
- `Score` (as today), `IsUnlikely`, `GroupLabel` ("" or "Unlikely for this book").
- `ScoreReasons`: the shown reasons (every kind except `Recency`), each with `PointsText` ("+100", "−500", "0") and a
  `Tone` of `Gain` / `Penalty` / `Neutral`.
- `ScoreHelpText`: the same reasons joined into one sentence, for `AutomationProperties.HelpText`.

`ComicVineMatchReviewDialogViewModel`:
- `ScoredAsText`, set from each `RankedSearch`: "Scored as Avengers #30 · 2024", or "Scored as Avengers #30 · no year".
  It replaces the current `BookLabel` line. `BookLabel` stays for the issue peek.
- `CandidatesView`: a `DataGridCollectionView` over `Candidates`, grouped by `DataGridPathGroupDescription("GroupLabel")`.
  `SetCandidates` orders by `IsUnlikely`, then score descending, so the likely group always comes first whatever the
  scores. Column sorting works within groups.
- Selection is unchanged: the first candidate is selected, which is always the top likely one when any exist.

### 4. View (`ComicVineMatchReviewDialogView.axaml`)

- The `ScoredAsText` line uses `pbTextMeta`. It replaces the `BookLabel` TextBlock and its local FontSize/Foreground.
- The grid binds `CandidatesView`. Rows with `IsUnlikely` render their text in `PbTextMutedBrush` (a row style; no new
  colour).
- Group header: a local `RowGroupTheme` that shows only the group label (`pbTextOverline`), with no item count, no
  property name and no expander. The "" group's header is hidden. **This is the risk:** hiding one group's header is
  not a documented switch. Plan step 1 is a headless render test of it. If the header can't be hidden, the first group's
  label becomes "Likely matches" and both headers show.
- The Score column becomes a template column: the number as today, with `ToolTip.Tip` holding a two-column list
  (`*,Auto`) of reason text (`pbTextMeta`, `PbTextBrush`) and points (`PbDangerBrush` for penalties, `PbSuccessBrush`
  for gains, `PbTextMutedBrush` for 0). The row carries `ScoreHelpText` as `AutomationProperties.HelpText`, so the
  breakdown is reachable without a mouse.
- Tokens and type classes only. Spacing on the 4 px grid. The dialog's 640 px width is unchanged.

## Testing

- `MatchScoreCalculatorTests`: `Explain(...).Total == Compute(...)` across the existing cases, plus the reason kind,
  points and text for each row of the table above (Avengers #30 / 2024 against the 2027, 2025 and 2023 runs).
- `ScrapeOrchestratorTests`: `RankedSearch.ScoredYear` is the book year on the first search and the typed year on a
  re-search. The format reason is present for a TPB book.
- `ScraperDialogViewModelTests`: `ScoredAsText`; `IsUnlikely` and `GroupLabel`; that `ScoreReasons` omits recency; that a
  re-search updates `ScoredAsText`; that unlikely-only results still select the first row.
- Render: `FoundationStyleTests.WithFoundation` for default, daylight and matrix, with one likely and one unlikely group.
  Check the hidden header, muted rows and tooltip colours.
- Lint: `XamlConsistencyLintTests`, `ThemeHardcodedColorLintTests`, `SharedControlsStyleTests`. Then the
  `avalonia-pro-max/review-checklist`, then the user looks at it on screen.

## Out of scope

Activity Center scrape log text, the Missing-issues and Pull-list volume pickers (`VolumeMatchRanker`), moving this dialog
onto `DialogCard`, and any change to the scoring rules themselves.
