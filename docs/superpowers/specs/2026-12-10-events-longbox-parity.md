# Events mock parity checklist

Source: https://claude.ai/artifact/K6KgcEtHdG9Z64MawmgMBB. Status: `done` built and seen in a render or proven by a test,
`built` built but not yet seen, `todo`, `differs` (reason given).

| # | Item in the mock | Status |
|---|---|---|
| 1 | Display title "Events"; rail item renamed; no contextual sidebar | differs: titled "Continuity" at the user\'s request |
| 2 | Events / Continuities switch with sliding thumb | built (thumb slide not capturable headless) |
| 3 | Command box button | done |
| 4 | Review button with count badge | done |
| 5 | View menu: cover size, missing issues, theme | built |
| 6 | New button; New / Edit dialog (basics, source, review) | done: New/Edit dialog rebuilt one for one with the mock (step chips, Event/Continuity cards, type chips, source and review steps with cover strip) |
| 7 | Overflow: refresh, check story events, check Metron, smart fill many, surprise | done |
| 8 | "?" shortcut sheet | done |
| 9 | All button and chip rail: dot, counts, pinned first, chosen dot turns, scroll chevron | done |
| 10 | Wall: search, type filter, sort, three groups, New tile | done |
| 11 | Wall tiles: cover art, name, meta, own Weave shape, progress bar, hover redraw | done |
| 12 | Stage: halftone, rays, giant year, event colour | done |
| 13 | Stage: playhead cover that wipes, number, "Up next" | done |
| 14 | Stage: type, publisher, continuity link, attention chips | done |
| 15 | Name: click or F2 to rename | built |
| 16 | Read count and hours left | done |
| 17 | Weave: strands, thread, gold to next unread, flow, halo, node shapes, missing dashed | done |
| 18 | Weave: scrub by pointer and keys, click for details, double click to read | built |
| 19 | Weave: series name isolates the series | built |
| 20 | Weave follows the hovered card | built |
| 21 | Replay the story | built |
| 22 | Continue, Add issues, Smart fill, About, Manage | built |
| 23 | Before / Then events | done |
| 24 | Thin stage on Map and Timeline | done |
| 25 | Slim bar on scroll | built |
| 26 | Tabs with sliding underline | done |
| 27 | Filters with counts | done |
| 28 | Layout: Beats | done |
| 29 | Layout: Covers in Opening / The middle / Endgame | done |
| 30 | Layout: Rows | done |
| 31 | Cards: number, read dim and tick, progress bar, series stripe, role chip, suggested role | done |
| 32 | Card hover: art pushes in, accent corner, Read and details; no tilt | built |
| 33 | Missing cards with Add to Wanted | done |
| 34 | Select and the selection bar: Read, Mark read, role, reading list, remove, clear | done |
| 35 | Drag to reorder | built |
| 36 | Issue panel | done |
| 37 | Add issues panel | done |
| 38 | Connected stories with tiles; connect an event | built |
| 39 | "Might belong here" with Add and Dismiss; dismissed list | built |
| 40 | Continuity stage: years river, bridges, hover cover | done |
| 41 | Continuity Story: events in order, links, open its map, make a reading list | built |
| 42 | Continuity Series: runs, order, drag, remove, note | differs: Series section keeps the old poster tiles with their order, drag, remove and note actions, not drawn as runs |
| 43 | Key characters and teams | done |
| 44 | Add series; find series on Metron; compare and merge | done: Metron series browser is now a dialog; Compare & merge is a three-column dialog with covers |
| 45 | Review: tabs, cover strips, accept / dismiss, A and D, checks with progress | built |
| 46 | Smart fill and Compare dialogs | done: Smart fill rebuilt as the mock sheet (fill rows, change history, footer actions) |
| 47 | Delete with Undo | done |
| 48 | Pin an event | built |
| 49 | Map toolbar: one row, Show menu, active filter chips, gaps, next unread, more | done |
| 50 | Map overview strip, ruler, rail, zoom looks, Fit | built |
| 51 | Matrix with phases, expand, covers | built |
| 52 | List with jump bar and sections | built |
| 53 | Atlas | built |
| 54 | Series roll call | built |
| 55 | Inspector floating or pinned | built |
| 56 | Maximize | built |
| 57 | Command box entries for events | done |
| 58 | Keys | built |
| 59 | Toasts with Undo | built |
| 60 | Reduced motion | built |
| 61 | Light theme | done |
| 62 | Nothing clipped at 1366x768 | done |
| 63 | Empty state | built |

## 2026-12-11 second pass, against a copy of a real library

Found missing or weak and now fixed: the key-hint bar; tabs, filters and layout on one row; capitals and slash marks on display
headings; a stronger stage colour; the zoom slider drawn in the accent colour instead of blue; staggered event names on the continuity
river; filters hidden on Map and Timeline. Not in the mock, added because real data needed it: an event that follows one series is
drawn as a winding road carrying its issue covers (a flat line before), and a continuity with no events shows its series and a cover
under the stage instead of an empty page.

## 2026-12-11 navigation change

The user asked for the screen to stay **Continuity** (its name before this redesign) and for no extra rail pages. Where this document
says the screen is renamed "Events", read "Continuity". The rail item and title are "Continuity"; the switch reads
**Continuities | Events | Cast**, Continuities first and the default; the separate Cast rail item is gone and the Cast screen
([character-longbox](2026-12-10-character-longbox-redesign-design.md)) shows inside this screen. The command box, shortcuts and
breadcrumbs still reach the Cast, and Preferences lists the shortcuts under "Continuity".

## 2026-12-12 dialogs

New/Edit, Smart fill, Compare & merge and the new Metron series dialog use DialogCard with display titles in capitals, step chips,
kind cards, hit rows with covers and the slash-mark overline, checked in headless renders in the dark and Daylight themes. The
inline Add series panel stays a panel in the page, restyled as a card.
