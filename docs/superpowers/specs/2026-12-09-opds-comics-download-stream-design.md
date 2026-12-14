# OPDS for comics: download, queue and page streaming (2026-12-09)

Status: **implemented (services), UI open**. Built for a PR to `heisehis/PaperBunkr`. Changes made while building are
marked *Built:*.

## Why

Paperbunkr already reads OPDS catalogs (`src/Paperbunkr.App/Services/Opds/`), but only for the Books side:
`OpdsClient.ChooseAcquisition` ranks EPUB, FB2, MOBI and PDF and drops everything else, so a CBZ/CBR entry in a
Komga, Kavita or Calibre-Web catalog shows no download button, and downloads go one at a time through
`BookFolderScanService`. There is no way to read a catalog comic without downloading it first.

This adds, for comics: download into the comic library, one persistent download queue for every OPDS download (comics
and books), and page streaming (OPDS-PSE) so a comic can be read from the server before or without downloading it.

It does **not** add scraping of comic or manga websites. That stays out of scope, as the README states; OPDS is a
standard feed a server owner publishes on purpose.

CE parity: ComicRack CE has no OPDS client, so there is nothing to match; this is a deliberate addition. (The CE
reference tree was not available in this session to re-check.)

## Decisions (design round with the user, 2026-12-09)

| # | Question | Decision |
|---|----------|----------|
| 1 | Which direction first | OPDS for comics (download, queue, streaming). Paperbunkr-to-Paperbunkr streaming via `Paperbunkr.Sharing` later; website sources not at all. |
| 2 | UI | **Build the services now, decide the UI later.** Nothing here requires remote comics to appear in the Library grid. The existing Books catalog screen keeps working unchanged. |
| 3 | Progress while streaming | Saved locally; pushed to the server where the server supports it. |
| 4 | Queue | Yes, **one queue** for all OPDS downloads, books and comics. |
| 5 | Test server | A local Komga, run by Claude for testing; the user does not need one. |
| 6 | Delivery | PR to the owner's repo. |
| 7 | Where the catalog browser opens from | Deferred with the rest of the UI. |

## Design

### A. Comic downloads

- `OpdsClient.ExtensionFor` learns the comic types: `.cbz` (`application/vnd.comicbook+zip`, `application/x-cbz`),
  `.cbr` (`application/vnd.comicbook-rar`, `application/x-cbr`), `.cb7` (`application/x-cb7`), and the same extensions
  on the link path. Komga and Kavita also serve plain `application/zip` for CBZ; that maps to `.cbz`.
- New `OpdsTarget { Comics, Books }`. `ChooseAcquisition(links, target)` ranks per target: Comics prefers CBZ, CB7,
  CBR, then PDF; Books keeps today's order. A new `OpdsClient.TargetFor(entry)` picks the default: Comics when the best
  link is a comic archive, otherwise Books. PDF defaults to Books (today's behaviour); the caller can override.
- Comic downloads go to a **comic download folder** (new `AppSettings.OpdsComicDownloadFolder`; default
  `<first WatchedFolder>/Paperbunkr Downloads`, else `Documents/Paperbunkr Downloads`), in a subfolder per series
  when the entry names one. The file is imported with `LibraryFolderScanner.ImportNewFilesAsync`, the same path
  drag-and-drop and the live folder watcher use.
- Metadata: the `ComicInfo.xml` inside the file wins. OPDS entry fields (series, series index as number, authors as
  Writer, summary, published date, language) only fill fields that are still empty after import, the same rule
  `OpdsDownloadService.ApplyMetadata` uses for books.
- `OpdsDownload` gets a nullable `IssueId` beside `BookId`, so "already downloaded" works for both.

### B. One download queue

- New table `OpdsDownloadJob`: `CatalogId`, `EntryId`, entry snapshot (JSON, so a job can run without refetching the
  feed), link href and type, `Target`, `Status` (`Queued`, `Running`, `Paused`, `Failed`, `Done`, `Cancelled`),
  `BytesDone`, `BytesTotal`, `Attempts`, `Error`, `CreatedUtc`, `FinishedUtc`, `SortOrder`.
- `OpdsDownloadQueue` (App service, singleton) runs **one job at a time** in order. Enqueue skips an entry that
  already has a `Done` job or an `OpdsDownload` row for the same catalog and entry.
- Resume: the partial file stays as `<name>.part`. On resume the queue sends `Range: bytes=<size>-`; on `206` it
  appends, otherwise it restarts from zero.
- Restart safety: at startup, `Running` jobs go back to `Queued`. Failures retry three times with 30 s, 2 min and
  10 min delays, then stay `Failed` until retried by hand. A `401`/`403` fails at once (wrong password), without
  retries.
- The download itself does not take the `HeavyJobLane` (it is network-bound). The import step that follows does,
  like other imports.
- Progress is reported through `IActivityService` as one job per queue run ("Downloading 3 of 12"), so it appears in
  the Activity Centre with no new UI.
- **Download a whole feed:** `EnqueueFeedAsync(catalog, feedUrl)` walks the feed and every `next` page and queues
  each downloadable entry. A cap (default 500 entries) stops a mistaken "download the whole server".
- *Built:* the Books screen still calls `OpdsDownloadService.DownloadAsync` directly, unchanged. Moving it onto the
  queue changes what the user sees (a click can wait behind a long series), so it belongs to the UI round.
- *Built:* a file that downloaded but failed to import keeps its path; Retry imports it again without downloading.
  `401`/`403`, `404`, other `4xx` except `408`/`429`, and unreadable formats fail without retries.

### C. Page streaming (OPDS-PSE)

*Built, checked against Komga's source* (`gotson/komga`, `OpdsController.kt`, `BookController.kt`,
`BookLifecycle.kt`; a live Komga could not be run in the cloud container):

