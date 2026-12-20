# Library vs the Longbox mock: parity audit (2026-12-12)

Method: the approved mock was driven in a headless browser at 1366x768 through 14 states (default, hover, Filters, View, Add, shortcut sheet,
command box, selection, details, collection, scrolled, Unread, newsprint, Issues). The built Library was rendered in the same 14 states with the
same series, progress and generated covers. Pairs were compared by eye, and the code was searched for the features a render cannot show.
Limits: the render of the scrolled state did not scroll (the filtered list was short), animations and timing were not seen, and the render harness
draws the system blue for checkboxes (the real app shows orange).

Result for the 44 items of `2026-12-10-library-longbox-parity.md`:

| Verdict | Count | Items |
|---|---|---|
| Matches | 18 | 3, 4, 8, 9, 10, 14, 18, 23, 25, 26, 27, 29, 30, 31, 34, 35, 37, 42 |
| Differs from the mock | 6 | 2, 5, 11, 12, 36, 44 |
| Gap (mock has it, app does not) | 4 | 6, 7, 19, 32 |
| Built, not seen in this audit | 16 | 1, 13, 15, 16, 17, 20, 21, 22, 24, 28, 33, 38, 39, 40, 41, 43 |

## Gaps

| # | Mock | App | Note |
|---|---|---|---|
| 19 | Details button beside Continue reading | Details sits in the stage's top-right corner | Light sweep on Continue not seen |
| 32 | Chosen cover scales and takes an orange ring | A tan block behind the cover and caption, no ring, no scale | |
| 6 | Command box leads with series: cover and "N of M read" | Leads with issues, then screens; no covers in this render | |
| 7 | Command box leads with commands and key chips (R, T, S, D, G) | Commands come last, no key chips | |
| new | "#2" next-issue tag on the cover's lower left | Absent on series covers | |
| new | All display type in capitals (LIBRARY, EVERYTHING, stage title, panel title) | Mixed case | Affects every Anton title in the app |
| new | Each screen row in the command box has its own icon | Every screen shows the Home icon | Defect |

## Follow-up

Item 17 was first listed as a gap in error: the line is built (`HeroTimeLeft`) and shows only once there are at least five recorded reading
sessions. Fixes for items 6, 7, 19, 32 and the three "new" rows were confirmed by headless renders of the real main window at 1366x768 on
2026-12-19, with 116 targeted tests passing. Not yet seen on the real screen. Only the Smart Lists screen row was in view, so the other
screen icons rest on the same mapping. The chosen cover's ring renders pale rather than orange. Capitals cover the Library screen title,
stage title, section title, collection banner and shortcut sheet title; the details panel title is not done. The shortcut sheet has
keycaps but no backdrop blur. The same pass fixed an untitled issue reading "#24 · #24" in the details panel.

## Differs

| # | Mock | App |
|---|---|---|
| 2 | Title "LIBRARY"; header is search button, Filters, View, "+", "?" | Mixed-case title; also an inline search box with scope menu, labelled "Add comics", a panel toggle and a More button |
| 5 | Search is a button that opens the command box | Inline search box, plus a Ctrl K button |
| 11 | Key names in keycap boxes, page blurred behind the sheet | Plain text keys, page only dimmed |
| 12 | Flat dot-and-name chips, chevron beside the chips | Bordered chips with counts; chevron and "12 series" at the far right |
| 36 | One-row pill: "1 selected, Mark read, Add to collection, Add to reading list, Edit, Remove, close" | Two rows of icon buttons with abbreviated labels |
| 44 | Enter opens the details panel | Enter opens the series page (deliberate) |

Smaller wording differences: section line reads "12 series · Date Added ↓" where the mock reads "48 shown · newest first"; the shortcut sheet says
"Open" where the mock says "Open details"; the details panel has no close button.

## Matches worth recording

The header tabs and counts, the Series/Issues switch, the stage's blurred colour, halftone and queue ("Also in progress"), the section header's
stripe mark, cover tilt and light, the fan on hover (now with the series' real issue covers, which the mock did not have), the count badge,
progress bar, Finished stamp and captions, the collection banner with "Read next", the details panel's issue grid, the key hint strip, and the
light theme.

## Built but not seen

Logo hover, chip dot turn, halftone drift, stage cover tilt, swapping the stage from the queue, queue row slide, the slim resume bar on scroll
(seen in an earlier render, not this one), cover entrance, hover bar (seen in the user's own screenshot, not in this render), glide when the
list changes, Surprise me, toast with Undo, hold Space to peek, the single-key shortcuts, and the reader opening from the cover.

## Second pass (2026-12-19)

Built and confirmed in headless renders, 63 targeted tests passing (lint included): the selection bar is one row (count, Edit, Mark read,
Add to, Delete, More, close) with the other actions under More; the header shows a "Search or do anything" button that opens the command
box, and Ctrl+F or More, "Filter this view", opens the filtering search box; "Add comics" is an icon; collection chips are flat with the
chevron beside them and the count in the tooltip; the details panel title is in capitals and the panel has a close button; the page blurs
behind the shortcut sheet. Kept on purpose: the panel toggle and More buttons, Enter opening the series page, and the section line reading
"N series, sort". The pale ring on the described cover is what the parity list asks for (item 32), so the earlier note calling it wrong was
mistaken. Not yet checked on the real screen.

