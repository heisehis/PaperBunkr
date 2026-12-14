# Scraper and organizer windows (slice 6b)

## Correction (2026-12-13, same day, after the user asked whether the most recent scraper changes were taken into account)

They were not, and this document was first written without them. The scrape flow was already redesigned in full by `2026-12-03-scraper-redesign-design.md` (with `2026-12-03-scraper-score-reasons-design.md`), built in four phases on 2026-12-03/04, committed in `825c284` on 2026-12-10, and **never seen on screen by the user**. Those views are `UserControl`s that the modal host (`modalHost.ShowAsync`) wraps in a `DialogCard`, so my earlier line "none uses `DialogCard` today" was misleading. The scrape-windows mock (`scrape-mock.html`) was drawn from the Preferences session's mock v2 and the view strings, not from that spec or the built views, so it **duplicates and in places contradicts a design that already exists**. Treat the mock as a theme-preset illustration only, not a layout.

What the 2026-12-03 spec already decides and this slice must not redo or contradict: XLarge (960) match screen and Check the changes, Large (760) summary and queue; seven columns (Series, Years, Issues, Publisher, Format, Cover, Match) plus a 240 px side pane with the run's cover and an issue list (book's issue preselected, replacing the separate issue dialog); Kind grouping (Same name, Similar names, Annuals and specials, Collected editions, Other-language reprints) with Likely and None; a Filters popup with facet counts and removable chips; reasons shown by expanding a row; lazy cover-match %; "fix" for number and year with re-score; list / grid toggle and a column picker; J / K, arrow expand and Enter as remappable scraper-scope actions; progress header with Pause and time left from the fourth book; Check the changes with per-book and per-field ticks; Scrape complete with Needs you (Review / Search again), folded Applied and Undo this run; Waiting for review multi-select with Skip and Never; series panel link card with Scrape series and Change match.

Differences between my mock and that spec (listed, not hidden): the mock omits the Cover column, the Filters popup and facet chips, the list/grid toggle, the column picker, the issue list preselection logic, the "Search again" action and reason chips, the time-left text, the per-field Now-struck-through styling and the keyboard hints' scraper scope; it invents the button labels "Use this match", "Apply N changes" and "Skip this comic" (the spec's primary is "Use {run} #{n}").

**Revised scope of this slice:** no layout redesign. After the user has looked at the existing windows on screen, this slice (a) lets the theme dialog presets reach them (frame, title treatment, scrim), (b) keeps them on the shared overlay family (menus, tooltips with shortcut hints, rings, empty states, skeletons), and (c) fixes whatever the on-screen look finds. Nothing is done to these windows before that look.

The three scraper files showing as modified in git (`OrganizeCoordinator.cs`, `ScrapeCoordinator.cs`, `SeriesScraperPanelView.axaml`) have one-line diffs only (the working-copy line-ending warning), not feature work.

## On-screen look (user screenshot of the match screen, 1366x768, 2026-12-13)

First time the 2026-12-03 match screen was seen. Findings, checked against `Scraper/ComicVineMatchReviewDialogView.axaml` and `Views/MainWindow.axaml`:

1. **Clipped footer.** "Skip this book", "Use Knull (2026) #1" and the key-hint line sit at the bottom edge, half cut, with a scrollbar down the dialog. Cause: the footer is `Grid.Row="5"` of the view's own content, which `NativePluginModalHost` puts inside the `DialogCard` body (`MainWindow.axaml` ~line 326), and the body scrolls; the table area is a fixed `Height="360"`. Needs the footer pinned (`DialogCard` Footer) and the table row to take the remaining height, so everything fits 1366x768 without scrolling.
2. **Two exits at the top.** The dialog's own close and the progress header's Cancel sit side by side.
3. **Column headers cut.** "Issues" and "Cover" are clipped ("Issue s").
4. **Match column.** Shows a raw score (112, 103) with a bar, not a percent; the first row's cover thumbnail is an empty dark square.
5. **Side pane.** Every issue title reads "Untitled"; the "Yours" chip crowds the row edge.
6. **Fields.** The source picker and search box use an underline-only style unlike the shared field family.
7. The match screen is hosted by the shared native-plugin modal host, so a change to the host also reaches plugin modals (coordinate).


### More screenshots (same day): progress, Check the changes, Scrape complete

