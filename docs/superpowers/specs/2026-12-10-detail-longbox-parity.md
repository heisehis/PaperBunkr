# Detail Longbox parity checklist

Status: `todo`, `built` (built, not yet seen in a render), `done` (seen in a render or covered by a test), `differs` (reason given).
"Old" rows are features that exist today and must survive.

## Header and stage

| # | Item | Kind | Status |
|---|---|---|---|
| 1 | Back button and "Library / Series" crumb | old | done |
| 2 | Command box button and Ctrl+K with this screen's issues and commands | new | done |
| 3 | View menu: view mode, cover size, saved layouts, save/edit layouts, list options, captions | new | built |
| 4 | Overflow menu: mark all read/unread, edit series, series cover, show in Explorer, find relations, missing | new | built |
| 5 | Shortcut sheet | new | built |
| 6 | Stage cover with colour wash, hover tilt, click to change cover | new | built |
| 7 | Cover flight into the stage from Library (shared element) | old | built |
| 8 | Publisher mark, year, format line; native title | old | done |
| 9 | Title; synopsis with More; provider attribution | old | done |
| 10 | Reading status picker | old | done |
| 11 | Content type picker and Undo | old | done |
| 12 | Needs review chip (manga) | old | built |
| 13 | Meta badges: status, age rating, language, counts, special marks | old | done |
| 14 | Resume button (continue / re-read / read issue) | old | done |
| 15 | Mark all read | new | built |
| 16 | Edit / Edit issue / Edit N issues / Edit series | old | done |
| 17 | Change cover flyout; hidden for remote series | old | built |
| 18 | Progress ring, time left, missing count | new | done |
| 19 | Tracker progress | new | built |
| 20 | Picked issue morphs the stage with "back to series" | old | done |
| 21 | Series accent colour from cover (cosmetic setting) | old | built |

## Credits and tags

| # | Item | Kind | Status |
|---|---|---|---|
| 22 | Collapsed four columns with "+N more" | new | done |
| 23 | Expand in place; "See all in Details" | new | done |
| 24 | Creator, character, team, location chips with pictures, opening their page | old | built |
| 25 | Genre and tag chips searching the library; weight reweight menu | old | built |
| 26 | Weight marks and weight filter | new | done |
| 27 | Category columns and sub-groups | new | done |
| 28 | Spoiler blur and toggle | new | done |
| 29 | Hidden junk (CVDB) tags with reveal | old | built |
| 30 | Virtual tags | old | built |
| 31 | Follows the picked issue | old | done |

## Issues and chapters

| # | Item | Kind | Status |
|---|---|---|---|
| 32 | Sticky tab bar with sliding underline, counts and mini resume | new | done |
| 33 | Poster view with captions from list options, edition ribbon, status marks | old | done |
| 34 | Next up, read tick, progress bar, hover actions, select box | new | done |
| 35 | List view with movable, resizable columns | old | built |
| 36 | Card view with its actions | old | built |
| 37 | Group by none, arcs, creator runs, others; sort | old | done |
| 38 | Section header: progress, Read this arc/run, Save as reading list | old | built |
| 39 | Click, Ctrl/Shift selection, double-click and Enter to open, arrow navigation | old | built |
| 40 | Selection bar | new | done |
| 41 | Issue context menu incl. plugins | old | built |
| 42 | Specials tab in all three views | old | built |
| 43 | Missing issues: provider search, sort, results, This one, Show more | old | built |
| 44 | Missing issues tracked: Follow, Refresh, Request all with confirm, Request, I have this, messages | old | built |
| 45 | Chapter filters and sort chips with direction | old | built |
| 46 | Chapter grouping and volume blocks with cover and progress | new | done |
| 47 | Chapter columns, NEW, bookmark, missing, progress line, context menu | old | built |
| 48 | Missing chapters: expand, Check MangaDex, map and clear mapping | old | built |

## Other tabs

| # | Item | Kind | Status |
|---|---|---|---|
| 49 | Related rail, suggestions accept/dismiss, add with relation type, remove | old | built |
| 50 | Not in your library chips with source link | old | built |
| 51 | Same continuity, same collection, event rows, show all, other events, more like this | old | built |
| 52 | Continuities add/create/remove/open, Look up on Metron | old | built |
| 53 | Collections add/create/remove | old | built |
| 54 | Find relations | old | built |
| 55 | Details: publisher, reading mode, series fit, auto-rotate, profile with Clear | old | done |
| 56 | Details: credits by role, additional details with links, full tag panel | old | done |
| 57 | Sources: link metadata, tiers, apply cover, unlink | old | built |
| 58 | Sources: trackers link, sync, errors, per-link progress, score, finish date, push, use score | old | built |
| 59 | Sources: plugin scraper view replaces the default | old | done |
| 60 | Activity timeline | old | built |
| 61 | Plugins tab panels and views | old | built |

## Keys, dialogs, motion

| # | Item | Kind | Status |
|---|---|---|---|
| 62 | R, M, X, E, Space, V, 1-7, list options, save layout; remappable | new | built; Space (peek) differs: not added, Space already picks the focused cover |
| 63 | Back, Ctrl+Enter, Ctrl+I, tab stepping, controller | old | built |
| 64 | Edit issue dialog restyled, every field | old | differs: layout unchanged; the dialog already takes the Longbox theme (seen in a render) |
| 65 | Bulk edit restyled, every field | old | differs: layout unchanged; takes the theme, not re-rendered |
| 66 | Edit series restyled, all seven tabs | old | differs: layout unchanged; takes the theme (seen in a render, first tab) |
| 67 | Detail list options restyled | old | differs: layout unchanged; takes the theme, not re-rendered |
| 68 | Cover picker restyled, four tabs | old | differs: layout unchanged; takes the theme, not re-rendered |
| 69 | Quick rate restyled | old | differs: layout unchanged; takes the theme, not re-rendered |
| 70 | Entrance and hover motion; Reduced respected; nothing clipped | new | built |
