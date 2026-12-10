# Remove comics from collections: implementation plan

*Implements: docs/superpowers/specs/2026-12-05-remove-from-collection-design.md*

## Step 1: data layer
**Files:** `Paperbunkr.Data/Collections/CollectionService.cs`, `CollectionRemoval.cs` (new), `Paperbunkr.Data.Tests/CollectionServiceTests.cs`
**What:** `RemoveTargets` returns a `CollectionRemoval` and clears a removed cover choice; `Restore`; `HoldingAll`.
**Verify:** `CollectionServiceTests`.

## Step 2: shared removal flow
**Files:** `Paperbunkr.App/Services/CollectionRemovalFlow.cs` (new)
**What:** confirm, remove, reload one tick later, notify with Undo. Used by Library and Books.
**Depends on:** 1.

## Step 3: Library
**Files:** `ViewModels/LibraryScreenViewModel.CollectionRemoval.cs` (new), `LibraryScreenViewModel.cs`, `.SelectionActions.cs`,
`LibraryActions/LibraryActionCatalog.cs`, `LibraryContextMenuBuilder.cs`, `MainViewModel.LibraryBulkActions.cs`
**What:** commands, `remove-collection` action in menus and bars, ticked toggle submenu, tile menu, Delete branch at the top of
`DeleteCurrentSelection`, toast and dialog wiring.
**Depends on:** 2.

## Step 4: mixed grid selection
**Files:** `Models/LibraryTile.cs`, `Views/LibraryScreen.axaml`, `Views/LibraryScreen.axaml.cs`
**What:** `LibraryTile` is selectable; checkbox, Ctrl/Shift+click, select all, invert, clear, prune on rebuild.
**Depends on:** 3.

## Step 5: Books
**Files:** `ViewModels/BooksScreenViewModel.cs`, `BooksContextMenuBuilder.cs`
**What:** ticked toggle submenu over the selection plus the clicked book.
**Depends on:** 2.

## Step 6: verification
**Files:** `Paperbunkr.App.Tests/CollectionRemovalTests.cs` (new)
**What:** view model, menu, bar and real-window tests; XAML lint classes; review checklist; `docs/paperbunkr-todo.md`.

No code comments anywhere. Targeted test classes only, with `--artifacts-path` if the app is running. Nothing is committed.
