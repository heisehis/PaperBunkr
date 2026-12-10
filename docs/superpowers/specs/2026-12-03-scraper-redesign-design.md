# Scraper redesign: the whole scrape flow

Date: 2026-12-03. Follows the scraper search audit (`docs/audits/2026-12-03-scraper-search-audit.md`) and the score-reasons
work (`2026-12-03-scraper-score-reasons-design.md`), whose `MatchScore` / `RankedSearch` types this builds on. Mockups from the
brainstorm: `.superpowers/brainstorm/1462-1796313378/content/scraper-flow.html` (the agreed flow) and
`scraper-concepts-lists.html` (the five list-first ideas it mixes).

## Why

The series dialog is a 640 px table with a bare score. On a real search ("Batman" on Metron) the right run can sit among a dozen
same-name runs, collected editions, annuals and foreign reprints, with no way to narrow the list, no sight of the run's issues,
and a separate issue dialog afterwards. The user asked for a redesign of **everything** in the scrape flow, keeping the
original's strength: a full list you browse yourself, not a single recommended answer. Two rounds of five concepts were rejected
for being too deterministic; the five list-first concepts were all liked and are mixed here.

## Decisions (grilling, 2026-12-03)

| # | Decision |
|---|----------|
| Size | Match screen and Check the changes: `DialogCard` **XLarge (960)**. Scrape complete and Waiting for review: **Large (760)**. The user's screen is 1366×768, so 960 leaves about 200 px of dimmed app each side. |
| Layout | Full list with seven columns **plus** a 240 px side pane (selected run's cover and issues). Filters are a **Filters** button with active-filter chips, not a permanent rail. |
| Grouping | Default **Kind**: Same name / Similar names / Annuals & specials / Collected editions / Other-language reprints. Toggles for **Likely** (the F10 grouping) and **None**. Last choice remembered. Unlikely runs stay muted inside their group. |
| Filters | Facets counted from the current results: Publisher, Started (decade), Format, Length. Active filters show as removable chips. Not remembered between searches. |
| Issues | The side pane lists the selected run's issues with the book's number found and preselected. It **replaces the separate issue dialog**: with `ConfirmIssueMatch` on, OK needs an issue chosen. |
| Reasons | Rows expand in place to show the score reasons (keyboard: →). This replaces the hover tooltip from F10. |
| Cover % | Computed lazily: the selected run plus the top three likely runs; "—" until known. Metron uses the issue `cover_hash`; ComicVine downloads through `ComicVineImagePacer` (1.1 s per image). |
| ✎ fix | "Scored as Batman #1 · 2027" gets a fix button: edit the number and year in place, the list re-scores, and the corrected values are written to the book when the match is applied. |
| Grid | A ☰ / ▦ toggle shows the same results as a cover grid (each run's cover for the book's issue number when known, else the series cover). |
| Columns | Default: Series, Years, Issues, Publisher, Format, Cover, Match. The picker adds Status (Metron only), Score (raw) and ID. The choice is remembered. |
| Progress header | Adds **Pause** (stops before the next book) and a time-left estimate shown once three books are done, plus applied / needs-you / no-match counts. |
| Check the changes | Books on the left, a field diff on the right with **per-field** ticks as well as per-book ticks. Locked fields never appear. Unticked fields apply to this run only. |
| Scrape complete | Count tiles, a **Needs you** list whose rows reopen the match screen (Review / Search again), an **Applied** list folded, and **Undo this run** (existing `ScrapeCoordinator.UndoBatch`). |
| Waiting for review | Multi-select; Skip and Never act on every ticked series; Review opens the match screen. |
| Series panel | Shows the linked source and series, issues matched and last scraped, with **Scrape series** and **Change match…**. "N new issues since" only from pull-list data already cached: opening Comic details never calls an API. |
| Dialog shell | Every scraper dialog moves onto `controls:DialogCard`. |
| Phasing | One spec, four phases, each shippable on its own (below). |

## Phase 1: the match screen

### Data

- `ComicVineVolume` / `ComicVineVolumeSearchResult` gain `EndYear` (Metron `year_end`; ComicVine has none, so the Years column
  shows "2027–"). `Status` already exists for Metron.
- New `RunKind { SameName, SimilarName, AnnualOrSpecial, Collected, Reprint }`, classified in `Paperbunkr.Data` by a pure
  function, first rule that matches wins:
  1. `Reprint`: the publisher is one of `MatchScoreCalculator`'s mirror publishers (expose that list).
  2. `Collected`: `ComicFormatHints.FromText(name)` is TradePaperback, Hardcover, Omnibus or GraphicNovel.
  3. `AnnualOrSpecial`: FromText is Annual, Special, OneShot or FreeComicBookDay.
  4. `SameName`: `TitleNormalizer.NamesMatch(name, searched title)`.
  5. `SimilarName`: everything else.
  Group order: the group that matches the book's own format first (a TPB book sees Collected first), then the order above.
- `ScrapeSettings` gains `MatchGroupMode` (Kind / Likely / None) and `MatchColumns` (ordered list), stored with the rest.
- `SearchAndRankDelegate` gains an optional `BookFacts? overrides` (number, year) for ✎ fix. `RankedSearch` already carries the
  label and the year scored against.
- The interactive review result becomes `MatchChoice(ComicVineVolumeSearchResult Volume, ComicVineIssueSummary? Issue,
  BookFacts? CorrectedFacts)`. The orchestrator skips its issue step when `Issue` is set and writes `CorrectedFacts` to the book
  with the match.

### View model

`ComicVineMatchReviewDialogViewModel` keeps its role and grows:
- `GroupMode`, `Filters` (facet groups with counts, built from the current results) and `ActiveFilters` (chips).
  `CandidatesView` is regrouped and filtered in place, without a new search.
- `IsGridView`, `Columns` / `ColumnPicker`.
- `SelectedRunIssues`: loaded through the existing `loadIssues` delegate on selection (cached by `ProviderCache`), with
  `BookIssue` preselected by normalised number match.
- `ExpandedCandidate` (one at a time).
- `CoverMatch` per candidate, filled by a `CoverMatchQueue` that hashes the selected run and the top three likely runs, cancelling
  on a new search or selection.
- `EditFacts` / `ApplyFacts` for ✎ fix, re-running the search with the overrides.
- The candidate row VM gains `Kind`, `YearsText`, `FormatText`, `CoverMatchText`, `IsExpanded`.

### View

- `DialogCard Size="XLarge"`, title "Which series is {book}?", subtitle the Scored-as line with ✎ fix and the file path, trimmed.
- Toolbar row: source picker, search box, Search. Second row: **Filters** button (a `PopupFit` popup with a ScrollViewer, facets
  as `menuRow`s with counts) and active-filter chips (`pbChip` with a close icon), then Group (`segGroup`), the ☰ / ▦ segment
  and Columns.
- Body: `Grid ColumnDefinitions="*,240"`. Left: the DataGrid, grouped with the F10 header technique (`DataGridRowGroupHeader`
  style; the header shows the group name and count; every group header is visible in Kind mode), with a `RowDetailsTemplate` for
  the expanded reasons. Grid view: an `ItemsControl` over the same `CandidatesView` with the app's own `VirtualizingWrapPanel`
  (as on BooksScreen; the app has no `ItemsRepeater` package). Right: cover with
  the existing carousel, the run facts, and an issue `ListBox` with the book's issue preselected.
- Footer: counts plus key hints (J / K move, → expand, ↵ use), Skip this book (ghost), "Use {run} #{n}" (primary).
- Keys per CLAUDE.md "Input handling": arrows stay the list's own. J / K (next / previous run), → / ← (expand / fold) and ↵
  (use this match) are new `InputActionIds` in a scraper scope, registered by the dialog with `AttachedInputRegistration`
  (`focusRoot: () => this`), so they show in Preferences > Keyboard Shortcuts and can be remapped. They decline while the search
  box or the ✎ fix fields have focus.
- The issue dialog (`ComicVineIssueReviewDialogView`) is removed once nothing calls it; its read-only peek from "Show issues" is
  covered by the side pane.

## Phase 2: progress header, Scrape complete, Waiting for review

- `ScrapeBatchHeaderView`: progress bar, current book, counts (applied / needs you / no match) and Pause / Cancel. Pause sets a
  gate the orchestrator awaits between books. Time left is the mean per-book time × books remaining, shown from the fourth book
  on.
- `ScrapeBatchSummaryDialogView` on `DialogCard Size="Large"`: count tiles, a Needs you group (no match, failed, deferred) whose
  rows reopen the match screen for that book, an Applied group folded, and Undo this run.
- `ScrapeReviewQueueDialogView` on `DialogCard Size="Large"`: the same list style, reason chips, tick boxes, and Skip / Never
  on the ticked set.

## Phase 3: Check the changes

- `ScrapePreviewDialogView` on `DialogCard Size="XLarge"`: books list (tick, thumbnail, label → match, change count, a
  "series only" chip) and the selected book's field diff (tick, field, now struck through, after).
- Per-field ticks: the dialog returns `IReadOnlyDictionary<int, IReadOnlySet<string>>` (issue → excluded fields).
  `ApplyProposalsAsync` passes each book's exclusions into `ApplyVolumeAndIssueAsync`, which skips them the way it skips fields
  missing from `EnabledScrapeFields`. `ScrapeFieldChange.Field` maps to `ScrapeField`; a change with no mapping can only be
  ticked or unticked with its whole book.

## Phase 4: series panel

`SeriesScraperPanelView`: link card (cover, "Batman (2027) · Metron", "3 of 3 issues matched · scraped 2 days ago", "1 new issue
out since" when cached pull-list data says so), Scrape series (primary), Change match… (opens the match screen for the series and
re-links without scraping every issue), and the source picker. Unlinked: "Not matched yet" with Scrape series.

## Testing

- Data: `RunKind` classification for each rule and precedence; group order by book format; `MatchChoice` with an issue skips
  the issue step; corrected facts are written; per-field exclusions skip exactly those fields; Pause holds between books.
- App view models: filters and facet counts; group modes; issue preselection by number; one expanded row; the cover-match
  queue only hashes the selected run and the top three, and cancels; ✎ fix re-search; column choice persisted; summary
  actions; queue multi-select.
- Render tests (default, daylight, matrix) for each new view at 1366×768, plus the `XamlConsistencyLintTests` and theme lints;
  `avalonia-pro-max/review-checklist` per phase; an on-screen check by the user per phase. Hover and real popups can't be
  exercised headless (found during F10).

## Out of scope

Scoring rules, provider clients (beyond `EndYear`), the organizer and file-conflict dialogs, and the stale filename-proposal
cleanup in `LibraryFolderScanner` (audit F11).
