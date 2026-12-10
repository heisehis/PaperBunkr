# Scraper search audit — "Avengers (2027)" not found (2026-12-03)

## Symptom

Scraping `D:\…\Comics\Avengers (2026)\Avengers #01.cbz` (issue 10483) found no usable match on either ComicVine
or Metron. The new run never appeared near the top, and on ComicVine it did not appear in the review dialog at all.

## What actually happened

Both services **do** return the run when searched by name. Probed live with the app's own adapter
(`ScrapeComicVineAdapter`, `searchVolumesFirst: true`, the same as `ScrapeCoordinator`):

| Source    | Volume | Start year | Returned by name search? | Rank before fix |
|-----------|--------|-----------:|--------------------------|----------------:|
| ComicVine | 177871 "Avengers" | 2027 | yes (400 candidates) | **#400 of 400** (score −394.99) |
| Metron    | 17270 "Avengers"  | 2027 | yes (100 candidates) | **#99 of 100** (score −394.99) |

Issue #1 went on sale **2026-11-04** with a cover date of **2027-01-01** (both sources agree). Both services date a
series by its first cover date, so the run starts in 2027. The book's year in the library is **2026**: the
filename parser accepted it from the folder name `Avengers (2026)` and it was written back to ComicInfo.xml
with no month.

`MatchScoreCalculator.YearScore` (ported from Comic Vine Scraper's `matchscore.py`) treats "series starts
after the book's year" as impossible and subtracts 500. So the right run scored −395 against ~105 for every
older "Avengers" volume. On ComicVine it then fell outside `ScrapeSettings.MaxSearchResults` (100), so the review
dialog never listed it. Typing "Avengers (2027)" in the dialog did not help: the year was stripped from the query
and scoring still used the book's 2026.

The pattern is general. Any book from a run that launched in Sep–Dec, carrying a next-year cover date but filed
or tagged by its on-sale year, is pushed to the bottom the same way.

## Fixed

1. **Cover-date lead (root cause).** `MatchScoreCalculator.YearScore` now penalises a series only when it starts
   more than `CoverDateLeadYears` (1) after the book's year. *Deliberate deviation* from `matchscore.py`, which
   assumes ComicRack's convention that Year is the cover year. Paperbunkr also takes years from folder names and
   from on-sale dates. The −500 still applies to a series two or more years later.
2. **A year typed in the review search is used.** In `ScrapeOrchestrator`'s `SearchAndRank`, a query other than the
   library series name that contains `(YYYY)` now scores, and runs the issue-first search, with that year. The
   automatic first search is unchanged.
3. **ComicVine issue-first window.** `ComicVineClient.FindSeriesByIssueAsync` filtered `cover_date` to the book's
   calendar year, so a cover date of next January was always out of range. It now runs to March 31 of the next year.

After the fix, the same live probe ranks the new run **#1 on both** (score 105.01, ahead of Avengers 2023 at 104.97
on ComicVine and Avengers 2018 at 104.92 on Metron).

Tests: `MatchScoreCalculatorTests` (2 new), `ScrapeOrchestratorTests.A_year_typed_into_the_review_search_is_used_to_rank_the_results`,
`ComicVineClientTests.FindSeriesByIssue_ReachesIssuesCoverDatedEarlyTheFollowingYear`. Scraper classes: 151/151 pass.

### Follow-up the same day: F5 and F8 fixed

- **F5.** Measured live: Metron's series name search is alphabetical, 100 per page. The main *Spider-Man* series
  sat at positions 174–179 of 350 and the main *X-Men* at 153–160 of 342. Stopping after the first page meant the
  name search could never return them. `MetronClient.SearchVolumesAsync` now reads every page, up to 10 (1,000
  series), and when trimming to `maxResults` it keeps exact-title matches (`TitleNormalizer.NamesMatch`) first,
  then the rest by issue count. Cost: a broad name takes 3–5 requests instead of 1, cached per query by
  `ProviderCache`. After the fix the live probe ranks Spider-Man (2022) and X-Men (2024) first.
- **F8.** `MaxSearchResults` still keeps the top N by score, then appends any candidate past the cut whose title
  exactly matches the search, still in score order. A heavily penalised exact title now shows at the end of the
  dialog instead of vanishing. `MaxSearchResults_caps_the_number_of_candidates_considered` now uses two
  different titles, since two exact titles are deliberately both kept.

Tests: `MetronClientTests.SearchVolumes_ReadsPastTheCap_AndKeepsTheExactTitleThatSortsLate`,
`ScrapeOrchestratorTests.The_result_cap_keeps_an_exact_title_that_scored_below_it_at_the_end_of_the_list`.
193/193 scraper and Metron client tests pass, plus 59/59 in the other Metron-backed classes.

