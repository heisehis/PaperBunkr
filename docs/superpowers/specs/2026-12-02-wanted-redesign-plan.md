# Wanted redesign - Implementation Plan
*Implements: docs/superpowers/specs/2026-12-02-wanted-redesign-design.md*

All four slices are built in one pass (the user asked for everything), so the spec's "one migration per slice" becomes **one migration**
(`AddWantedRedesign`) carrying every column; the slices stay as the build order. Skills: `paperbunkr-design-language` and `avalonia`
(`avalonia-xaml`, `avalonia-data-binding`, `avalonia-pro-max/review-checklist`) for every view step. No code comments.

## Step 0: Data model and migration
**Files:** `Data/Entities/AppSettings.cs`, `Data/Entities/PullListRelease.cs` (PullListRelease + ReleaseSeriesInfo),
`Data/Entities/WatchedSeries.cs`, `Data/Entities/WatchedSeriesPauseReason.cs` (new), `Data/PaperbunkrDbContext.cs` (only if a column
needs configuring), `Data/Migrations/*_AddWantedRedesign.cs` (+ Designer, snapshot) via `dotnet ef migrations add`,
`Data.Tests/AddWantedRedesignMigrationTests.cs` (new).
**What:** `AppSettings.WantedDownloadHintDismissed`; `ReleaseSeriesInfo.SeriesType`, `.Status`; `WatchedSeries.StopAfterIssue`,
`.PauseWhenEnded` (CLR `= true`, migration `defaultValue: true`, no `HasDefaultValue`), `.PausedReason`; `PullListRelease.Price`,
`.PriceCurrency`, `.PriceFetchedAt`.
**Verify:** migration test (existing rows get PauseWhenEnded = true, saving false round-trips), `PullListServiceTests`.

## Slice A

### A1: Readiness, digest and #1 rules (Data)
**Files:** `Data/Acquisition/AcquisitionReadiness.cs`, `Data/Acquisition/WeeklyDigest.cs`, `Data/Acquisition/NewIssueRules.cs` (new);
tests `Data.Tests/Acquisition/WeeklyDigestTests.cs`, `NewIssueRulesTests.cs`.
**What:** `HasDownloadService` (Enabled + Prowlarr URL + key), `HasReleaseSource`; `WeeklyDigest.Build(context, weekStart, today)` returning the
followed releases, new #1s, order-by list (FOC in the next 7 days, followed or requested), arrived wants (last 14 days, unread), with the
week's cost; `NewIssueRules.IsNewNumberOne(number, seriesType)` and `ChipFor(seriesType)`.
**Depends on:** Step 0.

### A2: New-release notice shared by both paths
**Files:** `App/Services/WantedNotices.cs` (new), `App/Services/AcquisitionActivityBridge.cs`, `App/Services/Scheduling/WeeklyReleasesTask.cs`,
`App/ViewModels/MainViewModel.cs`; tests `App.Tests/WeeklyReleasesTaskTests.cs`.
**What:** one alert builder with the per-ISO-week dedupe key; the weekly task raises it through a hook set by MainViewModel.

### A3: View model: tabs, header, setup, Queue gating
**Files:** `App/ViewModels/WantedScreenViewModel.cs`, `.Queue.cs`, `.Series.cs` → `.PullList.cs`, `.ThisWeek.cs` (new), `QueueItems.cs`,
`MainViewModel.cs` (refreshReleases delegate = `Scheduler.RunNowAsync(WeeklyReleases)`); tests `WantedScreenViewModelTests`, `WantedThisWeekTests` (new).
**What:** `WantedTab { ThisWeek, Releases, PullList, Queue }` (ThisWeek default); `PrimaryActionText` + `PrimaryActionCommand`; `HasReleaseSource`,
`ShowDownloadHint`, `DismissDownloadHint` (saved); Queue chips hidden without a download service; ThisWeek collections.

### A4: Views
**Files:** `App/Views/WantedScreen.axaml`, `Views/WantedTabs/ThisWeekView.axaml` + `.axaml.cs` (new, same step), `SeriesView` → `PullListView`
(+ `.axaml.cs`), `QueueView.axaml` (banner removed); `WantedScreen.axaml.cs` (F5 on This week).
**Verify:** `XamlConsistencyLintTests`, headless render, `WantedScreenFocusTests`, `WantedInMainWindowTests`.

