# Wanted redesign - design

Date: 2026-12-02. Status: built 2026-12-02 (uncommitted, not seen in the running app); see the plan for deviations. Pitch: `2026-12-02-wanted-pitch.md`. Decided in three grilling rounds with the user,
with mockups (This week layout A "stacked shelves", Pull list layout A "one list, rules in a row menu").

## Goal

Wanted stands on its own with a Metron login. A download service (today Prowlarr + qBittorrent) is an optional later layer: the screen
is a complete pull-list tool without one. Nine of the ten pitch ideas are in; following creators and characters is cut (see Out of scope).

ComicRack CE has no wanted list, pull list, release calendar or acquisition (checked in `_reference/ComicRackCE`; the nearest things are
the Help > News feed reader and the smart-list gap matchers), so there is no CE behaviour to match. This is a Paperbunkr feature.

## Facts this design rests on

- Metron's weekly list (`GET issue/?store_date_range_after/before`) rows carry id, series {id, name}, number, cover_date, store_date,
  image, cover_hash, and the code reads foc_date. No price, no variants, no series type, no credits.
- Variants are covers of one issue in Metron, not separate list rows, so there is nothing to hide.
- Series detail (`GET series/{id}/`, already called by `GetSeriesInfoAsync` and cached in `ReleaseSeriesInfo`) carries `series_type`
  and `status`; issue detail carries the price. Price and the field names `price` / `price_currency` must be confirmed with a live probe
  (`tools/Paperbunkr.MetronCheck`) before slice D is built.
- Metron rate limits: 20/minute burst, about 5,000/day sustained; `MetronHttp` and `MetronQuota` already pace and stop low-priority work.
- Metron account sync's pull list is series-level. Additions go both ways; removals only go local → Metron (`MetronAccountSync.SyncPullListAsync`
  marks a remote removal `RemovedRemotely` and does nothing else).
- `WatchedSeries.IsPaused` exists and is honoured by promotion, but nothing sets it.
- `WantedService.CloseOwned` already closes owned wants as `Imported` with `ImportedAt`.
- Up next (`UpNextResolver`) is derived from reading history; issues cannot be pushed into it.
- Home has a keyed section system (`HomeSectionKey`, `HomeLayout`, `HomeSectionTemplateSelector`).
- Collection gaps (`CollectionGapsViewModel`) is local only and has no request action.

## Terms

- **Followed**: `WatchedSeries.WatchFutureReleases`; its new issues are requested automatically. **Tracked only**: a `WatchedSeries`
  without that flag.
- **Download service connected**: `AcquisitionSettings.Enabled` and a Prowlarr address and API key. One yes/no; more services are a
  later project. Put it behind one helper, `AcquisitionReadiness.HasDownloadService(context)`, that every screen asks.
- **Release source**: `PullListSourceFactory.Create` - Metron when logged in, else ComicVine, else none.
- **Week**: Monday to Sunday (unchanged). Wednesday is highlighted as release day.

## Screen structure

Tabs, in order: **This week** (default), **Releases**, **Pull list** (was Series), **Queue**. The screen opens on This week; within a
session it returns to the tab last used. Tabs keep `Button.tab` in a `Spacing="20"` strip, so `TabStrip.Step` drives them.

### Header

- One primary button. With a download service: **Search now** (runs the acquisition cycle, which also refreshes the list). Without:
  **Refresh releases** (runs the "Fetch weekly releases" scheduled task now through the scheduler, so it shows in Activity).
- F5 on This week runs the same refresh; F5 on Releases keeps fetching the shown week (built 2026-12-02).

### Setup checklist (replaces the "Automatic searching is off" banner)

- **No release source:** This week shows a card: "Connect Metron to see this week's comics", with a button to Preferences → Connections.
  It is the only content of This week until a source exists.
- **No download service:** a single quiet line under the header: "Connect a download service to fetch issues automatically" with
  Open Acquisition settings and Dismiss. Dismissal is saved (`AppSettings.WantedDownloadHintDismissed`) and holds until a service is
  connected. If a service is configured but acquisition is switched off, the same line says searching is switched off.
- The old in-memory `ShowSearchOffBanner` goes.

### This week (layout A, stacked shelves)

One column of sections, each hidden when it has nothing and when its slice hasn't landed. No section scrolls sideways; a shelf shows as
many covers as fit and "See all" opens Releases on this week (with Followed only for the first shelf).

1. **From your pull list · Wed Dec 2** - releases this week from followed series, covers with a blue follow ring. Header line: count and,
   from slice D, the week's cost. With nothing followed: "Follow series to build your pull list" pointing at the next shelf.
2. **New #1s this week** - issue number 1 of a series whose type is Ongoing, Limited or One-shot (by Metron's type names; an unknown type
   counts, so ComicVine lists still show #1s). Each tile has Follow.
3. **Order by** (slice B) - followed or requested releases whose FOC date is within the next 7 days, sorted by FOC date, with
   **Copy pull sheet**.