### Follow-up the same day: F10 fixed

The review dialog showed a bare score, so a same-name run at −395 looked like a scoring bug rather than "this book's year
says it can't be in this run". Spec: `docs/superpowers/specs/2026-12-03-scraper-score-reasons-design.md` (plan alongside).

- `MatchScoreCalculator.Explain` returns a `MatchScore` with one `ScoreReason` per term. `Compute` is `Explain(...).Total`,
  unchanged to the last digit, and a sweep test checks it.
- `SearchAndRankDelegate` returns a `RankedSearch` (a list of `ScoredVolume` plus the book label and the year scored against).
  The format agreement is a `Format` reason.
- The dialog shows "Scored as Avengers #30 · 2024". Runs that fail the issue or year rule sit under an "Unlikely for this
  book" group header in muted text. Hovering a score lists its reasons with signed points (red penalties, green gains), and
  the same text is the score's `AutomationProperties.HelpText`.
- Grouping uses `DataGridCollectionView` + `DataGridPathGroupDescription`. The likely group's header is hidden by a
  `DataGridRowGroupHeader` style bound to an empty key; tested headless, it takes no space. The column bindings need
  `x:DataType` because the collection view is untyped.

Tests: 235/235 Data scraper classes, 102/102 App (dialog view models, scraper, the new render test, and the 28 design lints).
Rendered in default, daylight and matrix.

Known limits: the breakdown is hover-only for sighted keyboard users. In Matrix, normal rows use the DataGrid's default white
text (that predates this change), so muted green unlikely rows read closer to the bright green selected row than to the rest.

### Follow-up: a book scored as "#2025" (F11, scraper side fixed)

The user's first look at F10 showed every Batman run under "Unlikely" because the scraper read
`Batman (2027)\Batman #01 - Men of Vision.cbz` as **#2025, year 2026**. Those values were accepted `FilenameParser` proposals
from an **older name** of the file. `ComicNameInfo` on the current name gives #1 and no year. `ResolveEffectiveNumberAndYearAsync`
used them because the book had no number of its own yet. Library-wide: 124 number and 77 year filename proposals disagree with
their file's current name, none in use at the time of checking.

- Fixed in the scraper: a `FilenameParser` proposal that contradicts a fresh parse of the current file name is ignored, and
  the fresh parse is used instead (`ScrapeOrchestratorTests.A_filename_proposal_from_an_older_name_of_the_file_is_ignored`).
- **Not fixed:** `LibraryFolderScanner` never refreshes filename proposals after a rename or move, so stale ones stay in the
  database and can surface anywhere else proposals are read.

Also from that screenshot: the score tooltip did not open in the real app (it opened programmatically in headless tests), and
the Score column was clipped. The tooltip moved to the whole row, built per row on `LoadingRow`; Series and Publisher became
star columns (Publisher `MinWidth` 96). The tooltip still needs an on-screen check: headless tests cannot fire hover tooltips at
all, which a plain-button control test confirmed.

### Follow-up 2026-12-04: the redesigned scraper was too slow (F12, fixed)

After redesign phases 1–4 the user reported the scraper had become "too slow". There were three causes. All of them
spent Metron's request budget, which is 18 requests a minute through `MetronHttp.Handler`.

- **Cover % for runs the user never looked at.** For every book, the match screen worked out a cover match for the
  selected run and the top three likely runs. For each of those runs it called `FindIssueSummaryAsync`, which loads that
  run's whole issue list: Batman (1940) is about 8 pages. That came to about 11 extra requests a book, roughly 35 s of
  rate-limit wait. The queue also kept running after the dialog closed. Now only the selected run gets a cover %, from the
  issue already loaded for its side pane, so it costs no extra requests. Confirm and Skip cancel the issue load, the cover
  lookup and the cover match.
- **Every run passed over during arrowing loaded its issue list.** A selection change now waits 300 ms
  (`IssueLoadSettle`) before it loads, and a newer selection cancels the older load. The coordinator passes the
  cancellation token to `ScrapeOrchestrator.LoadIssuesAsync`. The first selection when the screen opens still loads at once.
- **Metron name search read up to 10 pages.** Results are alphabetical, so `MetronClient.SearchVolumesAsync` now stops at
  either of two points: once a page ends past the exact titles it has already seen, or when a whole page sorts beyond the
  query and the query was never seen. "Batman" now takes one request instead of up to ten. The two late-sorting cases that
  needed more than one page (Spider-Man, X-Men) still read them.

