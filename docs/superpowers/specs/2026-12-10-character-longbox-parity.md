# Character pages Longbox: parity checklist

Checked means proved by a test, a headless render, a scan or the build, as noted. Unchecked items are in the code but nothing has proved them.
Merge data rules are proved by `EntityCastDataTests`. Nothing here has been seen in the running app yet. How hover, tilt, the flip and the fan spread feel, the Ctrl+K panel, and a real
Metron response can only be judged on screen.

## Existing features that must survive

- [x] Opens from Detail credit/character/team/location chips and their context menu (test)
- [x] Opens from the reader info panel, Events/Continuity key entities, Insights creators (test)
- [x] Back and history (including continuity id) return to the same tab and scroll (test)
- [x] Continuity filter: segments, picker above 5 choices, counts (test)
- [x] Creator role filter (test)
- [x] Publisher imprint filter (test)
- [x] Continue picks the first unread in the filter; Read in order queues in order (test)
- [x] Save as reading list (and its error notice) (test)
- [x] Show in Library (test)
- [x] Open on the map (character, team; events) (test)
- [x] Change image from a cover or a file; Reset image (test)
- [x] Refresh profile; F5 (test)
- [x] "No source" and "couldn't fetch" profile notes (test)
- [x] Description More/Less (test)
- [x] Empty state, loading state, error message (test)
- [x] Often appears with / Who's been here / Often works with (test)
- [x] Creator runs: read and save a run (test)
- [x] Events list and "all events" (test)
- [x] Series posters with read progress (render)
- [x] Year chart (publisher: By year) (test)
- [x] Publisher continuities and top characters (test)
- [x] Tile and row context menus (test)
- [x] Tab stepping with bumpers and Ctrl+PageUp/PageDown (test)
- [x] Large lists stay virtualized (test)
- [x] Continuity screen key entity tiles still look and work right (render)
- [x] Plugin or command box entry points that name an entity (test)

## Mock: shell and stage

- [x] Header: back, breadcrumb (middle opens the Cast), command box, View, shortcuts (render)
- [x] Collector card: portrait, name plate, publisher (render)
- [x] Two fanned covers that spread on hover (test)
- [x] Pointer tilt and sheen (test)
- [x] Flip by click and F; back with facts and counts (test)
- [x] Wide card (location), square card (creator), mark (publisher) (render)
- [x] Overline, display name, aliases, bio with More only on overflow (render)
- [x] Primary action per type with the next issue named (test)
- [x] Pin / Pinned (test)
- [x] Save as reading list, Show in Library, Manage (render)
- [x] Continuity / role segments (render)
- [x] Read ring (render)
- [x] "N of M on your shelf" bar opens Not on shelf (render)
- [x] Collage and tint (test)
- [x] Facts row: first appearance ("Earliest on Metron" without a key) (render)
- [x] Facts row: created by, teams, powers, members, most seen here, created (render)
- [x] "+N" overflow flips the card (test)
- [x] Sticky tabs with underline and counts; mini portrait, name, Continue when stuck (render)

## Mock: tabs

- [x] Timeline: year columns, fan spread, read ticks, progress, Up next (render)
- [x] Timeline: "+N missing" slots, gap years, year read counts (test)
- [x] Show what's missing toggle (test)
- [x] Arrows walk the timeline, Enter reads (test)
- [x] One-issue prompt with "See what's missing" (test)
- [x] Related strip under the story with "See the web" (render)
- [x] Appearances: three sorts (render)
- [x] Unread only (test)
- [x] Starring role (test)
- [x] Search these issues, result count, empty message (test)
- [x] Connections graph with animated edges, weights and portraits (render)
- [x] Everyone / Allies / Enemies and legend (render)
- [x] Shared issues panel: Open, Read these, issue rows (test)
- [x] Series grid; publisher imprint chips (render)
- [x] Events rows with read counts (test)
- [x] Not on shelf: four filters, Check again, checked date, still-loading note (render)
- [x] Not on shelf: add/remove per cover, Wanted state, empty message (test)
- [x] Want all with count, 50 cap, series added unfollowed (test)
- [x] Publisher: Continuities, Characters, By year (test)

## Mock: the Cast

- [x] Rail item (build)
- [x] Characters / Teams / Creators / Locations (render)
- [x] Pinned row, then Everyone with count (test)
- [x] Find box and no-match message (test)
- [x] Sort: most appearances, name, recently read (test)
- [x] Card hover and pin badge (test)
- [x] Command box finds characters, teams, creators and "the Cast" (test)

## Mock: menus, dialogs, keys

- [x] Manage: change image, reset, refresh, edit, merge, unmerge, map, view on Metron (test)
- [x] View menu: facts row, missing on timeline, spoiler-safe bio (test)
- [x] Context menus: tile, issue, missing issue, series, event (test)
- [x] Not this character, with Undo (test)
- [x] Change image dialog (test)
- [x] Edit details dialog, edits kept across refresh, Use fetched values (test)
- [x] Merge dialog with preview; merged name stays merged after a rescan; Unmerge (render)
- [x] Spoiler-safe bio gate and Show (test)
- [x] Shortcuts dialog (test)
- [x] Keys: R F P E U / Ctrl+F 1-6 ] [ C W F5 (test)
- [x] Preferences > Keyboard Shortcuts lists the new actions (test)
- [x] Controller: focus reaches card, facts, tabs, timeline, graph (test)

## Looks and checks

- [x] 1366x768, nav rail expanded and collapsed (render)
- [x] Default, Daylight, Matrix (render)
- [x] Reduced motion (test)
- [x] Without a ComicVine key; with Metron unreachable (test)
- [x] A character with one appearance; one with 1,000 (test)
- [x] XAML lint set green (test)
- [x] No code comments in the diff (scan)
- [x] Built into `src/Paperbunkr.App/bin/Debug` (build)

## 2026-12-11 navigation change

The Cast no longer has its own rail item or screen title. It is the third choice of the switch on the Continuity screen
(Continuities | Events | Cast); the command box, shortcuts and breadcrumbs still lead to it. Rail and title items above that say
otherwise are superseded.