- Komga's stream link is `rel="http://vaemendis.net/opds-pse/stream"`, `href` ending
  `/opds/v1.2/books/{id}/pages/{pageNumber}` (plus `?convert=jpeg` when pages are mixed), with `pse:count`,
  `pse:lastRead` and `pse:lastReadDate`. There is no `{maxWidth}`; the parser fills one if another server sends it.
- Page numbers in the stream URL **count from 0** (Komga adds 1). `pse:lastRead` is Komga's read-progress page,
  which **counts from 1**.
- **Komga does not record progress from page fetches.** The spec's guess was wrong. `KomgaProgressPusher` sends
  `PATCH /api/v1/books/{id}/read-progress` with `{"page": n+1, "completed": false}`, or `{"completed": true}` on
  the last page, recognising Komga by its stream URL. Other servers keep progress locally only.
- `OpdsStreamSession` (App service) fetches page *n*, prefetches the next two, keeps pages within four of the
  current one and refetches a page whose fetch failed. `StartPage` takes the further of the local and server values.
- Progress: table `OpdsStreamProgresses` (`CatalogId`, `EntryId`, `Title`, `LastPage` counted from 0 like
  `Issue.LastPageRead`, `PageCount`, `UpdatedUtc`). It is **not** an `Issue` row. When a streamed comic is
  downloaded, its progress is copied into the new issue if it is further.
- The Engine-style `ImageProvider` for the reader was **not built**: opening the reader on a stream is a UI
  decision, and a provider with nothing calling it would be dead code.

## Testing

- Unit tests in `Paperbunkr.App.Tests` (extending `OpdsTests.cs`) with a fake `HttpMessageHandler`: comic type
  mapping and ranking, target choice, queue ordering, skip-if-downloaded, restart reset, Range resume (206 and 200),
  retry and the no-retry on 401, feed walk with `next` and the cap, PSE parsing and the template fill, stream cache.
- Data tests for the two migrations on a synthetic database.
- *Built:* a real CBZ through the real `LibraryFolderScanner`; Data migration tests and App lint tests.
- Still to do by hand on Windows: a run against a real Komga (browse, download, queue a series, restart
  mid-download, stream, check Komga shows the progress) and against Kavita.

## Out of scope

- Any UI change (catalog browser placement, queue view, a "streamed" reader entry). To be designed separately.
- Remote comics in the Library grid.
- Streaming between two Paperbunkr installs (`Paperbunkr.Sharing`); later, separately.
- Website sources (Mihon-style); not planned.

## Build order

*Built:* one PR with a commit per step (A, B, C), since the session can push only one branch.

## Open for the UI round

- Show streamed comics beside downloaded ones, or only in the catalog browser (recommended: browser only).
- Open the catalog browser from Comics as well as Books.
- A queue view (pause, resume, cancel, retry) and "Download all" on a feed.
- Opening the reader on a streamed comic, and a "Keep" button that queues the download.
- Moving the Books screen's direct download onto the queue.
- A setting for the comic download folder.
