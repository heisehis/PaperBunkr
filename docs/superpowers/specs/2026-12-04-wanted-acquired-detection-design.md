# Wanted: detect acquired issues automatically - design

Date: 2026-12-04. Status: built, uncommitted, not seen in the running app. Agreed in one design round (all five recommendations accepted).

## Problem

A wanted issue whose file the user added, scraped and organized stayed "Wanted". `WantedService.CloseOwned` ran only inside the
acquisition cycle (never while acquisition is off), and it matched only through `WatchedSeries.SeriesId`, a name match made when the issue
was requested. Series the user did not own at that time had no link, so nothing ever matched.

## Design

- **Matching** (`LibraryMatcher`, first hit wins):
  1. A library issue carrying the wanted issue's Metron/ComicVine issue id (`ComicMetadataExternalId`, kind Issue).
  2. The tracked series' existing link to a library series, then the issue number.
  3. A library series carrying the tracked series' id, including the ComicVine id Metron lists for a series (`ReleaseSeries.ComicVineId`),
     in both directions. The link is saved on `WatchedSeries.SeriesId`.
  4. Exactly one library series with the same name key (`SeriesNames.Key`); when both years are known they must be within a year (the
     library side uses its earliest issue year).
  Placeholders and missing files never count.
- **Statuses:** Wanted, Snatched, Downloading, Failed and Ignored ("I have this") become Imported with `IssueId` and `ImportedAt`.
- **When:** after a library scan that added or updated files, after a scrape (`SmartLibraryReactions`), when the Wanted screen loads, in the
  weekly releases task and in the acquisition cycle. One Activity notice per batch ("N wanted issues are now in your library", Open Wanted).
  Background checks refresh an open Wanted screen; a screen refreshing itself does not signal others.
- **Display:** the Queue's Arrived stage and the This week shelf are now "In your library" with a checkmark chip and Read; release tiles you
  own (wanted or not) show a checkmark "In your library" chip and no Request button.

## Testing

`OwnedWantedDetectionTests` (Data, 6) and `WantedRedesignViewModelTests.AWantedIssueAddedToTheLibrary_IsMarkedInYourLibrary_WithoutIHaveThis`.
