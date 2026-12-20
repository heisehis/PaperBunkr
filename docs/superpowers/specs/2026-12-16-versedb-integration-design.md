# VerseDB Integration Design

**Date:** 2026-12-16  
**Status:** Approved design and implementation plan
**Scope decision:** One VerseDB integration delivered in reviewable slices: shared client and credentials, series and issue lookup, interactive scraping, character profiles, story arcs, and reading lists.

## Goal

Connect Paperbunkr to VerseDB as an additional comic metadata source. Use its catalog to link series, look up issues by UPC/ISBN, enrich character profiles, identify story arcs/crossovers, and import public lists into Paperbunkr's reading-list review flow.

All actions remain user initiated. Users choose candidate records and review proposed metadata before applying it. VerseDB is not an official ComicRack CE provider, so this is a deliberate new integration rather than a CE-parity behavior.

## Verified context

- `IMetadataProvider`, `MetadataLinkResolver`, and the AniList Details-tab UI provide the existing series-level search/link pattern.
- `CredentialStore` encrypts provider credentials in the database. Existing provider settings live under Preferences → Connections.
- `Issue.Upc` and `Issue.ISBN` already exist. The editor did not expose those values; the integration adds lookup and persistence to the editor using the existing properties.
- `IssuePropertiesScreenViewModel` is the existing issue-edit workflow. Issue data can be reviewed and applied there.
- `ComicMetadataExternalId` links external IDs to characters, teams, creators, publishers, issues, series, and locations. Its `ComicProvider` enum currently has ComicVine and Metron only.
- Character profiles currently store name, description, aliases, and image. `EntityFact` and `EntityFactKind` provide a structured fact store, including existing Power facts. `EntityProfileCompletion` reads linked Metron/ComicVine identities and protects manually edited values.
- `StoryEvent` currently has explicit ComicVine, Metron, and GCD arc IDs. Story-event order evidence is separate from arc identity; a VerseDB arc's member issues do not by themselves establish event chronology.
- `IReadingListSource` supports searching a source, obtaining ordered `ArcIssue` rows, and providing an overview. `MetronReadingListSource` is the closest existing implementation. The reading-list review flow resolves external issue IDs before creating a local list.
- `Series` currently has no medium, format, or publication-type properties. Adding these values is part of the approved VerseDB feature because the user asked to see and apply those fields.

## VerseDB facts used in this design

- API base: `https://versedb.com/api/v1`; JSON REST API; authenticated requests use a personal Bearer token.
- Catalog access requires `read:public`. UPC/ISBN lookup requires `lookup:barcode`.
- Free catalog allowance is documented as 300 requests/hour; PRO as 1,000/hour. Responses include rate-limit headers and `Retry-After` on throttling.
- VerseDB asks clients to respect cache headers, avoid bulk downloads/mirroring, and show a linked “Data from VerseDB” attribution on each screen displaying its data. Commercial API use requires a VerseDB Developers license; otherwise access is limited to non-commercial use.
- Catalog endpoints cover titles, series, issues, publishers, creators, characters, teams, story arcs, universes, events, lists, and relationships. Series include `medium`, `format`, and `publication_type`; issues include dates, price, page count, identifiers, and variant information.
- Character detail records include real name, aliases, profile images, biographical attributes, powers, weaknesses, equipment, abilities, and roles. Character endpoints expose series, issues, teams, and story arcs.
- Story arc endpoints support searching arcs/crossovers and retrieving details and related issue data. A separate VerseDB `events` resource describes real-world conventions/store events and is deliberately excluded here.
- Public VerseDB lists can contain issues, series, characters, creators, story arcs, teams, or mixed entries. List detail returns ordered items; unranked lists default to newest-added-first, which is not necessarily an editorial reading order.

