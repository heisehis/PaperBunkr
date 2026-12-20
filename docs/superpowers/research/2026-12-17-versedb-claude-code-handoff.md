# VerseDB integration handoff for Claude Code

**Repository:** Paperbunkr  
**Prepared:** 2026-12-17  
**Purpose:** Give a future Claude Code session a grounded summary of the VerseDB integration already present in the repository, plus a proposed direction for the remaining user-focused capabilities.

> This is a handoff and a proposal, not an approved feature design or implementation plan. Check the live code and current VerseDB documentation before making changes. Follow the Paperbunkr design workflow in `CLAUDE.md` before changing behavior.

## Read these first

- [VerseDB integration design](../specs/2026-12-16-versedb-integration-design.md) — approved scope and decisions for the original catalog integration.
- [VerseDB implementation plan](../specs/2026-12-16-versedb-integration-plan.md) — original implementation slices.
- [Provider universe continuity design](../specs/2026-12-17-provider-universe-continuity-design.md) and [plan](../specs/2026-12-17-provider-universe-continuity-plan.md) — VerseDB evidence and Metron continuity linking.
- [VerseDB capability inventory](2026-12-17-versedb-integration-capability-inventory.md) — official API capability research and current gap analysis.
- `CLAUDE.md` — required project workflow, CE parity, UI and verification rules.

## What is already in the repository

The following describes the code as audited on 2026-12-17. The workspace has other in-progress changes; this summary does not attribute those changes to a specific session or author. See the linked designs and source paths for implementation detail.

### Connection and API client

- Preferences supports saving, testing, and disconnecting an encrypted VerseDB personal API token.
- The shared client handles authenticated requests, common API errors, caching, and rate-limit metadata.
- The connection is personal-token based. There is no OAuth/PKCE account-link flow or refresh-token flow in Paperbunkr.
- The current integration is designed around user-initiated, read-only catalog use. Do not assume the existing token flow is sufficient authorization for future account writes.

Relevant code: `src/Paperbunkr.Data/Metadata/VerseDbClient.cs`, `src/Paperbunkr.Data/Metadata/VerseDbHttpClient.cs`, and VerseDB connection settings in `src/Paperbunkr.App/ViewModels/PreferencesScreenViewModel.cs`.

### Metadata, issue lookup, and interactive scraper

- VerseDB can search and fetch series and issue details, entity data, story arcs, and lists.
- Series metadata can be searched, reviewed, and linked to a local series.
- The issue editor supports UPC/ISBN lookup, candidate selection, field-by-field review, and explicit application of selected fields. Existing local values are not meant to be silently overwritten.
- VerseDB is selectable in Organize & Scrape and participates in the interactive match workflow used for Metron and Comic Vine.
- Scraper matching can use stored VerseDB identifiers and UPC/ISBN lookup. Ambiguous results require user selection.
- VerseDB is not enabled for unattended/background scrape runs; this is an intentional scope boundary of the approved design.

Relevant code includes `src/Paperbunkr.Data/ComicVine/Scraping/VerseDbScrapeAdapter.cs`, `src/Paperbunkr.Data/Metadata/VerseDbMetadataProvider.cs`, `src/Paperbunkr.Data/Metadata/ComicMetadataExternalIdSync.cs`, and `src/Paperbunkr.App/Scraper/ScrapeCoordinator.cs`.

### Character sheets and entity profiles

- Users can search for and confirm a VerseDB character identity, then use reviewed profile completion to bring VerseDB data into Paperbunkr.
- Character-sheet information is represented as structured `EntityFact` records rather than one opaque JSON field. The design calls for facts such as real name, abilities, powers, weaknesses, equipment, gender, birthday, race, birthplace, occupation, height, weight, citizenship, education, eye and hair color, and role, with multiple values supported where appropriate.
- Existing compatible fact kinds are reused where their meaning matches. Profile completion respects manually edited local facts, and empty or missing provider values must not erase local facts.
- Entity search/profile support also exists for teams, creators, and publishers. Related-entity results are mapped and loaded through the entity profile flow.
- This is not yet full profile coverage for every VerseDB catalog type; the audit found no general VerseDB universe or location profile workflow.
- Image use follows the existing cache/display behavior and requires appropriate VerseDB attribution. Do not bundle remote images or assume VerseDB owns third-party art.

