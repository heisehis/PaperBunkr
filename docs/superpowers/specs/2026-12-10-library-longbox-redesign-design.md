# Library redesign "Longbox"

## Background

User feedback: the Library feels clunky. An audit scored it 5/10 (canvas: https://claude.ai/artifact/1dxHhwTX4sXSpWAzE2SQbm).
Design reference, an interactive mock-up the user approved on 2026-12-10: https://claude.ai/artifact/LFKEoEfWjpsj431EKPw3eU.
Where the mock-up and this document differ, this document wins.

## Goals

1. Comics get the space: one header row, no permanent sidebar, details panel off until asked.
2. A stage at the top shows what you were reading and resumes it in one click.
3. Colour comes from the Paperbunkr logo. Orange means "read". Gold means progress.
4. Everything is reachable from one command box and from the keyboard.
5. Delight with motion that stays inside the app's motion roles and respects Reduced.

## Brand colour (default theme)

| Token | Value |
|---|---|
| bg / surface1 | #0F0D0B |
| chrome / surface2 | #171410 |
| surface3 | #231E17 |
| border | #2F291F |
| text | #F5F0E6 |
| textMuted | #BCB2A1 |
| textFaint (icons and dividers only) | #7A6F5E |
| accent | #F7931E (logo orange) |
| accentText | #FFAD45 |
| badge (progress, warnings) | #F2C94C (logo gold) |
| text on accent or badge | #17100A |

Cover-derived colour may tint the stage background. It never colours a control. The logo itself is never recoloured.

## Scroll bars

One app-wide ScrollBar theme (`Styles/ScrollBars.axaml`): no arrow buttons, transparent track, a slim squircle thumb in the faint
colour, brighter on hover, accent while dragged. No per-screen overrides.

## Library layout

- Header, one row: title, reading tabs with counts, Series | Issues, command box, Filters, View, Add comics, details toggle, overflow.
- Collections chips row: no "All" chip, scrolls sideways with a chevron, "Manage collections…" dialog for create, edit, goal, pin,
  reorder, delete. Hidden when there are no collections.
- Stage: cover, title, "Issue N of M · page P", progress, Continue; up to three more in-progress series beside it. Collapses to a slim
  resume bar on scroll. Shown on the All tab with no filters, search or collection.
- Inside a collection: the tall banner stays (the user chose it over a slim line).
- Covers: count badge and progress bar by default, "only N left" under nearly finished series, Finished stamp, hover lift with
  fanned issues and Read / details actions, a lasting ring on the cover the panel describes.
- Details panel: off until asked (cover button, header button, Ctrl+B), then stays. Switched off once for existing installs.
- Selection: floating labelled action bar; the grid never moves.
- Menus: filters apply as clicked; saved views and layouts under View; Scan and Resync under overflow.
- Command box (Ctrl+K): series, collections and commands.
- Narrow window: search shrinks first, then Series | Issues moves into View.
- History: the ‹ › buttons go; mouse Back and the keyboard Back key step through Library history first.

Smart Lists, Books and Events follow later, each with its own short document.

## Deviations from earlier decisions

Replaces the two-row command bar and sidebar of `2026-10-04-library-redesign-design.md`. CE has none of the stage or command box.
Neutral (not solid accent) selected segments changes a shared control family and so reaches every screen.

## Slices

1. Brand colour, scroll bars, stage, confirm before Resync.
2. One-row header, collection chips, Manage collections, sidebar removed from Library.
3. Covers: hover fan and actions, stamp, "N left", selection bar, neutral selection.
4. Details panel off by default and restyled.
5. Command box and the new keys (through `IInputService`).
6. Add comics and overflow menus, Add folder / Import files from Library.

## Fonts

Anton (titles) and Instrument Sans (UI), both OFL, bundled in `Assets/Fonts` on 2026-12-10 from Google Fonts. Book titles keep
Source Serif 4, and a theme that names Bebas Neue or Source Serif 4 still gets it.

## Testing

View model tests for any new logic, headless view tests for stage visibility and keyboard reach, the XAML lint set, and a render of
the real window at 1366×768 in the default and Daylight themes.
