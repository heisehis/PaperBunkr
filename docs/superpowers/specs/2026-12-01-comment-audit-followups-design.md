# Comment-audit follow-ups (2026-12-01)

The comment strip of 2026-12-01 (`docs/code-comment-audit.md`) left ten open items. They were put to the user as one
design round, and the user accepted every recommendation ("Yes, all of them"). This records what was decided and how
it was built.

| Q | Decision | Built as |
|---|----------|----------|
| 1 Branding | CE names only locate ComicRack's own files; everything that labels Paperbunkr's output says "Paperbunkr". | `ApplicationInfo.ProductName` = "Paperbunkr"; `CeCompanyName`/`CeProductName` for `MigrationViewModel`, `IniFile`, `BackupArchiveCreator`. |
| 2 Metron live check | A tool the user runs with the login saved in Paperbunkr, so credentials never pass through Claude. | `tools/Paperbunkr.MetronCheck` (read-only DB open; OK/FAIL per endpoint; raw JSON saved to `%TEMP%\paperbunkr-metron-check`). |
| 3 Theme scrollbar | Make the scrollbar read the theme values, with today's look as the default. | Already done by Theme System v2 (`ScrollBarSize` and the thumb-opacity style); no change needed. |
| 4 Pause/resume | Drop it; "Stop all" stays. | No change. |
| 5 Page write-back | CE parity: write page type, rotation and spread position into `<Page>` whenever metadata write-back runs. Don't touch other page attributes. | `IssuePageToComicInfoMapper`, applied in `MetadataFileWriteBackService.Write` and included in the change fingerprint. Only pages with an `IssuePage` row are written; Story keeps a richer CE type already in the file. |
| 6 Month names | CE parity: a per-profile month-name editor. | 16 rows (months 1-12, seasons 13-16, as CE's `losettings.py` table) in the profile editor, with "Reset to English"; stored as before in `MonthNamesJson` (empty when unchanged). |
| 7 Read threshold | Keep CE's fixed 95%. | No change. |
| 8 Tracker volumes | Send the highest volume read wherever the tracker accepts it. | `TrackerPushPayload.VolumeProgress`, `TrackerProgressCalculator.ComputeVolumeProgress` (fully read issues, volume 1-999). Sent to AniList `progressVolumes`, MAL `num_volumes_read`, MangaUpdates `status.volume`, Shikimori `volumes` and Bangumi `vol_status`. Retries send the chapter only. |
| 9 Books in the backlog | Record books separately and add a Comics / Books / All switch. | `LibrarySnapshot.TotalOwnedBooks`/`BacklogBooks` (nullable, migration `AddLibrarySnapshotBooks`). Book backlog = Unread or Want to read with no progress. `StatsSnapshot.BurnDownByScope`; the switch on the Insights card uses the same chip pattern as Library growth. |
| 10 GC ConserveMemory | Measure 1 against 5 with the scroll harness; no csproj change while another session edits it. | `Paperbunkr.ScrollHarness` prints a GC line (pause total, collections, longest pause, heap, fragmentation). Results are in `docs/code-comment-audit.md`. |