### A5: Home section
**Files:** `App/Models/HomeLayout.cs`, `ViewModels/Home/HomeSections.cs`, `ViewModels/HomeScreenViewModel.cs`, `Views/Home/PullListThisWeekSection.axaml`
(new), `Views/Home/HomeSections.axaml`, `MainViewModel.cs` (goWanted).
**Verify:** `HomeLayout` tests, home VM test for the section.

## Slice B

### B1: Series type and status
**Files:** `Data/ComicVine/PullListSource.cs`, `MetronClient.cs` (`GetSeriesInfoAsync`), `PullListService.cs` (store + incomplete rule).
**Verify:** `PullListServiceTests`, `MetronClientTests`.

### B2: Releases chips and #1 badge
**Files:** `WantedScreenViewModel.Releases.cs`, `ReleasesView.axaml`. **Verify:** `WantedReleasesTests`.

### B3: Order by shelf and pull sheet
**Files:** `Data/Acquisition/PullSheetFormatter.cs` (new), `.ThisWeek.cs`, `ThisWeekView.axaml`. **Verify:** `PullSheetFormatterTests`.

## Slice C

### C1: Follow rules
**Files:** `Data/Acquisition/FollowRules.cs` (new), `PullListService.cs`/`WantedService.cs` (stop-after cap in promotion),
`WeeklyReleasesTask`, `Daemon/Services/AcquisitionCycle.cs`, `App/Services/SmartLibraryReactions.cs`. **Verify:** `FollowRulesTests`.

### C2: Pull list tab
**Files:** `.PullList.cs`, `PullListView.axaml`, `.ContextMenu.cs`, a stop-after prompt (existing prompt dialog). **Verify:** `WantedPullListTests` (new).

### C3: Metron two-way and mark
**Files:** `Data/ComicVine/MetronAccountSync.cs` (report gets `UnfollowedRemotely`), `App/Services/MetronAccountSyncRunner.cs` (alert),
`.PullList.cs`/`.Releases.cs` (mark). **Verify:** `MetronAccountSyncTests`.

## Slice D

### D1: Prices and weekly cost
**Files:** `PullListSource.cs` (`GetIssuePriceAsync`), `MetronClient.cs`, `ComicVineClient.cs`, `Data/Acquisition/ReleasePriceFetcher.cs` (new),
`PullListService.RunWeeklyAsync`/`FetchRangeAsync`, This week cost text. First a live probe of one Metron issue's detail JSON for the field names.
**Verify:** `ReleasePriceFetcherTests`.

### D2: Request preview
**Files:** `Data/Acquisition/RequestPreview.cs` (new), `App/Views/Dialogs/RequestPreviewDialog.axaml` (+ .cs), `SeriesMissingIssuesViewModel.cs`,
`ReadingListPageViewModel.Manage.cs`/`ArcRequestService.cs`, `CollectionGapsViewModel.cs` + `LibrarySection.axaml`. **Verify:** `RequestPreviewTests`.

### D3: Arrived
**Files:** `.Queue.cs`, `QueueItems.cs` (stage Arrived, filter Ignored), `.ThisWeek.cs`, `ThisWeekView.axaml`. **Verify:** `WantedQueueTests`.

## As built (2026-12-02)

All steps done, uncommitted. Deviations from the design:
- The request preview reuses the existing confirm dialog (it already lists items) instead of a new `RequestPreviewDialog`; a series page keeps its
  inline confirm because its missing list already is the preview.
- "From your pull list" includes releases you requested, not only followed series (matches the pull sheet and the cost).
- Order by and Arrived stack below the shelves instead of sitting side by side, so neither leaves an empty half at 1366 px.
- `IPullListSource.GetIssuePriceAsync` is a default interface method returning null, so ComicVine and test fakes need no change.
- On-screen week fetches price at most 8 issues (Metron's pacing is about 18 calls a minute); the weekly run prices up to 40.

## Finish
`XamlConsistencyLintTests`, `ThemeHardcodedColorLintTests`, touched classes only; scan the diff for comments; `docs/paperbunkr-todo.md`
entry; memory; build into bin.
