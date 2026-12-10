# Delete confirmation and case-only paths — Implementation Plan

*Implements: `2026-12-05-delete-confirmation-design.md` and `2026-12-05-same-path-case-design.md`.* Both approved 2026-12-05.
Shared checkout with the uncommitted remove-from-collection work; commit nothing.

## Step 1: Compare paths ignoring case
**Files:** `src/Paperbunkr.App/Services/LibraryDeletionHelper.cs`
**What:** `IsFileStillUsedByAnotherEntry` narrows with `LIKE` (escaped, non-ASCII as `_`) and confirms with `OrdinalIgnoreCase`.
**Verify:** `SharedFileRemovalTests` (the two failing cases pass), `LibraryDeletionHelperTests`.

## Step 2: Ask before the Library's Delete key removes files
**Files:** `Services/DeleteConfirmation.cs` (new), `ViewModels/LibraryScreenViewModel.cs`
**What:** `DeleteCurrentSelection` becomes async behind the existing collection branch; counts, asks, then calls `DeleteIssues` /
`DeleteSeriesList` with the counted ids. Remove `DeleteSelection` and `DeleteSeriesSelection`.
**Verify:** new `DeleteConfirmationTests`, updated `LibraryScreenViewModelTests`, `CollectionRemovalTests`.

## Step 3: Ask on the Books screen
**Files:** `ViewModels/BooksScreenViewModel.cs`
**What:** `DeleteSelection` becomes async with the same rules, using the existing `Dialogs`.
**Depends on:** Step 2 (`DeleteConfirmation`).
**Verify:** `DeleteConfirmationTests`, `BooksScreenViewModelTests`.

## Step 4: Targeted run and diff scan
`dotnet test src/Paperbunkr.App.Tests` filtered to `SharedFileRemovalTests`, `LibraryDeletionHelperTests`, `DeleteConfirmationTests`,
`LibraryScreenViewModelTests`, `BooksScreenViewModelTests`, `CollectionRemovalTests`, with `--blame-hang-timeout 3m`. Scan the diff for
comments, build the app into `bin`, shut build servers down.

## Not in this plan
Failed recycling: its own spec, written after this.
