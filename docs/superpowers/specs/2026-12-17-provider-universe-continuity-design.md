# Provider Universe Identity and Continuity Linking

**Status:** Approved and implemented in the working tree
**Date:** 2026-12-17

## Problem

Paperbunkr currently treats Metron as the provider for universe-backed continuity. A local `Continuity` stores a `MetronId`; VerseDB issue records can also name universes, but the VerseDB scraper currently drops that relationship. The providers do not expose a common universe ID, and their universe names cannot safely serve as identity keys.

Metron publishes ComicVine IDs as external cross-references for series and issues. Its public API documents those IDs as integration mappings; that does not establish that Metron imports its full database from ComicVine. VerseDB uses its own numeric IDs and does not document ComicVine or Metron cross-reference IDs. VerseDB documents universe links on issues and story arcs, but not a series-to-universe relationship. See the [Metron API documentation](https://github.com/Metron-Project/metron/blob/master/api/README.md), [VerseDB issue API](https://versedb.com/api/docs/issues), [VerseDB universe API](https://versedb.com/api/docs/universes), and [VerseDB story arc API](https://versedb.com/api/docs/story-arcs).

## Goal

Allow a single Paperbunkr continuity to retain its provider-specific universe identities and let a user review evidence that Metron and VerseDB universe records refer to that continuity. Preserve each provider's IDs as separate identities. Never merge or link universes from names alone.

## Non-goals

- Claim that Metron's catalog is imported from ComicVine.
- Create direct provider-to-provider IDs for VerseDB and Metron where neither API supplies one.
- Infer a VerseDB series-to-universe relation that VerseDB does not document.
- Automatically merge continuity records or provider universe identities based only on a shared title, alias, publisher, creator, character, or one unverified issue overlap.
- Add universe/continuity behavior to ComicRack CE parity; CE's inspected code supports issue-level story arc and crossover fields but does not establish this richer universe model.
- Expand the separate follow-up audit of ComicVine/Metron provider-specific logs, status surfaces, and reading-list surfaces. That work remains after continuity linking.

## Existing Paperbunkr model

- `ComicMetadataExternalId` stores source-scoped external IDs for local issues and series. `ComicProvider` already includes ComicVine, Metron, and VerseDB.
- `Issue.SeriesId` connects each local issue to its local series.
- `ContinuityMembership` connects a local series to a local continuity.
- `Continuity` currently stores a Metron ID directly, plus Wikidata and Fandom identity fields.
- `ContinuityMetronMatchResolver` currently accepts Metron universe data only. In one path it falls back to a same-name continuity or creates one by name before adding the local series. This design removes provider-name equality as an identity decision for provider-backed links.
- `VerseDbScrapeAdapter` currently maps VerseDB issue story arcs, characters, and teams but drops the issue's `universes` array.

## Recommended design

### 1. Paperbunkr is the cross-provider hub

Use an already matched local issue as the bridge between provider issue records. The local issue may have separate ComicVine, Metron, and VerseDB external ID rows. Metron's `cv_id` can directly bridge ComicVine and Metron records when present. VerseDB joins the graph only through the VerseDB issue ID attached to that same local issue, unless VerseDB adds an explicit crosswalk in its API later.

Do not add provider foreign keys that assume one provider's ID is valid in another provider. Do not rewrite IDs into a shared namespace.

### 2. Store provider universe identities on the local continuity

Extend `ComicMetadataEntityKind` with `Continuity` and use `ComicMetadataExternalId` for confirmed Metron or VerseDB universe identities. ComicVine remains an issue/series cross-reference provider here; the design does not invent a ComicVine universe ID. The stored external ID is opaque and remains paired with its `ComicProvider`; provider labels or slugs are display data, not identifiers. Existing uniqueness rules for the external-ID table must also apply to continuity rows: one provider identity belongs to at most one local continuity, and a local continuity has at most one identity for that provider.

Keep the existing `WikidataId` and `FandomKey` fields outside this comic-provider identity path. Migrate existing Metron IDs into the external-ID rows with an additive, data-preserving migration. Keep compatibility reads for the existing `MetronId` column during rollout; remove that column only in a later cleanup after every consumer has moved and database state has been checked. If existing continuity rows contain duplicate or malformed Metron IDs, do not pick a winner silently: surface the conflict for resolution and preserve the original values.

Only accepted/confirmed mappings are persisted as continuity external IDs. Suggested mappings remain review candidates until the user accepts them. Keep provider names/aliases as refreshed descriptive metadata; a rename must not change the stored identity.

### 3. Map VerseDB universe data without inventing series membership

Map each VerseDB issue's documented `universes[]` entries, including numeric ID and display name, into the scraper's provider-neutral issue-detail result. Preserve the existing source-specific ID on the matched local issue. VerseDB issue universes may contribute evidence for the local issue's series continuity, but must not create a series-level provider universe assertion in the adapter.

Metron universe IDs continue to come from Metron's own universe relationship. The two providers' IDs remain separate even when the user links them to one local continuity.

### 4. Suggest cross-provider links from matched issue evidence

Generate a review candidate when provider universe identities are observed on issues that are already matched to the same local issue. Candidate evidence should show:

- The local issue and its separately stored provider issue IDs.
- The Metron universe ID/name and the VerseDB universe ID/name.
- The number and list of distinct matched issues supporting the pair.
- Related exact VerseDB story arc IDs/names where they add context.

A shared local issue proves the provider issue records were matched to one local issue; it does not alone prove that the two universe records are equivalent. Therefore, even a repeated co-occurrence creates a suggestion, never an automatic universe merge. A user may confirm that the two universe identities belong to one Paperbunkr continuity, keep them separate, or dismiss the candidate. Name/alias search can rank candidates but cannot confirm them.

The resolver must not auto-create a continuity or add series membership solely because a provider name matches a local continuity name. An exact, already-confirmed provider universe identity may associate the local series with its linked continuity. Otherwise, continuity membership from VerseDB is proposed for review, especially when only a subset of a series' matched issues reports that universe or issues report multiple universes.

### 5. Keep identity, membership, and story-arc relationships distinct

- A provider universe identity maps a provider catalog record to a local continuity.
- A continuity membership links a local series to a local continuity.
- A provider issue's universe list is evidence for that membership; it is not itself a series-level relation.
- A VerseDB story arc's `primary_universe_id` and `universes[]` provide arc context. An exact VerseDB arc ID identifies the VerseDB arc only; it does not prove identity with a Metron or ComicVine arc.

This distinction prevents an issue-level crossover from automatically collapsing separate universe records or making every issue in its series a member of every listed universe.

## User flow

1. The user scrapes/matches an issue through VerseDB and confirms the local issue match. Paperbunkr stores the VerseDB issue ID on that local issue.
2. If the local issue also has a ComicVine and/or Metron ID, Paperbunkr can compare the universe evidence reported by those providers for the same local issue.
3. Paperbunkr groups repeated universe-pair evidence into a continuity-link suggestion. The suggestion shows its source IDs and supporting matched issues; it does not change continuity membership yet.
4. The user confirms the VerseDB universe identity for the selected local continuity. Paperbunkr stores that provider ID alongside the Metron ID and applies only the explicitly accepted membership changes.
5. Future exact provider universe IDs reuse the confirmed link. New IDs, conflicting memberships, and ambiguous evidence return to review.

## Migration and compatibility

Use an additive migration for VerseDB universe mapping and `Continuity` external-ID support. Backfill existing Metron IDs only when they are non-empty and uniquely assigned. Record duplicate/malformed values for review rather than choosing a continuity or dropping the value. Keep the old Metron column readable while call sites migrate; avoid a startup-time network scan or catalog-wide lookup. Migration work must remain local and bounded so startup cost is proportional to the continuity rows being backfilled, not the user's comic library size.

The VerseDB universe adapter must tolerate missing/null universe arrays and unknown optional fields. Provider outages or rate limits must not block local continuity browsing or database migration.

## Verification

Focused tests are required because continuity correctness is part of the feature request:

- VerseDB issue universe IDs/names survive adapter mapping, including empty/null arrays.
- Provider IDs for ComicVine, Metron, and VerseDB stay source-scoped on the same local issue and cannot be mistaken for one another.
- A Metron `cv_id` cross-reference links the corresponding ComicVine issue/series when supplied; absence of that field does not trigger a name-based ID link.
- Repeated provider universe co-occurrence on already matched local issues produces a review candidate with evidence, not an automatic mapping.
- Same-named universe records with different provider IDs remain separate until confirmed.
- A confirmed identity is unique within its provider and cannot point at two local continuities; a conflicting assignment is surfaced without overwriting existing data.
- A VerseDB issue with multiple universes does not automatically assign every series issue or merge those universes.
- Migration preserves unique existing Metron IDs and handles duplicate/malformed legacy values without silently discarding them.
- User rejection/dismissal of a candidate does not recur immediately and does not mutate continuity membership.

No network calls are required for these tests; use captured VerseDB/Metron response fixtures and an isolated database context.

## Deferred follow-up

After continuity identity and membership are implemented and verified, audit the provider-specific ComicVine/Metron log, status, event identity, and reading-list surfaces from the earlier inventory and add VerseDB where its API semantics support it. Do not add VerseDB to Metron-only account synchronization or assume VerseDB public-list ordering is a story-arc relationship.
