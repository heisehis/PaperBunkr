# Smart Lists redesign "Longbox"

## Background

The Smart Lists screen was audited at 3.5/10: results pushed below the fold, covers labelled only "#5", no way to rename a list,
Save and Apply doing the same thing, unsaved edits dropped on switching, and a form-like rule editor.
Design reference, a clickable mock the user approved on 2026-12-10: https://claude.ai/artifact/4pjyKxPKEmXtZg1mCz7aGu.
Where the mock and this document differ, this document wins. It follows `2026-12-10-library-longbox-redesign-design.md`.

## Decisions (all approved as recommended)

1. The contextual sidebar goes. Lists are reached through a chip rail and an **All lists** wall.
2. Rules are edited two ways: a clickable sentence for quick changes and a side panel with the full tree.
3. Results update live. Changes are a draft until Save, Save as new or Discard. Drafts are kept while the app runs.
4. The screen opens on the last list.
5. Results have Library's actions: read, details, select, mark read, add to reading list or collection, edit info.
6. New: per-rule counts, "remove that rule" on an empty list, Show why, pinning (new `SmartList.IsPinned` column), live counts on
   templates, delete with Undo.

Plugin lists and the duplicate review window keep working; plugin lists form their own group on the wall.

## Layout

- Header: title, All / Issues / Series / Novels, command box button (opens the app's command box), View, New list, overflow, "?".
- Rail: All lists button, one chip per list (pinned first) with colour dot, count and unsaved dot, scroll chevron.
- Stage: three fanned covers, eyebrow, name (click or F2 to rename), rule sentence, Read next, Edit rules, Surprise me,
  Duplicate / Copy to edit, delete, and the match count. Collapses to a slim bar on scroll.
- Results header: count, Show why, Sort.
- Grid: one card shape for issues, series and novels.
- Rules panel: right side, 400 wide; groups, rules with field, extras, operator, NOT, case, values and a per-rule count bar.
- Wall: Yours, Built in, Maintenance, Plugins; each tile has fanned covers, the rule in words and the count.
- New list dialog: Blank plus templates per kind with live counts and covers; ComicRack import.

## Behaviour

- Built-in lists are read-only: sentence and panel are locked, name and delete are off, "Copy to edit" duplicates.
- A list is unsaved when its name or rule tree differs from the stored one.
- Delete removes the list at once and shows Undo, which restores the same id and any smart collection that pointed at it.
- Empty result: names the top-level rule whose removal brings back the most, with a button to remove it.
- Selection: floating bar; the grid does not move. Series selection acts on all of their issues. Novels have no reading list action.

## Keys (through `IInputService`, scope SmartLists)

N or Ctrl+N new list, E rules panel, L all lists, [ and ] previous and next list, F2 rename, Ctrl+S save, Ctrl+D duplicate,
F5 refresh, R read, X select, M mark read, Space peek, ? shortcut sheet, Esc backs out of popup, peek, panel or selection.
Ctrl+K and T are the app's command box and the Library theme switch.

## Slices

1. Data: pin column, per-rule counts, draft and delete logic.
2. Screen: header, rail, stage, sentence, results, dock.
3. Panel, wall, template dialog, plugin review dialog.
4. Shell: sidebar removal, keys, command box actions.

## Testing

View model tests for drafts, rename, delete/undo, counts, selection actions and sorting; headless view tests for keyboard reach and
focus; the XAML lint set; renders of the screen at 1366×768 in the default and Daylight themes.
