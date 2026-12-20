# Entity profiles: Longbox character sheet expansion

**Date:** 2026-12-16  
**Status:** Approved (2026-12-16)
**Related:** [Character pages Longbox design](2026-12-10-character-longbox-redesign-design.md), [VerseDB integration design](2026-12-16-versedb-integration-design.md)

## Goal

Make the existing entity pages feel like useful character sheets by filling the existing profile area with sourced facts and giving every overflow control a useful destination. Keep the current Longbox page structure and tabs. This is an expansion of the approved Character and entity pages design, not a new sheet tab or screen.

## Approved decisions

- Keep the existing page layout and expand the existing Story/profile area in place.
- Do not add tabs. Use the current tab set for each entity type.
- Every overflow action navigates to the matching existing tab and focuses the complete list there. It never flips the collector card or hides items in a local inline expansion.
- Preserve Longbox's source roles in source-labelled sections: Metron supplies the base profile and its relationship facts; ComicVine supplies the mock-specific Character facts only when ComicVine mode is active; VerseDB-only profile facts appear in a distinct block inside the existing Story tab. Show one canonical value/set per logical fact, never provider alternatives or cross-provider unions on the sheet. User-edited and explicitly user-selected values remain canonical.
- Enrich Characters, Teams, Creators, and Publishers. Keep Locations on their existing providers.
- For an unlinked entity, expose an explicit Link VerseDB action in the existing Manage/profile flow. Search, selection, field review, and link confirmation are user initiated. Keep current facts visible, omit empty values, and protect user-edited values.
- Load the approved relationship lists into their existing tabs. Show provider source and keep local ownership/read state separate. Do not load unrelated remote issue catalogs.
- Publisher has no Overview tab; put its VerseDB facts in the existing header facts strip.

## Shared page behavior

The existing header, stage, collector card, facts strip, sticky tabs, single vertical page scroller, filters, sorting, search, dialogs, context menus, keyboard actions, history, scroll restoration, per-type primary actions, loading and failure behavior remain in place. Characters and Teams keep Continue, Creators and Locations keep Read in order, and Publishers keep Show in Library; the sticky tab-bar action uses that same type-specific action and label. Publisher still has no Pin or Save as reading list. The collector card keeps its independent click/F flip action. A Publisher brand mark remains a static mark and does not flip.

Overflow controls focus the full list in the destination tab, scroll the target section into view, and show a brief focus treatment. The route map is:

| Overflow source | Destination |
|---|---|
| Character powers, weaknesses, abilities, equipment, real name, alter ego, or other profile facts | Story |
| Character creators/teams/allies/enemies or Team members/relationships | Connections |
| Appearances | Appearances |
| Series | Series |
| Existing story events | Events |
| Missing issues | Not on shelf |
| Creator Born overflow | Career → `CareerFacts` |
| Creator career and awards | Career |
| Creator credits/created work | Credits |
| Creator collaborators | Collaborators |
| Location “Most seen here” | Who’s been here |
| Publisher series, continuities, characters, or years | Matching existing tab |

The routes focus the canonical list section. Lists use the selected source's paged results: show loaded count and known total, keep the focused section in view, and expose continuation until that source's full list is available. The timeline's missing `+N` action follows the Missing issues route: select Not on shelf, then after layout focus and scroll the MissingPanel section into view. Selecting the tab alone is insufficient. Do not eagerly download a large publisher catalog on navigation. Counts for which no matching list endpoint and existing tab are approved remain informational and are not rendered as overflow buttons. Never reinterpret a VerseDB count as a local library count. The existing character/team/location Events tabs and all current per-type tabs remain available under their current visibility rules.

Emit a Story/Powers overflow only for entity kinds that have a Story tab and a matching Story section. Creator has no Story tab: route Born to Career → `CareerFacts`, and omit Creator Power overflow unless a matching section exists in an existing tab. Never target a missing `Overview/StoryFacts` section or leave a visible overflow action without a destination.

## Profile data by type

Only populated, displayable values are shown. Presentation follows source-owned sections rather than a per-field provider priority: Metron is the base profile and relationship source; ComicVine contributes only the mock-specific Character facts while ComicVine mode is active; VerseDB contributes only fields with no equivalent established-source field, grouped in a clearly separate VerseDB block inside Story. Publisher has no Story tab, so its existing header facts strip remains the destination for its facts. Label each provider section once at block level. A logical fact/set appears once; do not show alternatives or combine provider sets on the sheet. User edits and explicit Manage/review selections remain canonical for that fact and retain their provenance. Keep unselected provider/legacy rows stored and expose them only in Manage/review, with source labels. Show localized names and original locale when present. Machine identifiers remain available to matching/link logic rather than being presented as profile facts. Images continue to follow the existing image cache and attribution behavior.

