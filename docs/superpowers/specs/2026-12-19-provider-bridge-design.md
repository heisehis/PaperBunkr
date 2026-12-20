# Provider Bridge: Linking VerseDB, Metron and ComicVine Records

**Status:** Approved by the user in the 2026-12-19 grilling session; review gate waived ("no need for me to review, I trust you")
**Date:** 2026-12-19
**Part of:** three specs. This is spec 1 of 3 (bridge, then VerseDB account sync, then pull list and Wanted merge). Comments and reviews are parked: VerseDB's API has no read or write path for them ("Review submission/editing ... web-only").

## Problem

A comic scraped from VerseDB lives only in VerseDB's identifier space. VerseDB publishes no ComicVine, Metron or GCD id on any object (verified across the series, issue, title, publisher and barcode docs on 2026-12-19). So a VerseDB-scraped series never joins the Metron universe and event graph: its universes stay evidence-only, its story arcs stay unattached to a universe, and continuity relationships cannot be built from it.

Metron and ComicVine bridge through Metron's `cv_id` and `gcd_id`. VerseDB has no such field. The one identifier both Metron and VerseDB carry on an issue is the barcode (UPC, and for bound editions the ISBN).

## Goals

- After a VerseDB scrape, automatically find the Metron counterpart of the issue by barcode, link the issue and its series, and collect Metron's universe evidence for the same local issue.
- Turn repeated, consistent universe evidence into an automatic provider-universe link that the user can undo.
- Keep every ambiguous case reviewable, never guessed.

## Non-goals