Relevant code: `src/Paperbunkr.App/Services/VerseDbEntityProfileSource.cs`, `src/Paperbunkr.App/Services/VerseDbEntityProfileMapper.cs`, `src/Paperbunkr.App/Services/VerseDbEntityRelationMapper.cs`, and `src/Paperbunkr.App/Services/EntityProfileCompletion.cs`.

### Reading lists

- A VerseDB source searches and imports public lists through Paperbunkr's existing reading-list review/matching flow.
- List ownership/type/count and attribution are surfaced; issue order and notes are preserved, while non-issue entries are skipped rather than expanded into a guessed reading order.
- This is public-list import, not synchronization of a user's private/personal lists and not list creation or editing back to VerseDB.
- The audit found possible polish gaps around ranking status/order explanation, the 20-page search cap, and whether list detail traversal covers every item. Recheck these before expanding the feature.

Relevant code: `src/Paperbunkr.Data/ReadingLists/Sources/VerseDbReadingListSource.cs`.

### Story arcs and continuity relationship with Metron

- VerseDB story arcs can be searched and linked from Paperbunkr's local story-event workflow. Arc identity and member-issue evidence can help identify crossovers; membership alone is not treated as chronology.
- Scraped issue details can retain provider universe and story-arc evidence.
- The continuity integration uses VerseDB universe evidence to suggest that a VerseDB universe corresponds to a local Metron universe. A user can accept or dismiss a suggestion; accepted links establish the local relationship used by Paperbunkr.
- This is a reconciliation layer, not a direct VerseDB-to-Metron database relationship or a claim that the providers share IDs/naming conventions. Do not equate names automatically or infer a match from fuzzy text alone.
- The audit found no general universe catalog search/link workflow. Current linking relies on issue-level evidence. That is a known possible follow-up if universe reconciliation needs broader coverage.
- VerseDB's `/events` API is for real-world conventions and store events. It is not the narrative `StoryEvent`/crossover concept in Paperbunkr.

Relevant code: `src/Paperbunkr.Data/Metadata/IssueUniverseEvidenceSync.cs`, `src/Paperbunkr.Data/Metadata/ContinuityUniverseLinkSuggestionResolver.cs`, `src/Paperbunkr.Data/Entities/IssueUniverseEvidence.cs`, `src/Paperbunkr.Data/Entities/ContinuityUniverseLinkDismissal.cs`, and `src/Paperbunkr.App/ViewModels/ContinuityUniverseLinkSuggestionRowViewModel.cs`.

## Proposed future direction: user-centered VerseDB integration

The user wants to focus future work on **personal collection and reading tracking, discovery and richer profiles, release planning, and reading lists beyond public import**. Market information and real-world event listings are not priorities for this product direction. This ranking is a proposal for future sessions, not user approval of detailed behavior.

### 1. Personal collection and reading progress

Explore a read-only account connection that can show a user's VerseDB collection, read status, wishlist, and pull list alongside their local Paperbunkr library. Consider a later, opt-in write-back phase only after the identity, scope, conflict, and deletion rules are designed.

Questions the future design must settle:

- How does VerseDB issue identity map to a local issue when the local record is missing, variant-specific, or ambiguous?
- Which side is authoritative for each property (owned state, read state, loan state, notes, and local file availability)?
- Is sync one-way, two-way, or user-triggered per action? How are conflicts shown and resolved?
- How are deletions and unlinks handled so removing a local file does not unexpectedly remove a VerseDB collection record?
- What credential type/scopes are needed for each read or write, and how are they stored and revoked?
- Can a read-only account connection use VerseDB Connect, or does the feature require a personal token? Current docs describe Connect as read-only; verify current scope details before design.

Start with a non-destructive preview/import and clear provenance. A read marker should not be treated as proof Paperbunkr has the comic file, and owning a VerseDB issue should not create a local issue/file.

### 2. Discovery and richer profiles

Audit existing mappings before adding new ones. Identify which VerseDB catalog types Paperbunkr can already search, link, and display, then prioritize useful gaps such as universes, locations, imprints, and richer relationships. Make cross-provider identity links explicit and reviewable. For continuity, prefer evidence-based candidate suggestions over title/name equality.