- **Progress while the run is automatic (Knull #5, "Book 5 of 5", "4 applied", Pause, Cancel).** It is a modal card with an ✕ and a large empty body: the header of the match dialog showing alone. A modal over the Library during an unattended batch blocks the whole app, duplicates the Activity chip ("5/5" in the status bar), and leaves a band of empty card above and below the header. The 2026-12-03 spec described a header strip, not a blocking card. Needs a decision: non-modal strip (recommended) or a compact card with no empty body.
- **Check the changes.** Fits 1366x768 and the footer is pinned (it is the good one): books list with ticks and change counts, a Field / Now / After table, per-field ticks, "nothing is written until you apply", Apply nothing / Apply 11 changes. Gaps against the 12-03 spec: no thumbnails in the books list; the "Now" column reads "—" with no struck-through styling to look at.
- **Scrape complete.** The four count tiles run off the right edge of the card (the "skipped" tile has no right border, it is clipped); a band of empty card sits above the title (the ✕ row). "Needs you" is absent because nothing needs the user in this run, so that part is not seen.
- Remaining windows not yet seen on screen: Waiting for review, organize preview, file conflict, profile select, profile manager, series panel, issue picker (removed by the 12-03 spec when nothing calls it).

These are defects in already-built work, not theme work; they come first in Step 15b.

Original text of this document follows; read it with the correction above.

## Background

Added 2026-12-13 after the user asked about the scraper and organizer windows themselves (not the Preferences pages). The Preferences session's build record says "the scrape match/check/complete dialogs, Compare and the migration overlay keep their existing look", although its mock v2 designed them, so they were unowned. The user agreed (as recommended) that this session takes them. The Preferences mock v2 (`preferences-mock-src/deep.js`) is the design input; the new mock is `side-session-notes/.../scrape-mock.html` (also published privately). Where the mock and this document differ, this document wins.

Windows in scope (`src/Paperbunkr.App/Scraper/`, none uses `DialogCard` today): `ComicVineMatchReviewDialogView` (370 lines), `ComicVineIssueReviewDialogView`, `ScrapePreviewDialogView`, `ScrapeBatchSummaryDialogView`, `ScrapeReviewQueueDialogView`, `ScrapeBatchHeaderView`, `SeriesScraperPanelView`, `ProfileSelectDialogView`, `ProfileManagerView`, `OrganizePreviewDialogView`, `FileConflictDialogView`.

CE parity: nothing here changes match or score rules (`MatchScoreCalculator`), field handling, locked fields, undo, or organize logic. Layout, framing and clarity only.

## Design

All become `DialogCard`s (or, for the run header, a strip under the Library header) with the theme dialog presets:

- **Match screen (Large/XLarge):** source switch (Metron, ComicVine), search box, filters and chip, grouping (Kind, Likely, None), table with score bar and expandable reasons, side panel with cover, series info, cover-match pill and issue list; Fix opens issue # and year with Re-score; Skip and use-this-match actions.
- **Check the changes:** comic list with ticks, "series only" tag and change counts; field table Field / Now / After with ticks; Keep all, Keep none, Drop series-only; All fields / No fields; Space toggles the selected comic; Apply nothing / Apply N changes.
- **Scrape complete:** four counts (applied, no match, failed, skipped), "Needs you" list with Review, Applied collapsed, Undo this run, Done.
- **Waiting for review:** ticks, Clear, Skip, Never, per-row Never/Skip/Review, key hints, Close, Review all.
- **Run header:** current comic, "N of M", time left, applied and needs-you pills, Pause and Cancel.
- **Issue picker, profile select, organize preview, file conflict, series panel:** shared frame; organize preview shows will-move / already-in-place / cannot-organize counts and first files; conflict shows incoming vs already-there and a do-for-all tick with Skip, Rename, Replace.

Wording: keep the existing strings (Skip, Cancel, Re-score, Go Back, OK, Apply nothing, Undo this run, Done, Rename, Replace); strings I proposed (Use this match, Apply N changes, Skip this comic) must be reconciled with the real ones during the build.

## Files

The eleven views plus their code-behind and view models only where a count or summary text is needed; `Styles/Controls.axaml` gains a score-bar/table family only if missing. Collision: `Scraper/OrganizeCoordinator.cs`, `ScrapeCoordinator.cs` and `SeriesScraperPanelView.axaml` have uncommitted changes (another session); coordinate before editing.

## Testing

View model tests where text or counts are new; headless render of each window in default, Daylight and a tier-A theme and Reduced; keyboard tests for the queue and check dialogs (Enter, Delete, Space) in the real `MainWindow`; lint set (`DialogsUseDialogCard`). The user has never seen the current windows on screen, so every one needs an on-screen look after the build.

## Parity checklist (all not built)

| # | Mock element | App implementation | Status |
|---|---|---|---|
| 1 | Match screen with score bars, reasons, side panel | `ComicVineMatchReviewDialogView` | not built |
| 2 | Check the changes diff | `ScrapePreviewDialogView` | not built |
| 3 | Scrape complete | `ScrapeBatchSummaryDialogView` | not built |
| 4 | Waiting for review | `ScrapeReviewQueueDialogView` | not built |
| 5 | Run header strip | `ScrapeBatchHeaderView` | not built |
| 6 | Issue picker | `ComicVineIssueReviewDialogView` | not built |
| 7 | Profile select | `ProfileSelectDialogView` | not built |
| 8 | Organize preview | `OrganizePreviewDialogView` | not built |
| 9 | File conflict | `FileConflictDialogView` | not built |
| 10 | Series scraper panel | `SeriesScraperPanelView` | not built |
| 11 | Profile manager | `ProfileManagerView` | not designed in this mock (248 lines; needs its own look) |

Differences from the mock: all data invented; some button wording proposed; only row select and ticks interactive; checked in headless Chrome for Default match screen, Arcade check, Matrix run header, Newsprint match, Blueprint organize, Screentone queue (the other windows and themes were not looked at).