- Name-only automatic linking of any kind.
- A VerseDB-to-ComicVine crosswalk (ComicVine stays reachable through Metron's `cv_id` as today).
- Series-link suggestions from names, and the review queue for them (Stage 2 below).
- Comments, reviews, account sync, pull list (specs 2 and 3).

## Decisions (from the grilling session)

1. **Certain links are automatic.** A VerseDB issue and a Metron issue that carry the same barcode are the same issue. Link the issue ids and, from that, the two series.
2. **One hit only.** A lookup that returns zero or more than one Metron issue links nothing. A series that would link to a second local series goes to review, not "first owner wins".
3. **Universes auto-link at 3 agreeing issues.** This deliberately relaxes the 2026-12-17 rule "suggest, never auto-merge". It applies only when three or more distinct local issues carry the same (Metron universe, VerseDB universe) pair and neither universe is paired with any other universe anywhere in the evidence. Everything else stays a suggestion. Every automatic link is recorded and undoable.
4. **Events follow membership.** An event's universe is whatever its member series' continuity is. Accepting a provider universe link adds the supporting series to the continuity, which is what ties VerseDB-scraped events to a universe. No second, stored event-to-universe field is introduced.
5. **Leaving the library.** An automatic link's evidence is re-counted each run from issues that still exist. A link whose evidence falls below the threshold is flagged for review; it is not deleted.
6. **Unmatched items** (manga, indie books without a Metron counterpart) stay VerseDB-only. That is a normal state.

## Identifier rules

- Barcode comparison uses digits only. Two barcodes match when they are equal, or when the shorter has at least 12 digits and is a prefix of the longer (a 12-digit UPC against a UPC with its 5-digit add-on). Fewer than 12 digits never matches.
- ISBN comparison uses digits only; ISBN-10 and ISBN-13 forms of the same book are converted to ISBN-13 before comparing.
- A Metron hit is accepted only after its issue details are fetched and their UPC or ISBN is confirmed against the local value with the rules above. This protects against a lookup filter that Metron silently ignores.

## Components

### ProviderIssueBridge (Data/Metadata)

Input: a local issue id, a Metron issue lookup, a Metron details fetcher. Preconditions: the issue has a VerseDB issue id, no Metron issue id, and a usable barcode.

1. Look up Metron issues by UPC; if none or if no UPC, by ISBN.
2. Require exactly one hit. Fetch its details. Confirm the identifier.
3. Attach the Metron issue id to the local issue.
4. Series: attach the hit's Metron series id to the local series when the series has no Metron id and no other local series owns it. If another local series owns it, record a conflict and attach nothing.
5. Write Metron's universe and story-arc evidence for the same local issue (`IssueUniverseEvidenceSync`, `IssueProviderStoryArcEvidenceSync`). Do not call the Metron continuity resolver, which can create a continuity from a name.
6. Return a result describing what happened (linked, no barcode, no hit, ambiguous, mismatch, series conflict, Metron unavailable) for the scrape summary.

Network failures, a missing Metron connection or a rate-limit response return a non-linked result and never fail the scrape.

### Hook

The orchestrator calls the bridge after applying a VerseDB issue, through an optional `ProviderBridge` hook supplied by the scrape coordinator when Metron credentials exist. Scraping itself is unchanged when the hook is null.

### Auto-linking universes

`ContinuityUniverseLinkSuggestionResolver.AutoAccept` evaluates the same evidence join the suggestion list uses. A pair auto-links when it has at least 3 distinct issues, is not dismissed, passes the existing continuity conflict checks, and both universes are exclusive to each other in the evidence. It calls the existing `Accept`, then records a `ContinuityUniverseAutoLink` row (Metron universe id, VerseDB universe id, continuity id, issue count, accepted date). It runs after the bridge finishes a batch and when the user opens the check screen.

`Undo` removes the VerseDB identity from the continuity, removes the series memberships that this link added (recorded on the row), adds a dismissal for the pair and deletes the auto-link row. A link whose evidence later falls below the threshold sets `NeedsReview` on its row and shows in the suggestions list.

### Data

One new table, `ContinuityUniverseAutoLinks`: `Id`, `MetronUniverseId`, `VerseDbUniverseId`, `ContinuityId`, `AddedSeriesIds` (comma-separated local series ids this link added), `IssueCount`, `AcceptedAt`, `NeedsReview`. Unique on (`MetronUniverseId`, `VerseDbUniverseId`). Additive migration; nothing existing changes.

## Surfaces

- Shared universes tab in Suggestions: a new "Linked automatically" list above the suggestions, each row naming both universes, the issue count and an Undo button.
- Scrape summary line: "Linked N VerseDB issues to Metron by barcode."

## Stage 2 (written here, built after Stage 1 is verified)

Name-and-year series-link suggestions with a dismissal table and a "Provider links" queue on the Continuity screen: candidates ranked by `TitleNormalizer`, start year within one year and publisher equality, shown with evidence, never confirmed by a name alone.

## Error handling

- Metron not connected: bridge is skipped, once-per-run note in the scrape summary.
- Rate limit or transient failure: skip the issue, retry on the next scrape. No retry loop.
- Conflicts are surfaced; nothing is overwritten.

## Verification

Tests with fake lookups and an isolated database (no network):

- Barcode equality rules (12-digit vs add-on, short codes, ISBN-10 vs 13).
- Single hit links the issue and series ids; zero hits, two hits and a mismatched identifier link nothing.
- A series id owned by another local series records a conflict and leaves both untouched.
- Metron universe evidence is written for the same local issue, and no continuity is created or changed by the bridge itself.
- Re-running the bridge is idempotent.
- Auto-link requires 3 issues, refuses a pair whose universe appears in another pair, refuses dismissed pairs, and honors the existing continuity conflict checks.
- Undo restores continuity membership and records a dismissal.
- Falling below the threshold flags the link without removing it.
- Migration test for the new table.

## Open items

- ISBN lookup on Metron relies on its `isbn` issue filter. If Metron ignores it the result list is large, no single hit is found and nothing is linked, which is safe but unproductive. To be confirmed against a real Metron response.
- Whether a free, ad-free app counts as non-commercial under VerseDB's terms is undefined in their terms. The user states Paperbunkr is free, sells nothing and shows no ads; written confirmation from VerseDB remains the user's call.

## Addendum: catch-up run and series-number matching (approved 2026-12-19)

The first build linked only comics scraped after it shipped. A read-only check of the user's library found 176 VerseDB comics, 174 with a UPC, none with an ISBN, and 126 without a Metron link, 67 of them in series that already carry a Metron series id. Only 3 VerseDB comics carry VerseDB universe evidence, so universe linking from VerseDB tags will rarely fire.

- **Catch-up run.** A "Link VerseDB comics to Metron" button on the Shared universes tab runs the bridge over every VerseDB comic without a Metron link, as a cancellable activity job, at Low priority. It stops after three consecutive Metron failures.
- **Series and number.** When the barcode finds nothing (or there is none) and the local series already has a Metron series id, the Metron issue is looked up by series id and issue number. It is accepted only as a single hit whose series and number agree, whose cover year is within one year, and whose barcode does not contradict the local one.
- **Metron universes.** A linked comic now goes through the same universe membership step as a Metron scrape (matched by Metron universe id only), which is what ties its series, and so its events, to a universe.
- Name-and-year suggestions are still not built.