### Source-owned presentation sections

| Sheet section | Canonical content and presentation rule |
|---|---|
| Metron base profile and relationships | Retain the established Metron-backed profile and Creator/Team/Member relationship presentation in the existing Story and Connections sections. The Connections heading is neutral (“Relationships”), not “Local relationships,” because its rows can be provider facts. |
| ComicVine mock-specific Character facts | By default, show real name, origin, debut, and powers in Story, and Ally/Enemy facts in Connections, only when the existing ComicVine mode is active (`S.cv`). Use the ComicVine source label at the block heading. User-edited or explicitly selected values remain canonical. Preserve the mock's “First on your shelf” debut fallback when no eligible ComicVine debut is available. |
| VerseDB-only profile facts | Put only VerseDB fields with no equivalent Metron/ComicVine field in a separate, visibly VerseDB-labelled block inside Story. Include VerseDB factual counts there, separately from local shelf/read state. If a user explicitly selects a VerseDB candidate for an established field, render that one value in its existing logical section, not in this VerseDB-only block. |

Metron remains the source for base profile content, including description and aliases, and for Creator/Team/Member relationship facts. ComicVine's mock-specific facts are gated together by the existing ComicVine mode by default; do not union ComicVine powers or Ally/Enemy sets with another provider's set. VerseDB-only means the logical field is not represented by the established profile sources; it does not mean “use VerseDB when another provider is blank.” If a user edits a value or explicitly selects a candidate in Manage/review, show that one selected value/set once, retain its provenance, and keep the other candidates available only in Manage/review. Reflect a selected provider's provenance at the block heading; mark user-edited values as user-owned. Profile aliases remain separate from `EntityAlias` issue/entity matching rows.

### Character — Story

Keep Metron's base profile and existing local bio, aliases, localized names and original locale; gender and birthday; real-person flag and rights status; race, birthplace, occupation, height, weight, citizenship, education, eye and hair color; publisher; roles; creators, teams, and story timeline in the existing Story content. Put ComicVine real name, origin, debut, and powers in its mock-specific, ComicVine-labelled block only while `S.cv` is active. Put VerseDB-only profile fields and factual counts in a separate VerseDB-labelled block within Story; omit that block when it has no populated fields. Do not silently replace existing profile values.

Show VerseDB's factual appearance, series, team, and story-arc counts in its separate Story block, apart from local shelf/read counts. Character `/teams` results are relationship-list fallback data for Connections, after Metron's set. Appearance and series counts remain informational unless the canonical list in the corresponding tab comes from that same source.

### Team — existing tabs

Show the Metron base profile plus aliases, localized names and original locale, formation and disbanded dates, and headquarters. Put VerseDB-only fields and factual counts in the separate VerseDB block of the existing Story area. Team roster uses Metron first, then VerseDB as a single set in Connections; Team Series keeps its existing per-list source policy. Keep the local/Metron appearance and missing-issue behavior intact.

### Creator — Career and Credits

Keep the Metron-backed base profile and show roles, gender, birth/death dates, birthplace, country, aliases, localized names and original locale, external links, and awards with years in Career. Any VerseDB-only profile additions belong in the separate VerseDB block in Story; Career, Credits, and Series remain on their existing tabs. Preserve existing creator runs and career details. Label the selected source at each section heading. When VerseDB Credits are displayed alongside the local Credits grid, suppress a remote row that uniquely matches a local issue already shown; retain VerseDB's remote loaded/total counts and the matched local issue's read/owned state.

### Publisher — header facts strip and existing tabs

Enable Publisher in the existing global Facts row toggle and show founded year, first-published year, aliases, localized names and original locale, headquarters, parent company, website, and status in that strip. The strip may wrap within its existing area to keep every populated fact readable at 1366×768; hiding the Facts row hides the strip for Publisher as it does for other types. Keep the publisher logo as a static mark. Use VerseDB as the canonical source for Publisher Series and Characters when no established provider supplies those same lists. Keep existing Continuities and By year tabs.

