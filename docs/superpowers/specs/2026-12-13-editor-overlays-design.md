# Editor overlays (slice 6, re-scoped)

## Background

Part of the app-wide redesign. Design reference: `side-session-notes/.../editors-mock.html` (also published privately). Where the mock and this document differ, this document wins.

**Scope decision (user, 2026-12-13, as recommended).** Most "tools dialogs" already belong to other sessions: the Preferences session owns the scraper and ComicVine dialogs, organize, Library Health, Plugins and their dialogs,
Compare, the migration wizard and theme/look import-export; the Books session owns the Calibre, OPDS and book-match dialogs. This slice covers only the editor overlays with no owner, plus What's New and Update (owned here, see
`2026-12-13-first-impressions-design.md`; the Preferences session was told on 2026-12-13).

Overlays in scope: `CoverPickerView`, `PasteDataOverlay`, `MergeSeriesOverlay`, `MetronSeriesOverlay`, `QuickRateOverlay`, `WorkspaceNameOverlay`, `ListOptionsOverlay`, `EditLayoutsOverlay`, `DetailListOptionsOverlay`, `GoalEditorOverlay`.

## Design

All stay `DialogCard`s at their current sizes (Small to Large); the frame, title treatment and scrim come from the theme dialog preset (slice 3). Behaviour and wording are unchanged; the changes are layout and clarity:

- **Cover picker:** same tabs (Browse file, From series, Reading list, External); hovering a cover shows it large beside the grid, the current cover is ringed, Reset to series cover stays.
- **Paste data:** each field row shows old value and new value; tick per row; the primary button counts the fields.
- **Merge series:** two series cards with cover and issue count, the kept one marked, and a result line (how many issues move, how many are skipped).
- **Metron series:** rows with cover, year, issue count and an "In library" badge (exact series id match, unchanged); same actions.
- **Quick rate:** five large stars, keys 1 to 5 and 0 to clear, review box.
- **Workspace name:** unchanged content on the shared frame.
- **List options / Detail list options:** same tabs and options plus a live poster strip that previews the text lines and cover options.
- **Edit layouts:** rows with default marker and Up/Down/Rename/Delete; the two explanatory notes stay verbatim.
- **Goal editor:** Track as a segmented switch, scope chips, one-line live summary.

Cover thumbnails and the large preview use `AsyncCoverImage`; keys and focus follow the control-owned rules in CLAUDE.md (Enter/Esc inside text boxes, arrows in lists); stars and tabs need no `KeyBinding`s.

## Files

The ten views above plus their view models for the small additions (paste-data diff text, merge summary, goal summary, picker preview). `Styles/Controls.axaml` gains only a star-rating and a check-row family if not present (coordinate: shared file).

## Testing

View model tests for merge summary, paste-field count and goal summary; headless render of each overlay at its size in default, Daylight and a tier-A theme and Reduced; lint set (`DialogsUseDialogCard`, no local restyle).

## Parity checklist (all not built)

| # | Mock element | App implementation | Status |
|---|---|---|---|
| 1 | Cover picker hover preview, current ring | `CoverPickerView` | not built |
| 2 | Paste data old to new rows, counted button | `PasteDataOverlay` | not built |
| 3 | Merge series cards and result line | `MergeSeriesOverlay` | not built |
| 4 | Metron rows with In library badge | `MetronSeriesOverlay` | not built |
| 5 | Quick rate stars and keys | `QuickRateOverlay` | not built |
| 6 | Workspace name on shared frame | `WorkspaceNameOverlay` | not built |
| 7 | List options live strip | `ListOptionsOverlay` | not built |
| 8 | Edit layouts rows | `EditLayoutsOverlay` | not built |
| 9 | Detail list options live strip | `DetailListOptionsOverlay` | not built |
| 10 | Goal editor segmented and summary | `GoalEditorOverlay` | not built |

Differences from the mock: sample data invented; only the cover picker (From series tab) and the tab/segment switches are interactive; wording shortened in places (build keeps existing wording); checked only in headless Chrome:
Default cover picker, Arcade list options, Newsprint Metron, Screentone goal editor, Blueprint detail list options. Paste data, Merge series, Quick rate, Workspace name, Edit layouts and the Matrix theme were not looked at.
