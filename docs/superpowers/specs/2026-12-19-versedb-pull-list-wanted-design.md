# VerseDB Pull List and Wanted Merge

**Status:** Approved by the user in the 2026-12-19 grilling session (review gate waived); first slice built
**Date:** 2026-12-19
**Part of:** spec 3 of 3, after the [provider bridge](2026-12-19-provider-bridge-design.md) and the [account sync](2026-12-19-versedb-account-sync-design.md).

## Goal

VerseDB series can be tracked and followed in Wanted exactly like Metron and ComicVine series, the user's VerseDB pull list stays in step with the series they follow here, and the Pull list tab shows where each series is tracked, including "Metron + VerseDB" when both providers refer to the same local series.

## What exists today that this builds on

Wanted tracks a series per provider as a `WatchedSeries` keyed by (`Provider`, `ExternalVolumeId`), refreshes its catalog through an `IComicProvider`, and turns catalog issues of followed series into wanted issues. `ComicProviderFactory.Create` returned null for VerseDB, so a VerseDB series could not be searched, tracked or refreshed. The weekly release feed (`PullListRelease`, This week and Releases tabs) is single-provider by design: `PullListService.Store` removes other providers' rows and `ListProvider` returns one provider.

## Decisions

- Keep one `WatchedSeries` row per provider. A series followed on both providers is two rows that the Pull list tab shows with a combined badge once both rows resolve to the same local series (through `WatchedSeries.SeriesId` or a stored provider series id). No schema change to Wanted, no name-based merging.
- Metron's pull list rules apply to VerseDB: unfollowing here removes the series on VerseDB when it was linked; removing it on VerseDB only unfollows it here; a series found only on VerseDB is followed here.
- VerseDB manga series use the same flow as comics. Their volumes are issues in VerseDB's catalog, so the catalog refresh and wanted promotion need no manga special case.
- VerseDB has no weekly release endpoint. Upcoming issues of a followed VerseDB series come from its catalog (series issue list with release dates), not from the This week and Releases feed.

## Built (first slice)

- `VerseDbComicProvider` (`IComicProvider`): series search, series lookup, series issue list with release and cover dates, issue details. `ComicProviderFactory.Create(VerseDB)` now returns it when a token is saved, so searching, tracking and refreshing a VerseDB series works in Wanted.
- `VerseDbPullListSync`: reads `GET /user/pull-list` (canceled entries ignored), adds followed local VerseDB series with `POST /pull-list/items`, removes unfollowed linked ones with `DELETE /pull-list/items/{series}`, follows remote-only series locally (linked to a local series that carries the VerseDB series id), and unfollows locally what was removed remotely. Links live in `AccountSyncLinks` (kind `PullListSeries`). Budget 60 writes a run; 401, 403 (names `write:pull-list`) and 429 stop the run.
- `AppSettings.VerseDbSyncPullList` with a Pull list switch in Preferences > Connections > VerseDB; the pull list step runs inside the hourly VerseDB sync and Sync now.
- `WatchedSeriesSources`: provider badge on Pull list rows ("VerseDB", "Metron", or "Metron + VerseDB" when two rows share a local series; ComicVine alone shows nothing).

## Not built (open)

- VerseDB entries in the This week and Releases feed. This needs `PullListService.Store` and `ListProvider` to become per-provider, which changes behaviour covered by many existing tests; it is its own change.
- A "Wanted" source tag on individual wanted issues, and a "this series is on Metron only / VerseDB only" filter.
- Manga volume release timing: VerseDB documents `release_date` per issue/volume but no schedule; behaviour is unverified against real manga data.
- Series-name suggestions for linking a Metron series to a VerseDB series that share no barcode evidence (bridge Stage 2).
- A notice when VerseDB removals unfollow series here (the names are in the sync summary only).

## Verification

Data tests with a fake pull list API and an in-memory API stub: follow, adopt, remote-only follow with local series link, canceled ignored, local unfollow removes remotely, remote removal unfollows locally, refused write names the scope, switched off; provider mapping of series, issues and dates and failure translation; badge rules (single provider, shared local series, same name stays separate). Not verified: any live VerseDB response shape for `user/pull-list` beyond the documented fields, or the Pull list tab on screen.