### Canonical presentation source per list

The existing tab inventory and approved VerseDB list endpoints stay unchanged. For each matching logical list, display only the first populated set in the listed source order; do not append later providers' rows. A user edit wins, then an explicit user source choice, then the default list order. If a provider is unsupported for that exact logical list, unlinked, or has no populated rows for it, fall through to the next provider; if no source has rows, show the existing empty state. Keep unused provider sets available in Manage/review with source labels. The precedence is based on availability of an equivalent list, not a list with a similar name.

| Logical list | Existing tab | Canonical source order |
|---|---|---|
| Character Teams | Connections | Metron → VerseDB |
| Team roster | Connections | Metron → VerseDB |
| Team Series | Series | Metron → ComicVine → VerseDB |
| Creator Credits/issues | Credits | Metron → ComicVine → VerseDB |
| Creator Series | Series | Metron → ComicVine → VerseDB |
| Publisher Series | Series | Metron → ComicVine → VerseDB |
| Publisher Characters | Characters | Metron → ComicVine → VerseDB |
| Local owned/read/wanted state and local appearance lists | Existing local tabs | Local database only |

For every list row, skip a provider that does not supply that exact logical list or has no populated set; the first populated provider in the table wins. Character Teams and Team roster use Metron, then VerseDB. The other approved VerseDB-only series/character relations remain VerseDB-canonical unless an established provider supplies a populated equivalent set. The existing entity issue catalog is a separate list: Metron supplies Character, Team, and Creator catalogs; ComicVine supplies Location catalogs (`EntityCatalog.ProviderFor` and provider implementations). Keep that catalog and local owned/read projections distinct from VerseDB relationship lists and counts; do not union the catalogs into the relationship rows. For Creator Credits, de-duplicate a uniquely matched VerseDB remote row against the corresponding local issue already shown in the local Credits grid; keep the remote total based on the provider response and preserve the matched local issue's read/owned state.

### Location

No VerseDB linking, facts, or catalog requests. Continue the current Metron/ComicVine behavior.

## Linking, review, and preservation

The current Manage flow gains Link VerseDB for unlinked supported entities and a review/refresh action for linked entities. The user searches, chooses one candidate, reviews the proposed fields, then confirms the link and selected values together in one database transaction. Stage the candidate identity until this final confirmation; abandoning review leaves no new link behind. If link uniqueness fails, roll back both the link and accepted field writes. The user may confirm the identity link while accepting no profile facts. There is no name-only auto-match. For entity profiles this final-confirmation sequence supersedes the parent VerseDB design's earlier save-before-review sequence.

Existing values remain stored with their source. The sheet projects source-owned sections, with one canonical value/set per fact and no provider alternatives or cross-provider unions. Manage/review presents conflicting candidates with source labels and lets the user select a canonical value/set; the flow never silently replaces a conflicting value. User-edited values are locked by logical field across provider refreshes, and an explicit user selection remains canonical until changed. Unknown/null provider values do not remove facts. Replacing or refreshing values for one provider only removes that provider's previous values for the selected entity/field; values from Metron, ComicVine, VerseDB, legacy/unknown source rows, and the user remain. Use a distinct source kind for Provider, User, and Existing/Legacy, with `SourceProvider` populated only for provider rows; label provider sections at block level, and preserve the provenance of user edits/selections. Legacy rows are not assumed to be user-edited. Never persist a VerseDB profile response marked `no-store`; revalidate `no-cache` values and otherwise follow supplied freshness/ETag directives. Refresh respects VerseDB rate limits and never changes ComicRack issue fields.

The screen displays visible, clickable “Comic book data from VerseDB” attribution whenever VerseDB facts or lists are present. Follow the licensing and caching constraints in the parent [VerseDB integration design](2026-12-16-versedb-integration-design.md).

## Data and migration

