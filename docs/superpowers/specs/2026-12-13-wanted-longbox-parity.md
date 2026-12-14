# Wanted Longbox parity checklist

Statuses: `todo`, `built` (compiles, not seen), `rendered` (headless render checked), `tested`, `seen` (user on screen). Update after verifying, not after writing.

| # | Item | Source | Status |
|---|---|---|---|
| 1 | Header one row: title, tabs with counts, Find, status chip, primary, overflow | design 1 | rendered |
| 2 | Status chip text and states (ok, warn dot, no source, updating) | design 1 | rendered |
| 3 | Sources popover (release source, download service, weekly task, stop reminding) | design 1 | built |
| 4 | Overflow menu (pull sheet, show hidden, acquisition, connections, shortcuts) | design 1 | built |
| 5 | Find filters Releases / Pull list / Queue; This week jumps to Releases | Q2 | built |
| 6 | Narrow window: Find icon, chip dot | Q16 | built (Find narrows to 120 px, not an icon) |
| 7 | This week stage: date, cost, counts, Mon–Sun strip, pull rail | design 2 | rendered |
| 8 | Stage empty variants: following nothing, quiet week | design 2 | built |
| 9 | New #1s rail with See all | design 2 | rendered |
| 10 | Order by card, FOC chips, Copy pull sheet | design 2 | built |
| 11 | In your library card with Read | design 2 | built |
| 12 | No release source: Connect Metron card and preview | design 2 | built |
| 13 | Tile: status/#1/Metron tags, hover and focus actions, art lift | design 3 | rendered (tags; art missing in headless) |
| 14 | Tile menu with cover heading (Request, Follow, Hide/Restore) | design 7, Q14 | built (cover heading wired; popup not captured) |
| 15 | Releases toolbar row and chip row with counts | design 4 | rendered |
| 16 | Filters menu applies as clicked, stays open | design 4 | built |
| 17 | Day sections, Wednesday badge | design 4 | rendered |
| 18 | Calendar popup restyle | design 4 | built (dropdown chrome only) |
| 19 | Releases loading bar, empty state, hidden dim and Restore | design 4 | built |
| 20 | Pull list segmented filter with counts | design 5 | rendered |
| 21 | Pull list rows: tags, next issue line, Follow / Open / ⋯ | design 5 | rendered |
| 22 | Series menu (checks, Pause/Resume, Stop after, Pause when it ends, Open, Stop tracking) | design 7 | built |
| 23 | Track a series popover | design 5 | built |
| 24 | Stop after dialog | design 7 | rendered (in-screen DialogCard with stepper; menu entry uses it, the old prompt command stays for tests) |
| 25 | Untrack confirm with cover and count | design 7 | todo (kept the shared destructive confirm; no cover) |
| 26 | Queue chips with counts, Needs details hidden at 0 | design 6 | rendered |
| 27 | Sort menu | design 6 | built |
| 28 | Now downloading strip | Q11 | rendered |
| 29 | Catalog downloads collapsible card, opens on failure | Q12 | rendered (collapsed) |
| 30 | Queue group cards, issue rows, one primary action plus ⋯ | design 6 | rendered |
| 31 | Candidate rows: Grab, Copy link, Reject, Pack tag | design 6 | built (Reject is an icon button) |
| 32 | Issue menu and group menu | design 7 | built |
| 33 | Bulk confirm (I have all / Remove all) | design 7 | todo (kept the shared destructive confirm; no cover) |
| 34 | Needs details view: Retry/Dismiss, Retry all/Dismiss all | design 6 | built |
| 35 | Queue empty and no-matches states, no-download-service gating | design 6 | built |
| 36 | New input actions and defaults, remappable | design 8 | tested (R / F / H and bracket actions registered in the Wanted scope; handler behaviour not driven by a key press) |
| 37 | Daylight theme render of every tab | Q15 | rendered |
| 38 | XAML lint and Wanted tests green | testing | tested (28 lint tests and 124 of 126 Wanted/lint tests pass; the 2 failures are "Sept" vs "Sep" month labels in WantedReleasesTests, a culture difference in code this change did not touch) |
