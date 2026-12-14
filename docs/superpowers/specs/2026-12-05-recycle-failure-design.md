# Keep the entry when a file cannot be moved to the Recycle Bin

Status: written 2026-12-05, awaiting review. Nothing implemented. Decisions 1 to 4 were approved in chat.

## Problem

`RecycleBinHelper.SendToRecycleBin` swallows `IOException`, `UnauthorizedAccessException` and `PlatformNotSupportedException` and
returns nothing, so every caller removes the entry while the file stays on disk. Cancelling the Windows error dialog throws
`OperationCanceledException` (read from the .NET `FileSystem.vb` source, not reproduced), which nothing catches: in a batch, files already
recycled then keep their entries because nothing is saved. Found by reading the code.

ComicRack CE (`ComicListLibraryBrowser.RemoveBookHandler`) checks that the file is gone, keeps the entry if not, and says some files
could not be deleted.

## Decisions

| # | Decision |
|---|---|
| 1 | Every path that deletes a file is fixed. A delete succeeded only if the file is gone afterwards. |
| 2 | One Activity Center warning per delete action: how many files could not be moved, up to three file names, and that their entries were kept. Success messages count only what went. |
| 3 | What was recycled is removed. A failed item keeps its entry, reading list places, events and series. |
| 4 | Any error dialog Windows shows stays as it is. |

## Design

**`RecycleBinHelper.SendToRecycleBin`** returns `bool`: true when there is nothing to delete or the file no longer exists afterwards. It
also catches `OperationCanceledException`. The underlying shell call sits behind an `AsyncLocal` override so tests can make it fail
without locking real files, showing dialogs or filling the real Recycle Bin.

**`LibraryDeletionHelper.RemoveIssue`** returns `bool` and recycles before it changes anything: on failure no list or event membership,
removed-path record, clip file, cover or entry is touched. `RemoveSeries` removes the comics it can and keeps the series if any stayed.
Both report the kept file paths to the caller.

**One reporter** builds the warning from the kept paths and raises it. Each delete action collects across its whole batch and calls it
once. Title "1 file couldn't be moved to the Recycle Bin" (or "N files …"); detail "Their library entries were kept: a.cbz, b.cbz, c.cbz
and 4 more."

| Caller | When a file stays |
|---|---|
| Library comic and series delete | Others removed, warning |
| Books screen delete | Book kept, others removed and their empty series pruned, warning |
| Book detail delete | Warning, stays on the page |
| Book duplicates | Book kept, warning |
| Leftover files | Row kept, status says it could not be moved, warning |
| Needs Review resolve | Entry kept, group stays listed, warning |
| Compare "delete the other copy" | Warning, no "moved to the Recycle Bin" message, stays on the screen |
| Smart screen grouped resolve | Entry kept, warning |
| Library Health removals | "Recently Removed" is written only for entries really removed |
| Plugin `RemoveBook` | Returns false, warning |
| Same-path merge | Counts only entries really removed |
| Organizer | Already checks; now also survives a cancelled dialog |

View models without Activity Center access (Books, Compare, Needs Review, Book duplicates) get it wired.

## Testing

Targeted classes, using the shell-call override: the helper returns false for each exception and for a call that leaves the file;
`RemoveIssue` leaves everything in place on failure; a mixed batch removes the rest and raises exactly one warning; a series with one
stuck comic survives; Books, book detail, duplicates, leftover files, Compare and Library Health behave as in the table.

## Out of scope

Replacing the Windows delete call, retry from the Activity Center, and a "remove but keep the file" option for books.