Tests: `MetronClientTests.SearchVolumes_StopsOnceThePageHasMovedPastTheExactTitles` and
`SearchVolumes_StopsWhenAPageStartsBeyondTheTitleWithoutHavingSeenIt`; `MatchScreenViewModelTests.Cover_matches_are_worked_out_for_the_selected_run_only`,
`Moving_through_runs_quickly_only_loads_the_run_the_selection_settles_on` and
`Closing_the_screen_cancels_the_issue_load_still_running`. The speed-up has not been timed in the real app.

### Follow-up 2026-12-04: "Metron search has become worse" (F13, fixed)

The user's example: *Miles Morales: Marvel Tales* (2021) showed "No matches found". A live check showed this is not a
regression from the early stop. Metron has **no series by that name**: `series/?name=` returns 0, and so does
`issue/?series_name=…&number=1`. The search before today would also have come back empty. It also wasted a request:
for Metron the adapter's "fuzzy" fallback is `SearchVolumesAsync` again on the same query. And the empty answer was
cached for a day.

- When the full name finds nothing on Metron, `ScrapeComicVineAdapter.SearchVolumesAsync` now searches the same name
  variants ComicVine already used: the name without "The", then each side of the colon. It merges what they find and
  never repeats the same query. For this book that gives the Miles Morales runs plus the Marvel Tales runs to browse.
- Empty search results are no longer cached, and the cache key moved to `v4|`, which drops empty answers already cached.
- The match screen says when no run has the name searched for ("Metron has no run called "…". These are the closest
  names."), and gives a clearer message when there are no results at all.

Test: `ScrapeSpeedCoreTests.Metron_with_no_series_of_that_name_searches_each_side_of_the_colon_and_skips_the_repeat_search`.

### Follow-up 2026-12-04: "still slow" (F14, partly fixed, measured)

Measured with a headless probe that ran the real orchestrator against live Metron, using a copy of the user's database, a
fresh cache and the user's own settings. It logged every HTTP request through the `System.Net.Http` EventSource.

- **The engine is not the slow part.** For the first book of a series it took 6–8 Metron requests (series search,
  issue-first search, issue list, issue, series) plus the ComicVine fill, about 12–15 s. Each later book in the same
  series took about 1.5–1.7 s: one Metron issue request plus one ComicVine fill request. The user has "Fill blanks from
  ComicVine" on, which costs 1–2 s a book. Its patience is capped at 10 s, after which it gives up for the rest of the run.
- **Match screen, measured headlessly (Debug build, 100 runs):** opening took about 0.45 s once warm (2.3 s cold), and
  a new search or grouping change took 0.35–0.8 s. The DataGrid processed one change per row: a clear, then 100 adds,
  each one regrouped. `MatchCandidateCollection.ReplaceAll` now raises a single reset, and the group description is kept
  when it doesn't change. A new search now takes 11–29 ms and a grouping change 80–140 ms.
- The app froze twice during scrapes that morning (05:11, 05:40; the freeze watchdog reported 10–12 s), but the
  `dotnet-stack` captures were empty, so the cause is unknown.
- **Diagnostics:** every interactive scrape now writes a line like `Scrape timing: N book steps in X s - W s working,
  U s waiting on you; slowest "…" S s working` to `startup.log` (`ScrapeTiming`). Read that line before guessing again.

## Found, not fixed

| # | Where | Finding | Impact |
|---|-------|---------|--------|
| F4 | `ComicVineClient.FindSeriesByIssueAsync` | Filters only by issue number and date, across all of ComicVine, then reads 3 pages (300 issues) and matches names client-side. For `#1` there are far more than 300 issues in a 15-month window (every TPB is a #1). It returned **0** for this book even with the wider window. | The issue-first fallback is close to useless for low issue numbers. The name search carries it. |
| F6 | `MetronClient.FindSeriesByIssueAsync` | Ignores the year and returns series with no publisher or issue count, so `BookScore` gives each one the full 100. Added 200 candidates here. | Pads the list with plausible-looking noise. |
| F7 | `ComicVineClient.SearchVolumesBothEndsAsync` | Fetches the first 200 and last 200 of the name matches (default id order) and skips the middle. "Avengers" has more than 400. | New runs sit at the end, so they are safe. Mid-era volumes can be missed. |
| F9 | Filename parser | A Mylar-style folder year (`Series (YYYY)`, the series start year) becomes the issue's Year proposal and is auto-accepted. | Feeds the year mismatch above. The cover-date tolerance absorbs a one-year gap only. |
