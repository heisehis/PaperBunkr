# VerseDB integration capability inventory

**Research date:** 2026-12-17  
**Evidence policy:** Official VerseDB API documentation, support/product pages, auth documentation, and official terms only. “Not documented” means the reviewed official sources do not establish the capability; it does not prove the service has no private/internal implementation.

## Key findings

VerseDB's current documented REST API is much more than a catalog lookup: it has public catalog reads, relationships, discovery, barcode and cover-photo lookup, and user-authorized reads/writes for a personal comic tracker. Paperbunkr could integrate collection, reading progress, pull list, wishlist, follows, lists, and read-only account linking as distinct features. **Reviews, bulk import/export, account-management, content contribution, billing, and moderation are explicitly unavailable through the API.**

Two points need care: VerseDB has *storytelling* universes and story arcs, as well as a separate Events API for conventions/store events; none of that establishes an ID crosswalk to Metron. Also, official sources conflict on market data: the current API reference documents Developers-plan market endpoints, while a support article says market data is not in the public API. Treat it as plan-gated and confirm the applicable Developers terms before building against it.

## Documented catalog and discovery surface

The API v1 reference lists list/detail endpoints for **titles, series, issues, publishers, imprints, creators, characters, teams, story arcs, universes, events, comic shops, and podcasts**, plus key-issue reasons. It also lists three discovery endpoints (including FOC dates and follow updates), barcode lookup, cover lookup, market data, and reading/user APIs. List endpoints are authenticated, paginated, and return numeric VerseDB IDs. See the [API index](https://versedb.com/api/docs), [API recipes](https://versedb.com/api/docs/recipes), and [catalog endpoint guide](https://versedb.com/support/api/exploring-api-endpoints).

Catalog records have documented relationships, not just flat text: series contain issues and have creator/character relations; issues have variants, credits, characters, teams and story-arc relations; teams relate to characters/series/issues; universes relate to characters and story arcs. Story arcs include crossover-event types and can be browsed by universe; universe IDs are VerseDB's own numeric IDs. These are useful for Paperbunkr detail enrichment, scraper matching, character/event reading orders and continuity evidence, but **the reviewed official docs do not document Metron or Comic Vine identity fields or an identity crosswalk**. See [Issues](https://versedb.com/api/docs/issues), [Series](https://versedb.com/api/docs/series), [Story Arcs](https://versedb.com/api/docs/story-arcs), [Universes](https://versedb.com/api/docs/universes), [Characters](https://versedb.com/api/docs/characters), and [Teams](https://versedb.com/api/docs/teams).

Discovery includes upcoming/FOC releases, follow-based release updates, and upcoming first issues. The `Events` resource is explicitly **conventions and store events** with date/location/online/FCBD filters; it is not the same thing as comic crossover/story arcs. See [Discovery](https://versedb.com/api/docs/discovery), [Events](https://versedb.com/api/docs/events), and [Story Arcs](https://versedb.com/api/docs/story-arcs).

## Account tracking: reads, writes, and authorization

The API uses bearer tokens. Current API docs list `read:public`, `read:user`, `read:showcase`, `lookup:barcode`, and separate write scopes including `write:collection`, `write:list`, `write:wishlist`, `write:pull-list`, `write:read-status`, and `write:follows`. A `read:showcase` grant is designed for read-only display and omits sensitive user and collection fields. Exact token permissions matter: tokens act as their owner and are not anonymous API keys. See [authentication](https://versedb.com/api/docs/authentication), [official token/scope guide](https://versedb.com/support/api/authentication-and-api-tokens), [User API](https://versedb.com/api/docs/user), and [Connect to VerseDB](https://versedb.com/api/docs/connect-to-versedb).

| Tracker area | Officially documented capability | Paperbunkr opportunity |
|---|---|---|
| Collection | Read own collection; add, update, remove copies; data can include variant, condition/grading, purchase and storage details. Showcase reads redact sensitive fields. | Compare local library with VerseDB; optional push/pull for owned copies, preserving copy-level details. |
| Read status / reading | Read and set/unset issue read state; read in-progress series, calendar/stats and annual reading goal. | Two-way reading progress and optional dashboard/progress views. |
| Pull list | Read series; add/remove and update status, notes, preferred covers and related settings. | Sync subscriptions / upcoming issues and purchase workflow. |
| Wishlist | Read and add/remove wishlist issues. | Sync want-to-buy list with local lists. |
| Follows | Read and add/remove follow relationships; documented follow types include titles, characters, creators and teams (discovery describes release updates for these). | Follow-character/creator/title release feed. Do not assume series itself is followable. |
| Lists / reading guides | Browse public lists and read own lists; create, edit, delete, add/remove/reorder items, save/unsave, like/unlike, merge, and convert to mixed. Items include issues, series, characters, creators, story arcs and teams. | Import public VerseDB reading guides or sync user lists. Lists can be public/private subject to plan/UI rules. |
| Reviews | Reviews appear on VerseDB pages and activity, but submission/editing is explicitly web-only; there is no documented review scope or supported review write endpoint. | Link out to reviews; do not promise review synchronization. |

For account linking, VerseDB documents OAuth 2.0 authorization-code with PKCE (S256). The Connect flow is **read-only** (`read:public` / `read:showcase`) and creates a scoped, revocable token; writeback therefore requires a separately issued user token with explicit write scopes. See [Connect](https://versedb.com/api/docs/connect-to-versedb) and [User API](https://versedb.com/api/docs/user). The current User API marks the activity feed endpoint deprecated, so avoid making it the foundation of a sync strategy.

## Barcode, covers, images, and market data

- **Barcode:** documented UPC, ISBN, and distributor-code lookups, gated by `lookup:barcode`; ambiguous matches can return candidate issues. Useful for scanner/import matching. [Barcode Lookup API](https://versedb.com/api/docs/barcode-lookup).
- **Cover identification:** `POST /api/v1/lookup/cover` accepts a cover image and returns a confident catalog issue/variant ID or candidates; the docs say the submitted image is not stored and this endpoint has a separate, comparatively small quota. Useful for scan-to-match. [Cover Lookup API](https://versedb.com/api/docs/cover-lookup), [rate limits](https://versedb.com/api/docs/rate-limits).
- **Catalog imagery:** issue/series/variant/entity schemas expose remote cover/photo URLs and image variants. The API documentation does not grant ownership of those files: respect caching rules and display attribution. [Issues](https://versedb.com/api/docs/issues), [Caching & Attribution](https://versedb.com/api/docs/caching-and-attribution).
- **Market data:** current API reference lists issue and variant aggregate price histories, estimated ranges, prices by grade, variant sales aggregates and census counts; it states USD and no individual sale/listing data, and limits this to VerseDB Developers plans. However, [the official “What's Not Available” article](https://versedb.com/support/api/whats-not-available-in-the-api) says market data is not part of the public API and is mobile-app-only. This is an official-source conflict, not a settled entitlement: verify with VerseDB Developers before implementing. [Market Data API](https://versedb.com/api/docs/market-data).

## Import/export, webhooks, streaming, and media files

- **Bulk CSV import/export:** explicitly website-only, not API endpoints. VerseDB's website supports importing collection, read status, pull list, wishlist and following data from CSV; accepted IDs include VerseDB IDs and Comic Vine IDs. Full account export is an on-site/requested ZIP; collection exports are also a PRO website feature. This suggests a supported Paperbunkr-to-VerseDB migration path via generated CSV, but not a direct API import. [API availability](https://versedb.com/support/api/whats-not-available-in-the-api), [generic CSV import](https://versedb.com/support/import-export/using-generic-csv-format), [data export](https://versedb.com/support/import-export/download-a-copy-of-all-your-data).
- **Webhooks / streaming / change feed:** no public webhook subscription, streaming protocol, or catalog-change feed is listed in the current API reference or endpoint index. Status: **not documented / unknown**, not confirmed unsupported. Polling would need to obey rate limits, caching, and acceptable-use restrictions.
- **Comic files / page streaming:** the public API sources reviewed document catalog images and cover matching, but no API to upload or stream a user's comic-book files. Status: **not documented**. Do not confuse image-cover URLs with downloadable comic page content.
- **Events:** API supports convention/store event records (see above), but not an event stream/webhook contract. Data management for VerseDB's separate Events product is not established by these public API docs.

## Limits, licensing, attribution, and security

Current documented limits: Free reads/search 300/hour and 4,000/day, writes 150/hour; PRO 1,000/hour and 20,000/day, writes 500/hour; Developers Business 10,000/hour and 100,000/day; Scale 100,000/hour and 1,000,000/day. Cover lookup has separate limits; callers also share a global 30/min cap. Handle `429` using `Retry-After`, paginate, and cache. [Rate Limits](https://versedb.com/api/docs/rate-limits).

The API is for integration and tools; bulk crawling, mirroring the dataset, or building a competing database is prohibited without prior approval. The API docs state non-commercial use without a license and require a VerseDB Developers plan for commercial use. Credit VerseDB near data on every screen/page showing its content. Licensed Developers terms may provide different internal-use/retention rules; follow the exact contract. [Acceptable Use](https://versedb.com/api/docs/acceptable-use), [Caching & Attribution](https://versedb.com/api/docs/caching-and-attribution), [Developers](https://versedb.com/developers).

Keep bearer tokens out of source/client bundles/logs, use least privilege, HTTPS, token rotation and revocation. The docs say API behavior is versioned and clients should not rely on undocumented fields. [Authentication](https://versedb.com/api/docs/authentication), [Versioning & Stability](https://versedb.com/api/docs/versioning).

## Capability status for Paperbunkr

| Capability | Evidence status | Value / constraint |
|---|---|---|
| Catalog enrichment and scraper metadata | Documented | High. Use targeted lookup, source-scoped IDs, relationships and attribution; never use it to mirror the catalog. |
| Story arcs, universes, characters, teams | Documented | High for reading order and continuity context; no documented Metron/CV ID equivalence. |
| Collection / read status / pull list / wishlist / follows / lists | Documented | High. Most writes require explicit user token scopes. PKCE Connect is read-only. |
| Events | Documented | Conventions and store events only; distinct from storyline crossovers. |
| Barcode / cover-photo lookup | Documented | High for scanner and scraper matching; separate quota for cover photo. |
| CSV import and account export | Explicitly not API | Website workflow can be used for migration/backup; do not call undocumented import/export routes. |
| Reviews and content contribution | Explicitly not API | Link to VerseDB; web-only workflows. |
| Market data | Conflicting official docs | Current endpoint docs indicate Developers-only; support says unavailable on public API. Confirm contract first. |
| Webhooks, streaming, comic files | Not documented | Unknown. No product promise until VerseDB confirms a public contract. |

## Sources

All sources below are official VerseDB docs/support/product pages.

1. [API index](https://versedb.com/api/docs) · [Recipes](https://versedb.com/api/docs/recipes) · [endpoint exploration guide](https://versedb.com/support/api/exploring-api-endpoints)
2. [Titles](https://versedb.com/api/docs/titles) · [Series](https://versedb.com/api/docs/series) · [Issues](https://versedb.com/api/docs/issues) · [Publishers](https://versedb.com/api/docs/publishers) · [Imprints](https://versedb.com/api/docs/imprints)
3. [Creators](https://versedb.com/api/docs/creators) · [Characters](https://versedb.com/api/docs/characters) · [Teams](https://versedb.com/api/docs/teams) · [Key issue reasons](https://versedb.com/api/docs/key-issue-reasons)
4. [Story arcs](https://versedb.com/api/docs/story-arcs) · [Universes](https://versedb.com/api/docs/universes) · [Events](https://versedb.com/api/docs/events) · [Comic shops](https://versedb.com/api/docs/comic-shops) · [Podcasts](https://versedb.com/api/docs/podcasts)
5. [Discovery](https://versedb.com/api/docs/discovery) · [User API](https://versedb.com/api/docs/user) · [Reading API](https://versedb.com/api/docs/reading) · [Lists API](https://versedb.com/api/docs/lists)
6. [Authentication](https://versedb.com/api/docs/authentication) · [Token/scope support guide](https://versedb.com/support/api/authentication-and-api-tokens) · [Connect / OAuth PKCE](https://versedb.com/api/docs/connect-to-versedb)
7. [Barcode lookup](https://versedb.com/api/docs/barcode-lookup) · [Cover lookup](https://versedb.com/api/docs/cover-lookup) · [Market data](https://versedb.com/api/docs/market-data)
8. [What's not available](https://versedb.com/support/api/whats-not-available-in-the-api) · [CSV import](https://versedb.com/support/import-export/using-generic-csv-format) · [full account export](https://versedb.com/support/import-export/download-a-copy-of-all-your-data)
9. [Rate limits](https://versedb.com/api/docs/rate-limits) · [Acceptable use](https://versedb.com/api/docs/acceptable-use) · [Caching and attribution](https://versedb.com/api/docs/caching-and-attribution) · [Versioning](https://versedb.com/api/docs/versioning) · [Developers plan](https://versedb.com/developers)
