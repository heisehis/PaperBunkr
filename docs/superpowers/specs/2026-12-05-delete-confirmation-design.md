# Ask before the Delete key removes files

Status: written 2026-12-05, awaiting review. Nothing implemented.

## Problem

The Delete key in the Library, and both the Delete key and the selection bar's **Delete…** button on the Books screen, send files to the
Recycle Bin and remove their entries without asking. Found by reading the code; not reproduced in the running app.

- `LibraryScreen.axaml.cs` runs `DeleteCurrentSelectionCommand`, which reaches `DeleteIssues` or `DeleteSeriesList` with `deleteFile: true`.
- `BooksScreen.axaml.cs` and `BooksScreen.axaml` run `BooksScreenViewModel.DeleteSelection`.

ComicRack CE asks first (`ComicListLibraryBrowser.RemoveBookHandler`), with an optional "also move the files to the Recycle Bin" box that
is off by default; Ctrl skips the question.

## Decisions

| # | Decision |
|---|---|
| 1 | A plain confirmation through `IDialogService.ConfirmAsync`, marked destructive, buttons **Move to Recycle Bin** and **Cancel**. No "keep the files" box: the right-click and selection bar menus already offer that. |
| 2 | The Books screen's Delete key and **Delete…** button ask the same way. |
| 3 | Menus that already take two steps (Library delete submenu, Books right-click submenu, book detail) are unchanged. |
| 4 | CE's Ctrl-skips-the-question is not copied. |
| 5 | With a collection open, Delete belongs to `2026-12-05-remove-from-collection-design.md`: it removes from the collection and never reaches this path. |

## Approaches

1. **Ask in the view model command that only the key (or the Delete… button) uses.** Chosen: one place, testable with a fake dialog
   service, and the menu commands are untouched.
2. Ask inside `DeleteIssues` / `DeleteSeriesList`. Rejected: the two-step menus would ask a third time.
3. Ask in the view's code-behind. Rejected: not reachable from view model tests.

## Library

`LibraryScreenViewModel.DeleteCurrentSelection` becomes asynchronous. The command name stays `DeleteCurrentSelectionCommand`, so the
code-behind does not change.

1. Take the selected ids for the current granularity and drop remote ones (the existing toast says they were left out). For series, keep
   only ids that still exist.
2. Do nothing if the list is empty, if there is no dialog service, or if a confirmation from this command is already open (a held or
   repeated Delete must not queue a second one).
3. Ask. Title **Delete comics** (**Delete comic** for one) or **Delete series**.
   - Issues: "Remove 3 comics from the library and move their files to the Recycle Bin?" ("1 comic … its file").
   - Series: "Remove 2 series (14 comics) from the library and move their files to the Recycle Bin?"
4. On confirm, pass the ids taken in step 1 to `DeleteIssues` or `DeleteSeriesList`, so exactly what the dialog counted is removed even if
   the selection changed while it was open. On cancel, nothing changes and the selection stays.

The `DeleteSelection` and `DeleteSeriesSelection` commands have no other caller in the app and are removed, so no unasked path remains.
Their tests move to `DeleteCurrentSelectionCommand`.

The collection branch from the remove-from-collection design is already at the top of `DeleteCurrentSelection` (uncommitted) and stays
there, returning before step 1. `CollectionRemovalTests.Delete_InAnOpenCollection_NeverDeletesFiles` must keep passing.

## Books

`BooksScreenViewModel.DeleteSelection` becomes asynchronous with the same rules: nothing selected, no dialog service or a confirmation
already open does nothing; the selection is cleared only after confirming. Title **Delete books** (**Delete book** for one), message
"Remove 3 books from the library and move their files to the Recycle Bin?". It uses the `Dialogs` property that the remove-from-collection
work already added and wired in `MainViewModel.LibraryBulkActions.cs`. `DeleteBook` (menu and detail screen) is unchanged.

## Testing

`Paperbunkr.App.Tests`, targeted classes only:

- Library, issues and series: confirm deletes what was selected; cancel deletes nothing and keeps the selection; no dialog service
  deletes nothing; empty selection shows no dialog; a second Delete while the dialog is open shows no second one.
- The message states the right counts.
- Books: confirm, cancel and no dialog service.

No XAML changes, so no new styling; the dialog is the shared `ConfirmDialogView`. The user checks it on screen.

## Out of scope

What happens when a file cannot be recycled (its own design, same session).
