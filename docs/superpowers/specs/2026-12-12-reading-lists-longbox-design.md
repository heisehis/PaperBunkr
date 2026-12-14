# Reading Lists redesign "Longbox Run"

## Background

The Reading Lists screen was audited at 4.5/10 on 2026-12-11: only 12 tag chips reachable, a click on the linked story event unlinks it, no delete
or move from a list's own page, a click on an issue row does nothing, the bulk bar scrolls out of view, Add issues, Compare and matching show no
cover art, and the Manage menu is one flat list of about 20 items.
Design reference, an interactive mock-up (approved with every recommendation on 2026-12-12): https://claude.ai/artifact/EW8EK61hN3N43p1gTNT2se.
Where the mock-up and this document differ, this document wins. It follows `2026-12-10-library-longbox-redesign-design.md`.

## Decisions (all approved as recommended)

1. The 60 px cover rail on a list's page goes. A row of named list chips with progress and an **All lists** button replaces it.
2. Renames: "Review lists" and "Review unresolved" become **Match missing entries**; "Edit list" becomes **Edit order**. No screen is merged and the
   nav rail is unchanged.
3. The nav item opens the All lists wall, whose stage resumes the list you were reading.
4. Several checks on one list (overlap, ComicVine differences, story order) fold into one "N things to check" line that expands; a single check shows in full.
5. New: **the Run**, **Duplicate list**, **Undo** after removing issues and after deleting a list. No pinned lists (no migration).
6. Sharing means export only (.CBL, .CSV, plain text, PDF, copy). Reading lists are not added to remote library sharing.

## Screens

- **All lists (wall):** header row (title, All / Reading / Not started / Finished with counts, command box, View, New folder, Import, New list,
  overflow, "?"). Stage: the list in progress with fanned covers, "Next: …", progress, Continue, Open list, and up to two more in progress.
  Folders band, then list cards: fanned covers, type and source eyebrow, name, synopsis, progress bar, "N of M read", forecast; hover fans the
  covers and shows Read / Continue. Finished lists get a stamp. A tag row shows the top tags and a menu for all the rest.
- **List page:** header with Back and breadcrumb; chip row; stage (cover fan, type, source, folder, name with F2 rename, progress, missing count that
  opens matching, forecast, goal, synopsis, tags, event link menu, Continue, Add issues, Edit order, Export, Manage); the Run; checks; reading order as
  Path or Covers; slim bar on scroll; floating selection bar in Edit order; Add issues drawer; Compare dialog.
- **Matching (was Review):** meter chips by status, queue, "wanted by the list" and candidate covers, J / K and 1-9 keys, Apply bar.
  The same screen previews an import before anything is saved.
- **Dialogs:** New reading list (four method cards), Edit list details, Compare lists, Merge, Delete, Remove, Request missing, Discard review,
  Undo batch, Link story event. Every dialog is a `DialogCard`.

## Behaviour

- The Run draws every issue as a cover sliver in reading order: read issues have a gold line, unread are dimmed, missing are dashed, the next one
  is ringed. Hover shows the full cover in a fly-out that is never clipped; click jumps to the row (expanding a collapsed chapter) and peeks it.
  Chapter labels sit under it.
- Clicking an issue row peeks it (cover, summary, Read, Mark read, Open details, Add a note). Enter or double-click reads. Space peeks.
- The linked story event is a menu (open, link a different one, unlink); unlinking asks first.
- A list's page can delete it, move it to a folder, duplicate it and export it.
- Delete and Remove show an Undo toast; Undo restores the list with its items, notes, roles, chapter labels and tags (a new id).
- Duplicate copies items, notes, roles, chapters and tags as "<name> (copy)"; arc links are not copied.
- Missing and needs-a-choice rows carry Find and link / Request / Choose buttons.
- Tags: all tags reachable from the wall's "+N more" menu.

## Keys (through `IInputService`, scope ReadingLists)

N or Ctrl+N new list, E Edit order, A Add issues, V Path or Covers, U jump to up next, [ and ] previous and next list, F2 rename, F5 refresh,
Space peek, ? shortcut sheet; in Matching J / K and 1-9. Existing: Delete, Backspace, Ctrl+Up/Down in Edit order, Esc backs out.

## Slices

1. Styles, wall, stage, tag menu, filters.
2. List page: chips, stage, Run, checks, path/covers, peek, dock, menus.
3. Add issues drawer, New / Edit details / Compare dialogs, Matching screen.
4. Delete / Duplicate / Undo logic, keys, lint, tests, renders.

## Testing

View model tests for filters, Run slices, duplicate, delete-undo and remove-undo; headless view tests for keyboard reach; the XAML lint set;
renders of the wall, a list page and Matching at 1366×768 in the default and Daylight themes.

## Differences from the mock-up

The mock draws stand-in art; the app uses real covers. Story-arc search results show the source mark and issue count, not covers, because
the sources do not return art.
