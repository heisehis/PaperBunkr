# Insights Longbox parity checklist

Mark an item only after seeing it work in a test or a render. E = existed before, N = new in the mock.

Ticked items were exercised by a test or seen in a headless render on 2026-12-11. Renders have no cover art, no real library and no pointer, so
hover, covers and motion still need a look in the app. Unticked items are built but were not exercised: plugin widgets, poster export, the goal
dialog's new buttons on screen, community chart with data, library growth and burn-down with data, reduced motion.

Differences from the mock: charts and spines do not grow in on entry (the design language forbids chart sweeps), and donut legends only
highlight their slice instead of opening the Library.

## Header and keys
- [ ] E Tabs Today, Trends, History, Recap with sliding underline; Ctrl+PageUp/Down and controller bumpers
- [x] N One header row; per-tab controls on the right
- [x] N Command box button and Ctrl+K, with Insights commands
- [x] N Keyboard help dialog
- [x] N 1–4, `[` `]`, `G`, `/`, `Del`; listed in Preferences > Keyboard Shortcuts
- [ ] E F5 refresh; focus reclaim and arrow movement

## Today
- [x] N Stage headline: month pages, change against last month, today
- [x] N Day streak, finished in span, pages a day
- [ ] E Hero goal with ring and states (on track, behind, completed, missed)
- [x] N Shelf of days: 60 / 120 / Year, colours, today outline, hover, legend, arrow keys
- [x] N Day drawer: items, pages, finished, covers, read button, previous/next day, Esc
- [ ] E Continue spotlight and action; recommendation fallback when nothing to continue
- [ ] E Other in-progress series, with drop-off age in the tooltip
- [ ] E Add goal; other goals; delete goal; past goals expand/collapse; renew
- [ ] E Almost done, Dive in (with counts), Because you finished, Drop-off watch, "more" for long shelves
- [x] E Nothing-needs-attention and nothing-yet states
- [x] E Collection health line, rows, open series
- [x] N Owned/missing slot strip per run
- [x] N Want / Track
- [ ] E Plugin Insights widgets

## Trends · Activity
- [x] E Range 30d / 90d / 12mo / All
- [x] E Read all time (pages, series), day streak (best), finish streak (best)
- [x] E Finished in range, Avg to finish, Pace, each with change and sparkline
- [x] E Activity heatmap; N month/day labels, legend, hover, click
- [x] E Rhythm grid, peak sentence, session length bars, typical session, coverage
- [x] E Reading pace chart with hover
- [ ] E Backlog burn-down, Comics / Books / All, projection, status text, empty state
- [ ] E Library growth, Issues / Series, hover cursor
- [ ] E Highest rated, Most reread, Longest journey, Fastest completion, Plan to read, Zero progress; N covers and opening them
- [x] E Estimated-pages / backfill note (as "How these are counted")

## Trends · Composition
- [x] E Reading state donut + legend, linked hover
- [x] E Media type donut + legend
- [x] E Score distribution, ramp colours, value labels, empty
- [x] E Content rating donut + legend with bars
- [x] E Publication year with hover, empty
- [x] E Where you stop: Publisher / Genre / Type, summary, bars open Library, stall bars, note, empty
- [x] E Storage: total, sub line, by type, by publisher, largest (opens series), reclaimable, Review duplicates, empty

## Trends · Top lists
- [x] E Top genres, tags (open Library filter)
- [x] E Publishers with logos, authors, artists (open creator), empty states
- [x] E You love these: Authors / Artists / Publishers, empty
- [ ] E You vs community: scatter with diagonal and hover, higher/lower lists, fetch with progress, coverage, empty

## History
- [x] E Search, All / Comics / Manga / Books, clear all with confirm
- [x] E Day headers; N series count
- [x] E Rows: cover (issue, book, gone), title, subtitle, tags, resume / read next / Open
- [ ] E Context menu: resume, open series/book, remove; N menu button
- [x] N Undo for remove and clear
- [x] E Milestones: summary, show/hide, earned, locked with progress, backfill note; N right column
- [x] E Empty and no-match states
- [x] E Long history stays virtualized and keeps keyboard focus

## Recap
- [x] E Year options; nine tiles with covers
- [ ] E Export poster 1080×1920, failure alert
- [x] N Live poster preview
- [x] N Play my year (Back, Next, arrows, Esc)
- [x] N Visible all of December, "so far"

## Goal dialog
- [ ] E Count / Finish with description; Issues / Pages; target; period (year, month, custom dates, no deadline)
- [ ] E Scope rows (kind, value with suggestions, remove, add), whole-library line, distinct checkbox, title, Create/Cancel
- [ ] E Renew prefills; "Set a goal" from reading lists and collections still works

## Everywhere
- [x] Empty library shows every empty state, no blank cards
- [ ] Default and Daylight look finished; nothing clipped at 1366×768
- [ ] Reduced motion respected