4. **Arrived** (slice D) - wanted issues that reached the library in the last 14 days (`Imported`, `ImportedAt`), each with Read; an issue
   leaves the strip once it is read.

Tile actions match Releases (Request, Follow, Hide, context menu). Covers use `RemoteCoverSource`.

### Releases

Unchanged shelf and calendar, plus:
- **Series-type chips** (slice B): All / Ongoing / Limited / One-shot / Collected (TPB, HC, Omnibus, Graphic novel)
  / Other. Built from `ReleaseSeriesInfo.SeriesType`. Hidden when the source is ComicVine.
- **#1 badge** on new #1 tiles (slice B) and a **New series** chip that shows only them.
- **Metron mark** on tiles of series on the user's Metron pull list (slice C), only while account sync is on.

### Pull list (layout A)

- Two sections: **Following · N** then **Tracked only · N**. A row: cover, name, publisher · year · next issue and date (or "nothing
  announced"), rule tags, a ⋯ button. Right-click opens the same menu.
- Tags: **Paused**, **Stopped at #N**, **Stops after #N**, **Metron** (on the Metron pull list).
- Menu: Following (check), Pause / Resume, Stop after issue… (small dialog with the number, or Clear), Pause when it ends (check),
  separator, Open series, Stop tracking. Tracked-only rows show a Follow button.
- The Track a series search stays at the top, as today.

### Queue

- Stages: **Wanted**, **Upcoming**, **Downloading**, **Failed**, and new **Arrived** (same set as This week's Arrived); **Ignored** is its
  own filter.
- Without a download service only Wanted, Upcoming and Arrived show, and Grab / candidates / progress are hidden.

## Behaviour

### Follow rules (slice C)

New `WatchedSeries` fields: `StopAfterIssue` (string, null = none), `PauseWhenEnded` (bool, default true for new and existing rows),
`PausedReason` (enum: None, Manual, StoppedAfter, SeriesEnded).

`FollowRules.Apply(context)` (Data) runs before promotion in both the weekly task and the acquisition cycle, and from
`SeriesStatusChanged`:
- **Stop after #N:** promotion skips issues numbered above N. When the library owns or wants #N, the series becomes paused with reason
  StoppedAfter. Numbers compare with the reading-list issue-number key, not as strings.
- **Pause when it ends:** if the linked local series' `Status` is Completed or Cancelled, or (for a Metron-only follow) the cached
  `ReleaseSeriesInfo.Status` is, the series becomes paused with reason SeriesEnded.
- **Resume** clears `IsPaused` and `PausedReason`. A rule that would immediately pause again (series still ended, #N still reached) is
  shown in the menu as the reason, and Resume also clears that rule.
- Pausing keeps existing wanted issues.

### Metron pull list, two-way (slice C)

When account sync is on, a series removed from the Metron pull list is unfollowed here (`WatchFutureReleases = false`); its wanted issues
stay. The sync report lists the names and the runner raises an Activity notice ("Unfollowed Saga, Hellboy: removed from your Metron pull
list"). Paused series stay on the Metron pull list.

### Series type and status (slice B)

`PullListSeriesInfo` / `ReleaseSeriesInfo` gain `SeriesType` and `Status` (strings as Metron names them), read by `GetSeriesInfoAsync`
from the same call. Existing Metron rows without a type count as incomplete, so the existing 1-day retry refills them within the
per-refresh lookup cap. ComicVine leaves both null.

### Prices and weekly cost (slice D)

- `IPullListSource` gains `GetIssuePriceAsync(issueId)` (Metron: issue detail; ComicVine: null). `PullListRelease` gains `Price`
  (decimal?), `PriceCurrency` (string?), `PriceFetchedAt`.
- Prices are fetched only for releases from followed series and releases the user requested, by the weekly task and by a week fetch,
  at low priority, skipping ones already fetched, and stopping on a rate-limit error without failing the run.
- Shown as Metron gives them, no conversion. The week's cost sums releases sharing the most common currency and says "(some prices
  missing)" when any are unknown.

### Pull sheet (slice B)

**Copy pull sheet** copies plain text: a title line with the week, then publishers in order, each followed by lines
`Series #N - order by Mon Dec 7`. A toast confirms ("Copied 9 issues"). `PullSheetFormatter` (Data or App service) builds the text and is
unit-tested.

### Request all missing with one preview (slice D)

- `RequestPreview` (Data): from a set of wanted candidates, builds groups by series with the issues that would be added, already wanted,
  already owned, and can't match. Nothing is written until confirmed.
- `RequestPreviewDialog` (`DialogCard`, Medium): lists the groups and confirms with "Request N issues".
- Used by: a series' missing issues (replaces the inline confirm), story-arc reading lists (`ArcRequestService`), and a new **Request**
  action on Library Health → Collection gaps rows. A gap series uses its `WatchedSeries` when it has one; otherwise its Metron or
  ComicVine series id from `ComicMetadataExternalId`; otherwise it is listed under "can't match: track the series first".

### Notices and Home (slice A)

- The weekly task and the acquisition cycle raise one Activity notice when promotion creates wants: "N new releases from series you
  follow", with Open Wanted. The dedupe key is per ISO week (`wanted-new-releases-{year}-W{week}`) and shared by both paths, so the
  user gets at most one a week. The weekly task gets an alert callback from `SchedulerService` for this.
- Home section **From your pull list this week** (`HomeSectionKey.PullListThisWeek`): the same covers as This week's first shelf; a click
  opens Wanted on This week. On by default, reorderable and hidable, hidden while empty.

### ComicVine fallback

Prices, series-type chips, #1 type filtering and the Metron mark hide when the source is ComicVine. Everything else works.

## Architecture

Approach chosen: keep `WantedScreenViewModel` and its partials; add `WantedScreenViewModel.ThisWeek.cs`; `.Series.cs` becomes
`.PullList.cs`. Logic lives in small Data services that the view model only maps:

| Unit | Layer | Does |
|---|---|---|
| `AcquisitionReadiness` | Data | "download service connected", "release source available" |
| `WeeklyDigest` | Data | builds This week's sections from the cache for a given week |
| `NewIssueRules` | Data | decides a new #1 and maps Metron series types to chips |
| `PullSheetFormatter` | Data | pull-sheet text |
| `FollowRules` | Data | applies stop-after and pause-when-ended |
| `ReleasePriceFetcher` | Data | fetches missing prices for followed/requested releases |
| `RequestPreview` | Data | builds and applies a request preview |
| `RequestPreviewDialog` | App | the shared dialog |

Views: `Views/WantedTabs/ThisWeekView.axaml` (new, with its code-behind in the same step, per the CLAUDE.md build gotcha),
`PullListView.axaml` (renamed from `SeriesView.axaml`), `QueueView.axaml`, `ReleasesView.axaml`.

## Data changes (one migration per slice)

| Slice | Change |
|---|---|
| A | `AppSettings.WantedDownloadHintDismissed` (bool, default false) |
| B | `ReleaseSeries.SeriesType`, `ReleaseSeries.Status` (nullable strings) |
| C | `WatchedSeries.StopAfterIssue` (string?), `PauseWhenEnded` (bool), `PausedReason` (int) |
| D | `PullListReleases.Price` (decimal?), `PriceCurrency` (string?), `PriceFetchedAt` (DateTime?) |

`PauseWhenEnded` defaults to true: set the default in the migration's `AddColumn(defaultValue: true)` and the CLR initializer, not with
`HasDefaultValue(true)` (EF would then treat a saved `false` as unset). Migrations only add columns; `Down()` drops only what `Up()` added.

## Slices

- **A - Wanted without downloads:** the four tabs (Series is renamed Pull list with its current content), This week tab (pull-list and New #1s shelves), header button, setup checklist, Queue stage
  gating, weekly notice, Home section.
- **B - Discovery and ordering:** series type and status lookup, type chips, #1 badge and New series chip, Order by shelf, pull sheet.
- **C - Pull list:** Pull list tab layout, follow rules, Metron two-way removal and mark.
- **D - Closing the loop:** request preview and Collection gaps request, prices and weekly cost, Arrived (shelf and Queue stage).

Each slice gets its own plan, lands working on its own, and updates `docs/paperbunkr-todo.md`.

## UI rules

Follow `paperbunkr-design-language`: type classes, tokens only, 4 px grid and 24 px gutter, `iconButton` for ⋯, `DialogCard` for the stop-after
and preview dialogs, `PopupFit` for menus, `controls:Replace.On` for tab panels, one-shot shelf entrances, 1366 × 768 minimum (shelves
show fewer covers, text trims). Hotkeys only through `IInputService`; no new actions are needed beyond the existing Refresh and tab
stepping. No code comments.

## Error handling

- No source: the Metron card; refresh does nothing and says why.
- Metron rate limit or login refused during refresh, price fetch or series lookup: keep what is cached, stop the low-priority part, and
  report through the existing task failure alert (login) or a quiet job summary (rate limit).
- A week fetch failure keeps today's "Couldn't load this week" state.
- Request preview: a series that can't match never blocks the others.

## Testing

- Data: `WeeklyDigest`, `NewIssueRules`, `PullSheetFormatter`, `FollowRules`, `ReleasePriceFetcher` (fake source, rate-limit stop),
  `RequestPreview`, Metron sync two-way removal, each migration (columns and defaults on a copy of an existing schema).
- App: view-model tests for This week, Pull list menu actions, Queue stage gating, header button choice, hint dismissal; headless render of
  This week and Pull list with `FoundationStyleTests` in default, daylight and matrix; `XamlConsistencyLintTests`; keyboard reach of the
  new tab in `RealWindowKeyboardTests`.
- Run only the touched classes; the full App suite is not run day to day.

## Out of scope

- Following creators and characters: the weekly list has no credits, and getting them needs an issue-detail call per release. A later idea.
- More download services: this design only asks whether one is connected.
- Splitting `WantedScreenViewModel` into per-tab view models: a possible later refactor.
- Price conversion and monthly totals.
