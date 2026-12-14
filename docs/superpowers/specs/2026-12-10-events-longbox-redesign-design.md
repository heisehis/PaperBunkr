# Events redesign "Longbox"

## Background

The Events screen (the rail item labelled "Continuity") was audited at 4/10: the reading order was a text list with 42 px covers, it sat
below a tall header, browsing needed a sidebar with no search or progress, and the map carried about twenty toolbar controls.
Design reference, a clickable mock the user approved on 2026-12-10: https://claude.ai/artifact/K6KgcEtHdG9Z64MawmgMBB.
Where the mock and this document differ, this document wins. It follows the Library and Smart Lists Longbox specs of the same date.

## Decisions (approved as recommended)

1. Events and continuities are one screen, titled **Events**, with an Events | Continuities switch.
2. The contextual sidebar goes. Browsing is a chip rail and an **All events** / **All continuities** wall.
3. The default reading order layout is **Beats** (a main issue large, its tie-ins beside it). Covers and Rows are the others; the last
   choice is remembered.
4. The existing map drawing stays (Map, Matrix, List, Atlas). Only the frame around it changes.
5. Missing issues show as dashed gaps in the reading order with **Add to Wanted**.
6. New: drag to reorder, delete with Undo, pinning events (`StoryEvent.IsPinned`).
7. No per-issue note. The issue panel shows why the issue has its role.
8. No fanned or tilted covers anywhere on this screen. The signature is the **Weave**.
9. Nothing is clipped: hover lift, rings, shadows, badges and titles show in full.

## Layout

- Header: title, Events | Continuities, command box button, Review (with a count), View, New, overflow, "?".
- Rail: All button, one chip per event (pinned first, then being read) or continuity, scroll chevron.
- Event stage: the cover under the playhead, type and publisher, continuity link, needs-attention chips, name (click or F2), read count
  and time left, the Weave, Continue, Add issues, Replay, Smart fill, About, Manage, and the event before and after.
- Weave: one strand per series, one thread through the issues in reading order, gold up to the next unread. Moving along it (pointer or
  Left/Right) shows that issue's cover; click opens the issue panel; a series name isolates the series; Replay runs the whole order.
- Tabs: Reading order, Map, Timeline (events); Story, Series, Map, Timeline (continuities). On Map and Timeline the stage is a thin bar.
- Reading order: filters (All, Core, Hide optional, Unread, Needs review), layout switch, connected events and suggested issues below.
- Issue panel (right): cover, read, mark read, role, why the role, move earlier / later, remove, series page, edit info.
- Add issues panel (right): search, role, add one or a whole series.
- Continuity stage: the series as runs along the years with each event as a bridge across them.
- Continuity Story: events in order with their links. Series: runs as a poster wall, key characters and teams.
- Wall: search, event type filter, sort; Reading now, Not started, Finished. Each tile shows the event's own Weave shape.
- Review: new events, possible duplicates, shared universes, with covers; A accepts, D dismisses.
- Map: one toolbar row (view switch, Series, Show, Events, Featuring, Colour by, active filters, gaps, next unread, more, maximize).

## Behaviour

- Delete hides the event or continuity at once and offers Undo; it is removed from the database when the offer expires, when another
  delete starts, or when the screen is left. Closing the app first keeps it.
- Time left is 13 minutes per unread issue, rounded to 0.1 hour.
- A beat starts at each Prologue, Core or Epilogue issue; the other issues after it belong to that beat.
- Reduced motion: no thread trace, flow, halo or rays drift; Replay steps without transitions.

## Keys (through `IInputService`, scope Continuity)

N new, E add issues or series, L all, I review, [ and ] previous and next, 1 2 3 tabs, R read, X select, M mark read, P replay,
Space peek, F maximize map, F2 rename, Alt+Left/Right move in order, ? shortcuts, Esc back out. Ctrl+K is the app's command box.

## Slices

1. Data: pin column; pure builders (weave layout, beats); deferred delete.
2. Shell: header, rail, wall, sidebar removal, nav label.
3. Event stage and Weave; continuity stage.
4. Reading order layouts, panels, dock, connected and suggested.
5. Review page, dialogs.
6. Map frame and toolbar.
7. Keys, command box actions, motion.

## Testing

Tests for the builders, pin, delete/undo, rail and wall ordering; headless view tests for the stage, layouts, keyboard reach and the
no-sidebar shell; the XAML lint set; renders at 1366x768 in the default and Daylight themes.

## 2026-12-11 navigation change

The user asked for the screen to stay **Continuity** (its name before this redesign) and for no extra rail pages. Where this document
says the screen is renamed "Events", read "Continuity". The rail item and title are "Continuity"; the switch reads
**Continuities | Events | Cast**, Continuities first and the default; the separate Cast rail item is gone and the Cast screen
([character-longbox](2026-12-10-character-longbox-redesign-design.md)) shows inside this screen. The command box, shortcuts and
breadcrumbs still reach the Cast, and Preferences lists the shortcuts under "Continuity".