- Reuse `ComicMetadataExternalId` for the confirmed VerseDB entity identity; it already supports Character, Team, Creator, and Publisher, so no new identity table is needed.
- Extend `EntityFact` as the canonical source-aware value store for scalar, repeated, count, and profile-level values, including aliases, descriptions, links, and image references. Add field kinds for every new displayable profile value; use `(entity, field, source kind, source provider, position)` to retain competing provider values and array order. A source-kind key distinguishes Provider, User, and Existing/Legacy, so rows with a null `SourceProvider` still have a deterministic uniqueness key. Add source-kind, source-provider, and user-edit-lock columns in an additive migration. The migration backfills existing facts as Existing/Legacy and resolves any duplicate positions before adding the uniqueness constraint. The presentation resolver groups facts into the Metron base, mock-gated ComicVine, and VerseDB-only sections; it retains all rows and exposes alternatives only in Manage/review. Persist only the minimal user-selection state needed to honor explicit Manage/review choices; do not add default per-field provider priorities or duplicate fact values. Keep `EntityAlias` merge names separate; a profile alias is not automatically added to the issue-matching alias table. Provider replacement is scoped to provider + entity + field, and the user lock is scoped to the logical field across providers. Legacy rows are preserved.
- `EntityCatalogIssue` stores issue rows and is not a general relationship cache. Add a provider-aware cached relationship-list model/table for VerseDB Character teams, Team roster/series, Creator credits/series, and Publisher series/characters. Key owner kind/local ID, provider, relation kind, and external owner ID. Store related record external ID/type, stable order, and display/link fields on rows. Store total, next-page continuation, current generation, and refresh state once per list; store page number, ETag, expiry/freshness and other response metadata once per response page. Fetch pages on demand (API maximum 50); show partial/total state and load the next page in the focused existing tab. A first load can expose its page-one generation as partial. During a refresh, retain the last complete generation until every page in its replacement has succeeded; then promote atomically. On failure, preserve the prior complete generation and report the new attempt as incomplete. Never persist a `no-store` response; a permitted session-only response is not part of the persistent generation. Revalidate `no-cache` responses and honor freshness/ETag directives. Do not mirror unrelated VerseDB catalog data.
- Use the existing local identity/matching path to resolve local read/owned status only after a remote issue has one unique local match. If external-ID, series/number, or other fallback matching is ambiguous, leave local status unknown. Derive read state from the matched local issue's `HasBeenRead()` projection and ownership from that local issue. Keep these local projections out of the remote relationship cache. VerseDB counts remain separate and must not be treated as local collection state. Entity relationship rows do not create or edit local issues.
- Cache remote image references and images through existing image behavior with source attribution; a user-selected image remains protected from automatic provider replacement.
- No new ComicRack CE issue fields or issue-write behavior. CE parity was checked: this change is profile and navigation data only.

## Visual and interaction design

Use the approved Longbox language: brand ink and orange, Anton display type, Instrument Sans body type, current dynamic theme tokens, cover tilt/fan motion, reduced-motion policy, and existing shared controls. Do not introduce purple or hardcoded theme colors. The mock must show the Character, Team, Creator, Publisher, and unchanged Location states; the existing tab route/focus behavior; source labels and attribution; linked and unlinked states; and empty/loading/error states for the related lists. At 1366×768, keep the top facts strip readable and the Story content scannable in the existing single-scroll layout.

## Verification and acceptance

- Add/update the parity checklist for every changed mock control, type, state, source-labelled block, field group, destination, and existing behavior, including the Story VerseDB-only block, ComicVine mode gate, timeline missing `+N` focus/scroll route, neutral Connections heading, and Creator Credits local/remote duplicate handling.
- Add focused tests for source-aware fact merge/preservation, explicit link confirmation, tab selection plus target focus/scroll restoration, relationship pagination/cache, per-type data mapping, and separation of remote facts from local read/owned counts.
- Run the relevant data and app test filters, the Avalonia XAML/theme/accessibility review checklist, and render checks at 1366×768 plus a narrow layout.
- Build the app into `src/Paperbunkr.App/bin/Debug` after confirming no other checkout session is building and the app is not running.
- Do not report the screen ready until each mock/parity item is covered and the built app has been checked.

## Verified VerseDB API surface

The current public docs list the Character detail plus `/teams`, `/series`, and `/issues`; Team detail plus `/characters`, `/series`, and `/issues`; Creator detail plus `/issues` and `/series`; Publisher detail plus `/series?publisher_id=...` and `/publishers/{id}/characters`. This design uses only the relationship lists approved above. The documented profile fields and attribution requirements are linked here: [Characters](https://versedb.com/api/docs/characters), [Teams](https://versedb.com/api/docs/teams), [Creators](https://versedb.com/api/docs/creators), [Publishers](https://versedb.com/api/docs/publishers), [Caching and attribution](https://versedb.com/api/docs/caching-and-attribution).
