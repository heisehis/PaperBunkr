# Remove comics from collections: design

Date: 2026-12-05. Status: decisions approved in a grilling round (all six recommendations accepted); spec awaiting review.

## Problem

Adding to a collection is available from many places, removing from almost none.

- The only way to remove an individual comic is the collection's **Edit…** dialog (applied on Save).
- The Detail screen's Related tab removes a whole series only.
- Library menus, the selection bar, the preview panel and the Books menu offer **Add to Collection** only.
- A collection with any individual comic or book switches the Library to a mixed grid (`IsCollectionView`) whose tiles can only be
  clicked: no menu, no selection.
- `2026-08-27-collections-design.md` section B specified a ticked, toggling **Add to Collection** submenu. It was never built.

ComicRack CE (`ComicListLibraryBrowser.RemoveBookHandler`): **Remove…** and the Delete key remove the selection from the open list after
a question, with an optional "also remove from the library"; Ctrl skips the question. A smart list "removes" by marking the book filtered.

## Decisions

| # | Decision |
|---|---|
| 1 | Both an explicit **Remove from *name*** while a collection is open, and a ticked, toggling **Add to Collection** submenu everywhere it exists. |
| 2 | The mixed grid gets multi-selection, with a bar offering only **Remove from collection** and **Clear selection**. |
| 3 | One item is removed at once with an **Undo** notification. Two or more ask first, then offer Undo. No "also remove from the library". |
| 4 | While a collection is open, Delete removes from the collection and never falls through to deleting files. |
| 5 | In issue view, a comic present because its series is a member offers **Remove series from *name***, confirmed with the series named. |
| 6 | Rule-matched members cannot be removed; their menu shows a disabled **Matched by this collection's rule** entry. |

Not copied from CE: the "also remove from the library" option, Ctrl-to-skip, and hiding single books from a smart list (it needs new
storage). Also out of scope: per-issue exclusions from a member series, and Ctrl+Z (undo is the notification's button only).

## Approach

Chosen: extend the existing Library action, selection and bar pieces. The mixed grid gets a third `TileSelectionController` and its menu
and bar entries come from the same builder and `SelectionActionBar` the series and issue grids use.

Rejected: a separate bar and menu builder for the mixed grid (a second copy that drifts), and replacing the mixed grid with the series
and issue grids (they cannot hold three kinds of member).

## Data layer (`Paperbunkr.Data/Collections`)

- `CollectionService.RemoveTargets` returns a `CollectionRemoval`: collection id, one snapshot per removed row (target ids, `SortOrder`)
  and which snapshot, if any, was the chosen cover. Removing the chosen cover clears `Collection.CoverMemberItemId`.
- `CollectionService.Restore(context, removal)` re-creates the rows with their old `SortOrder` and re-points `CoverMemberItemId` at the
  new row. It skips a row whose target is gone or has been added again, and does nothing if the collection is gone.
- `CollectionService.ManualMemberships(context, seriesIds, issueIds, bookIds)` returns the collections that hold **all** the given
  targets as manual members, for the ticks.
- No schema change and no migration.

## Library

**Removal flow** (one method on `LibraryScreenViewModel`, used by every entry point):

1. Split the targets into manual members and the rest.
2. No manual member: notify why (rule-matched) and stop.
3. Confirm through `IDialogService.ConfirmAsync` when two or more rows are being removed, or when issue rows are removing their series
   (message names the series). The message says the items stay in the library and no files are touched. It is not marked destructive.
4. Remove, clear the selection, reload one dispatcher tick later (CLAUDE.md "don't remove/detach a control from inside a routed event").
5. Notify with **Undo**: "Removed 3 from “name”." plus "2 matched by its rule were left." when relevant. If a removed item still matches
   the rule, say it stays as a rule match.

Undo needs a notification with an action, so the view model gets a `ToastRequest` callback beside its existing title/message one.

**Where the entry appears while a collection is open:**

| Surface | Entry |
|---|---|
| Mixed grid tile menu | Open, Remove from *name* (or the disabled rule entry), Select All, Clear Selection |
| Series card menu and series selection bar | Remove from *name* |
| Issue row menu and issue selection bar | Remove series from *name* |
| Mixed grid selection bar | Remove from collection, Clear selection |

**Mixed grid selection.** `LibraryTile` implements `ISelectableCard` (id = collection item id; a distinct negative id for rule-matched
tiles). Tile checkbox (mouse only), Ctrl+click, Shift+click, the existing select-all action and Esc. A plain click still opens. Selection
is cleared on changing collection and pruned after a reload. `HasAnySelection` includes it, so the existing bar shows.

**Delete key.** `DeleteCurrentSelection` gets a branch ahead of the library delete: with a collection open it runs the removal flow for
whichever selection is active and returns, whatever the outcome. With nothing selected it does nothing. The context menu's **Delete…**
submenu is unchanged.

**Submenu ticks.** Every **Add to Collection** list (menus, selection bar, preview panel) ticks a collection that already holds all the
targets as manual members; choosing a ticked one runs the removal flow for it. Otherwise it adds, as now. Rule-only matches are not
ticked.

## Books screen

The **Add to Collection** submenu ticks and toggles the same way, with the same confirm and Undo behaviour. Both directions apply to the
current book selection plus the clicked book (adding currently applies to the clicked book only).

## Unchanged

The collection Edit dialog's member removal, the Detail screen's series chips, and delete-from-library outside a collection.

## Overlap with other work

A parallel session is adding a confirmation to the Library's Delete key outside collections. It edits the same delete path; the
collection branch is layered on whatever it leaves there. Notes are in that session group's shared folder.

## Testing

- `Paperbunkr.Data.Tests`: removal snapshot, cover cleared, restore order and cover, restore skips (target gone, re-added, collection
  gone), all-targets memberships.
- `Paperbunkr.App.Tests`: each decision above on `LibraryScreenViewModel` (single without a dialog, multiple confirmed and cancelled,
  series-through-issue confirmed, rule-matched skipped, Delete never deletes files while a collection is open, Undo), menu and bar
  contents, submenu ticks and toggle in Library and Books, mixed-grid selection.
- Headless real-window test for Delete and the tile menu in the mixed grid.
- `XamlConsistencyLintTests`, `ThemeHardcodedColorLintTests`, `SharedControlsStyleTests`.
- On-screen check by the user.