Primary references: [VerseDB authentication](https://versedb.com/api/docs/authentication), [rate limits](https://versedb.com/api/docs/rate-limits), [acceptable use](https://versedb.com/api/docs/acceptable-use), [terms](https://versedb.com/policy/terms), [series](https://versedb.com/api/docs/series), [issues](https://versedb.com/api/docs/issues), [characters](https://versedb.com/api/docs/characters), [story arcs](https://versedb.com/api/docs/story-arcs), [events](https://versedb.com/api/docs/events), and [lists](https://versedb.com/api/docs/lists).

## Architecture

### Shared VerseDB client and credentials

Add a small .NET client over the official REST API. Use `HttpClient` with injected handler seams for deterministic tests; no JavaScript SDK or generated SDK is required for this app. Resolve the token from `CredentialStore` using a stable VerseDB provider key. Add a Connections entry to save, replace, test, and remove a personal token; instruct users to grant both `read:public` and `lookup:barcode`.

The client will:

- send Bearer authorization and JSON accept headers;
- honor cancellation, response cache headers, rate-limit headers, and `Retry-After`;
- distinguish invalid/revoked token (401), missing abilities (403), no match (404), ambiguous barcode (409), throttling (429), and service/network failures in user-facing results;
- avoid retries that repeat non-idempotent operations (the selected integration is read-only);
- request only records needed by a user-initiated operation and never crawl/mirror the catalog.

Any selected data shown in a screen must include a visible, clickable “Data from VerseDB” attribution. This includes search/match lists, review surfaces, event details, and external reading-list search/review. Attribution must remain visible without needing a click, consistent with VerseDB terms.

### Provider and identity model

- Append `VerseDB` to `ExternalMetadataProvider` for series-level external metadata links/snapshots.
- Append `VerseDB` to `ComicProvider` for comic catalog identity rows, reading-list references, and profile sources that use `ComicMetadataExternalId`.
- Store confirmed series, character, and story-arc links. Series uses existing `ExternalMediaId`; characters use `ComicMetadataExternalId`; add a nullable `StoryEvent.VerseDbArcId` for the confirmed VerseDB story-arc identity. Do not infer identity from title similarity alone.
- A selected search result must be confirmed before persisting its external ID. Re-linking the same local entity/provider replaces its previous ID instead of duplicating it.

### Series search and link

Add VerseDB to the existing series Details-tab external metadata search/link UI. Search results show series/title name, start year, publisher, medium, format, publication type, and catalog URL as available. A user selects a candidate, then reviews the available fields before applying/linking.

Add nullable series fields for `Medium`, `Format`, and `PublicationType` with an additive EF migration. The confirmed VerseDB match is stored as an external series ID; fetched metadata is recorded through the existing external snapshot path. Do not overwrite existing series metadata without explicit user selection in the review surface.

### Issue lookup and ISBN

Expose the existing ISBN property in the issue editor, with no duplicate schema field or ISBN migration. A user can look up an issue using its UPC or ISBN. UPC lookup may return no match, one match, or several matches; ISBN lookup supports collected editions. Present candidate details including series, issue number/name, variant when available, cover, date, and relevant identifiers.

After a candidate is selected, show a field-by-field change review. Apply only fields the user accepts. Keep fields not selected unchanged; preserve source attribution/provenance with the issue metadata according to existing metadata edit history conventions. The flow enriches the selected local issue and never creates a new issue or changes its series association.

Map compatible issue properties including title, number, UPC, ISBN, dates, publisher, summary/solicitation, page count, and credits. Keep price and any other field that has no compatible local property visible in the review as reference-only; do not add unrelated issue schema solely to retain every VerseDB response field. Link the selected VerseDB issue using `ComicMetadataExternalId` and the VerseDB `ComicProvider` value. Do not force variant-specific data into the base issue record without an explicit variant model decision. The implementation plan must inventory each candidate mapping against the current `Issue` entity before coding.

### Interactive scraper matching

The source is selectable as the default under Preferences → Organize & Scrape → Source and persists through the existing `ScrapeSettings.DefaultProvider` setting. This default chooses the existing scraper for user-started work; it does not opt VerseDB into automatic new-file scraping or change field-level secondary-source lookup behavior.

Add VerseDB as a source in the existing interactive scraper match dialog used by Metron and ComicVine. Search by the local issue's series name, rank candidate series using the available title, publisher, start-year, and issue-count facts, then load the selected series' paginated issues into the existing issue preview and confirmation flow. Use the user's stored VerseDB issue identity when available; otherwise try UPC or ISBN lookup when the local issue has those values. Barcode lookup ambiguity must be shown for user selection and never auto-applied.

Apply the selected issue through existing scrape proposals and field-selection rules, respecting the review/preview setting. Persist confirmed VerseDB series and issue identities. This is interactive, user-started scraping of selected local files only; do not add background-only scraping or catalog crawling. Respect caching and rate limits, and display the linked “Data from VerseDB” credit in the match dialog. Keep Metron and ComicVine available as they are today.

### Character search and profile enrichment

Add a VerseDB search-and-confirm action from the existing character detail/profile workflow. Save the selected VerseDB character ID, then allow refresh through profile completion. The profile review lists existing profile fields and the new character-sheet facts before applying. User-edited fields remain protected, matching `EntityProfileCompletion`'s existing manual-edit invariant.

Use Paperbunkr's structured `EntityFact` model rather than one serialized JSON blob. Reuse existing `RealName` and `Power` fact kinds where their semantics match. Add fact kinds for VerseDB fields that need durable display, at minimum ability, weakness, equipment, gender, birthday, race, birthplace, occupation, height, weight, citizenship, education, eye color, hair color, and role. Store multiple values with stable positions. The review/apply step must record per-fact ownership/source (or equivalent edit locks) so later provider refreshes cannot replace user-entered facts; unknown/empty provider values never erase local facts.

Profile images follow existing image cache/licensing/display behavior and must carry VerseDB attribution wherever displayed. Do not assume VerseDB owns third-party character art; follow its image URL and terms, and do not bundle remote images into the app.

### Story arcs and crossovers

Add VerseDB to the existing story-event identity lookup/check path as a narrative arc provider. Search/select a VerseDB story arc and record the link on the local `StoryEvent`. Use arc details and issue membership for candidate matching and event metadata review. Preserve existing ComicVine, Metron, and GCD IDs and data.

Do not map VerseDB's real-world convention/store `events` endpoint into `StoryEvent`. Do not derive chronology or prequel/sequel relations from VerseDB arc membership alone. If the API's story arc response supplies no ordering evidence, it contributes identity and member-issue evidence only.

### Public VerseDB lists

Register a credentialed `VerseDBLists` source with `ReadingListSourceRegistry` and expose it in the existing source search. Search all public lists, not only `reading_guide` or issue-only lists, because users may find useful character-oriented reading guides under varied list types. Show list title, owner/curation, declared entity type, ranking status, item count, and the VerseDB credit.

Fetch the selected list in its own order. Convert issue entries to `ArcIssue` preserving their external VerseDB issue ID, series ID, note/annotation, and position where present. Skip non-issue entries and report how many were skipped. If the list has no issue entries, disable import and explain why. Never expand a character, creator, team, or series entry into issues because that would invent a reading sequence. For unranked lists, explain that the API's default order is newest-added-first and offer it as returned; do not label it editorial chronology.

Send the converted issue entries through the existing reading-list review/matching process; do not directly create a local reading list or modify the user's VerseDB collection.

## Licensing and release constraint

VerseDB's current terms restrict unlicensed API use to non-commercial applications. The user-selected personal token does not grant Paperbunkr a commercial license. Before any commercial Paperbunkr distribution or service uses the integration, obtain the required VerseDB Developers license. If Paperbunkr's distribution status is commercial or uncertain, the integration must remain disabled for that distribution until licensing is confirmed. Keep the provider architecture capable of disabling VerseDB independently without affecting other sources.

No contact with VerseDB has been made. The current design relies on their published API docs and terms; confirm commercial/distribution interpretation with the provider if needed before release.

## Delivery slices

1. Shared HTTP client, credential settings, error/result model, attribution component/pattern, provider enum updates, and API contract fixtures.
2. Series search/link and issue UPC/ISBN lookup, review/apply UI, ISBN persistence, and series medium/format/publication-type persistence.
3. Interactive scraper provider, including series/issue search, local UPC/ISBN and stored-ID matching, explicit confirmation, proposal application, and attribution.
4. Character search/link and reviewed profile completion with structured character-sheet facts.
5. Story arc/crossover search/link and event identity/member-issue handling.
6. Public VerseDB list source, mixed-list conversion/skips, attribution, and existing reading-list review integration.

Slices share one API client but should be separately reviewable. Each UI slice must load the relevant Avalonia subskills before implementation and run the Paperbunkr-specific UI review checklist before calling that slice complete. New Avalonia views must add code-behind in the same change as their `.axaml` file.

## Failure and safety behavior

- Missing token: explain how to connect VerseDB in Preferences → Connections.
- Invalid/revoked token or insufficient ability: surface a specific actionable message without logging the secret.
- No match and ambiguous barcode: show distinct states; ambiguity always requires candidate selection.
- Rate limit: honor `Retry-After`; do not spin/retry aggressively.
- Network/5xx failure: preserve current local edits and allow retry.
- Stale search: cancel/suppress old results when a newer query supersedes them.
- Unavailable optional fields: omit them from proposals; never convert nulls to destructive clears.
- Every write remains explicit and reviewable; external metadata never silently replaces user-edited values.

## Verification plan

Implementation tests should use canned API JSON and a fake `HttpMessageHandler`, never call VerseDB in automated tests. Cover authentication headers, endpoint/query serialization, response mapping, rate-limit/retry handling, 401/403/404/409/429/service errors, cancellation, and sparse/null fields. Add database tests for additive migrations, ISBN persistence, external ID upsert, character fact review/apply, and preserving manual edits. Add workflow tests for field-selection behavior, ambiguous UPC candidate selection, story arc member matching, public list pagination/order, mixed-list skipped counts, no-issue list disablement, and no direct list creation before review. UI tests should cover token connections, series links, issue lookup, character profile review, story-arc lookup, list search/import, and attribution visibility.

Manual smoke checks against the live API should be opt-in and performed only with a user-owned token; document observed endpoint behavior and avoid high-volume access.

## Not included

- VerseDB convention/store event discovery.
- Automatic creation/linking based only on fuzzy name matches.
- Automatic replacement of existing metadata without review.
- Bulk catalog synchronization or catalog mirroring.
- Writing to VerseDB (collections, pull lists, read status, or list management).
- Market data: it is not available through the public catalog API.
- Cover-photo matching: it has separate tight limits and is not needed for the selected barcode workflow.
- Replacing Metron or ComicVine; VerseDB is an additional provider.

## Design review

- [x] User approved series linking, issue barcode/ISBN lookup, character profiles, story arcs, and public lists.
- [x] User approved token entry in Connections, issue/character field review, confirmed matches, ISBN persistence, and attribution.
- [x] User selected all public VerseDB lists; non-issue items are skipped with an explicit count, and lists with no issue entries cannot be imported.
- [x] User approved one integrated feature delivered in reviewable slices.
- [x] User approved adding VerseDB to the existing interactive scraper; batch/background-only VerseDB scraping is out of scope.
- [x] Self-review for placeholders, contradictions, scope, and repository fit. Series classifications, character-fact provenance, and VerseDB story-arc/list identities are explicit additive schema changes; ISBN reuses the existing `Issue.ISBN` property. Issue reference-only fields and mixed-list handling are explicit.