Discovery could also surface VerseDB's existing catalog relationships from a local series, issue, or character profile without copying the entire VerseDB catalog into Paperbunkr. Avoid bulk catalog mirroring unless a separate design demonstrates a user need and resolves caching, attribution, licensing, and storage requirements.

### 3. Release planning

Explore a Paperbunkr release-planning surface using VerseDB pull-list and upcoming-issue information. Possible jobs include reviewing upcoming issues for followed series, confirming issue variants/covers, and comparing a planned purchase against the local collection. Keep this separate from file scraping: an upcoming release is not an available local comic and must not be added as a file-backed issue automatically.

Before design, verify the API's available release dates, pagination, pull-list detail, cover preferences, and any notification/calendar facilities. Do not assume a stable release schedule or add unsolicited reminders.

### 4. Reading lists beyond public import

Extend the current public-list import only after reviewing its ranking/order behavior. Potential directions include:

- Importing the user's own VerseDB lists, including private lists if the API and authorization allow it.
- Better display of list type, intended subject (for example, a character), ranking state, item count, and source order.
- Showing skipped non-issue entries and preserving annotations/order where supported.
- Optional list export or write-back only if the API supports it and the user explicitly chooses it.

Do not infer a chronological reading sequence from an unranked list or turn a character/creator/team entry into a sequence of issues without explicit, reviewable semantics.

### Explicitly lower priority or out of scope for this proposal

- **Market values:** not currently a user priority. The API reference documents market endpoints for a VerseDB Developers plan, while a support page says market data is not part of the public API; confirm that discrepancy and licensing before considering it.
- **Convention/store event listings:** not currently a user priority because many users cannot attend in-person events. Keep these distinct from story arcs and crossovers.
- **Reviews, contributions, and bulk CSV import/export:** current VerseDB support documentation describes these as web-only, so do not promise them as API integrations.
- **Automatic background scraping or full-catalog mirroring:** outside the approved original integration design; requires a separate user-approved design and licensing review.

## API and licensing checks for a future session

VerseDB's API currently documents personal endpoints for collection, pull list, wishlist, read status, follows, and user information, as well as list and reading endpoints. This does not mean Paperbunkr has implemented them or that every token grants every scope. Inspect current [User API](https://versedb.com/api/docs/user), [Lists API](https://versedb.com/api/docs/lists), [Reading API](https://versedb.com/api/docs/reading), and [Connect documentation](https://versedb.com/api/docs/connect-to-versedb) before designing account sync.

The original VerseDB design records a non-commercial API-use restriction and requires a VerseDB Developers license for commercial distribution. Confirm current terms and intended distribution status before expanding or releasing the provider. Also resolve the market-data documentation discrepancy only if market data becomes relevant.

Useful official references:

- [VerseDB API documentation](https://versedb.com/api/docs)
- [What's not available in the API](https://versedb.com/support/api/whats-not-available-in-the-api)
- [VerseDB API terms and acceptable use](https://versedb.com/api/docs/acceptable-use)

## Suggested next-session sequence

1. Re-read this handoff and the linked designs; inspect the live implementation and roadmap rather than assuming this snapshot is current.
2. Validate current VerseDB scopes and endpoints for account collection, read status, wishlist, pull list, lists, and release planning.
3. Run the Paperbunkr brainstorming/grilling process required by `CLAUDE.md` for the first proposed feature: personal collection and reading tracking. Use this file as context, not as a substitute for user clarification or an approved design.
4. Keep the initial design read-only and non-destructive unless the user explicitly chooses otherwise; separately design any write-back.
5. After approval, write the feature design and implementation plan in the required `docs/superpowers/specs/` locations, then implement and verify using the repo's established instructions.

## Verification note

The codebase audit was read-only and did not build the app or run tests. Existing test files include `src/Paperbunkr.App.Tests/VerseDbEntityProfileSourceTests.cs`, `src/Paperbunkr.App.Tests/VerseDbEntityProfileMappingTests.cs`, `src/Paperbunkr.Data.Tests/VerseDbClientResponseCachingTests.cs`, `src/Paperbunkr.Data.Tests/ComicVine/VerseDbScrapeAdapterTests.cs`, and `src/Paperbunkr.Data.Tests/ProviderUniverseContinuityMigrationTests.cs`. Run targeted verification when changing these areas; this handoff does not claim that the current workspace passes tests.
