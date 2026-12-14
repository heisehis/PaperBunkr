# Entries whose paths differ only in letter case are one file

Status: written 2026-12-05, awaiting review. Only the reproducing test exists.

## Problem

`SamePathEntryMerger.Merge` groups entries by path ignoring case, then removes the extra ones with `LibraryDeletionHelper.RemoveIssue`,
which deletes files by default. Its guard, `IsFileStillUsedByAnotherEntry`, compares paths exactly in SQLite (`Issue.FilePath` has no
case-insensitive collation). Two entries that differ only in case therefore do not see each other: on Windows the kept entry's file goes
to the Recycle Bin, and the path is recorded as removed, although the merge says "No files were touched".

The guard serves every delete path, so deleting either of two such entries anywhere in the app does the same.

## Design

`IsFileStillUsedByAnotherEntry` compares paths with `StringComparison.OrdinalIgnoreCase`, the rule the merge and the folder scanner
already use.

SQLite folds case for ASCII only, so the query narrows with `LIKE` (non-ASCII characters become the single-character wildcard, and
wildcard characters in the path are escaped) and the result is confirmed in memory. No migration, no change to stored paths, and no
full table load per removed entry. The existing check that ignores entries already marked deleted in the same context stays.

The merger itself needs no change.

## Approaches rejected

- Pass `deleteFile: false` from the merger: it would mark the kept file's path as removed on purpose, and the other delete paths would
  keep the fault.
- A `NOCASE` collation on `FilePath`: needs a migration and still folds ASCII only.
- Compare in memory against every entry: a large multi-delete would load the whole table once per entry.

## Testing

`SharedFileRemovalTests`: merging two entries that differ only in case leaves one entry and records no removed path, for a plain name and
for one with non-ASCII letters and `%`, `_`, `[`. No file is created on disk and the temporary database is used, so neither the Recycle
Bin nor the real library is touched.

## Out of scope

How such entries arise. `LibraryIngester` and `LiveFolderWatchService` also look paths up exactly; not examined further.
