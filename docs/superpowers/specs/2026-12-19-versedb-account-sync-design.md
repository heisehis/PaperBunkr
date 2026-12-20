# VerseDB Account Sync (Tracker)

**Status:** Approved by the user in the 2026-12-19 grilling session (review gate waived)
**Date:** 2026-12-19
**Part of:** spec 2 of 3. Spec 1 is the [provider bridge](2026-12-19-provider-bridge-design.md); spec 3 is the pull list and Wanted merge.

## Goal

VerseDB behaves like a Metron-style tracker. Finished reads and ratings go to the user's VerseDB account, owned comics are registered in their VerseDB collection, open wanted items go to their VerseDB wishlist, and the user can pull their VerseDB reads and ratings back into Paperbunkr. Everything is opt-in, off by default, and never deletes anything on VerseDB.

## Non-goals

- Comments and reviews: VerseDB's API has no read or write path for them.
- Importing the VerseDB library as local issues, or creating files from owned copies.
- Pull list sync (spec 3). VerseDB follows, reading goals and stats.
- VerseDB Connect (OAuth): it issues read-only showcase tokens. Writes need a personal token the user creates by hand.

## Verified API facts (live docs read verbatim 2026-12-19)

- Mark read: `POST /api/v1/issues/{issue_id}/read-status` with optional `read_at` (YYYY-MM-DD, not in the future) and `variant_id`; scope `write:read-status` or `write:lists`. An issue already read keeps its existing date. 422 for an unreleased issue or a future date. 404 "No live issue has this ID."
- Add a copy: `POST /api/v1/issues/{issue_id}/collection`; every field optional (`variant_id`, `personal_rating` in half stars 0.5 to 5, `purchased_at`, `storage_location`, `condition` ...); scope `write:collection` or `write:lists`. `Idempotency-Key` header (UUID) makes retries safe for 14 days; 409 `add_in_progress` or `copy_removed` are possible.
- Update a copy: `PATCH /api/v1/issues/{issue_id}/collection` with `collection_item_id` (query or body) to target a copy; accepts `personal_rating`, `is_read`, `read_at`, `read_undated`.
- Wishlist: `POST /api/v1/issues/{issue_id}/wishlist` with optional `variant_id` (200 when already present); scope `write:wishlist` or `write:lists`.
- Reads for import: `GET /api/v1/user/read-status` (`per_page` max 100; fields `readable_id`, `variant_id`, `read_at`), `GET /api/v1/user/collections` (`collectable_id`, `variant_id`, `personal_rating`, `read_status` filter), scope `read:user` (or `read:showcase`, which hides `personal_rating`).
- Rate limits: writes 150 per hour free (500 PRO); reads 300 per hour free (1,000 PRO). 429 carries `Retry-After`.
- A personal token's selectable scopes could not be read (the creation page blocks automated access). Missing scopes surface as a 403 "Insufficient token scope." on the first write.

## Design

### Provider-neutral sync core (new, Metron untouched)

- `AccountSyncLink`: `Provider`, `Kind` (ReadIssue, CollectionCopy, WishListIssue), `LocalId` (issue id or wanted id), `RemoteId` (VerseDB issue id, copy id when known), `State` (Synced, Rejected), `PushedRating`, `SyncedAt`. Unique on (`Provider`, `Kind`, `LocalId`).
- `AppSettings`: `VerseDbSyncEnabled`, `VerseDbSyncReading`, `VerseDbSyncCollection`, `VerseDbSyncWishList` (all default false).
- Work is derived from state each run, not stored in a separate queue: eligible local issues without a link are the pending set. Restarts lose nothing.

### What gets pushed

An issue is eligible only when it has a VerseDB issue id, is not a placeholder and its file is not missing.

- **Reading:** an issue that `HasBeenRead()` and has no ReadIssue link. Date: the latest Finished reading event date if any, otherwise no date. Sent with `POST read-status`. Newest finished first.
- **Rating (with Collection on):** an eligible rated issue gets its copy created or updated with `personal_rating` rounded to the nearest half star, 0.5 to 5. A rating cleared locally is never sent. A changed local rating is pushed again. With Collection off, no rating is sent.
- **Collection:** an eligible owned issue with no CollectionCopy link gets one copy via `POST collection` with an `Idempotency-Key`. The 201 body's `data.id` is stored as the copy id; one copy per local issue is assumed, and the user's existing VerseDB copies are listed first so a copy they already have is adopted instead of duplicated. A rejected add is remembered and not retried.
- **Wishlist:** open Wanted items whose VerseDB issue id is known (via the bridge) are added to the wishlist. Items without one are counted as skipped.
- Variant: the VerseDB variant id is sent when stored on the issue; otherwise no variant is sent. (Storage of the variant id arrives with the Stage 2 identifier work; until then no variant is sent.)

### Budget and failure

- A run makes at most 120 writes (free-tier cap is 150 per hour) and never starts while remaining-quota headers say fewer than 20 are left. Reads for the import share the 300-per-hour pool.
- 429: stop the run, record the `Retry-After` wait, resume next run. 401: stop and surface "reconnect". 403 on a write: disable that toggle's work for the rest of the run, record the missing scope in the activity line and show it in Preferences. 404 or 422 for one issue: mark its link Rejected so it is not retried until the issue's VerseDB id changes. Other failures retry next run.
- A single-run gate prevents overlapping runs.

### Import (user-triggered)

A button pulls `read-status` and `collections`. For each entry whose remote issue id matches a local issue's VerseDB id:

- If the local issue is not read, mark it read (`IssueReadStateResolver.MarkAsRead`).
- A dated read creates a Finished reading event at that date. An undated read creates no event.
- A local rating is set from `personal_rating` only when the local rating is empty.
- Nothing is ever marked unread or overwritten. Created ReadIssue links stop the pulled reads from echoing back.

### Surfaces

- Preferences > Connections > VerseDB: a Sync section with the four toggles, a Run now button, an Import button, the last-run summary, and the missing-scope notice.
- Activity Center: one job per run, with counts (reads sent, copies added, wishlist added, skipped, rejected, waiting on rate limit).
- Schedule: `versedb-sync` task, hourly, registered in the scheduled task catalog; honours the single-run gate and the quota rule.

## Error handling and safety

Nothing is deleted on VerseDB. The token is never logged. A non-commercial attribution line ("Data from VerseDB") appears in the sync section. The first enabling of Collection shows an estimate ("about N issues, roughly H hours at 120 writes an hour").

## Verification

Tests with a fake VerseDB client and an isolated database: eligibility rules, budget stop, each failure mapping, rating rounding and re-push on change, no rating sent without Collection, idempotent re-run, import never un-reads or overwrites, undated read creates no event, dated read creates one Finished event, 403 disables only the affected toggle.

## Open items

- Whether a free, ad-free app is covered by VerseDB's non-commercial wording is the user's to confirm with VerseDB.
- Personal token scopes are unverified until the first write is attempted.
- Rating changes on an existing copy use `PATCH` with the stored or listed `collection_item_id`. A copy whose id could not be read from the 201 body is stored with id 0 and its rating is not updated later.
