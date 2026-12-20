# Entity Profile Longbox Expansion — Implementation Plan

Implements [2026-12-16-entity-profile-longbox-expansion-design.md](2026-12-16-entity-profile-longbox-expansion-design.md).

## Scope and implementation boundaries

- Extend the existing entity page in place for Character, Team, Creator, and Publisher. Preserve the current Location behavior and provider set.
- Keep current tabs and route overflows into their full destination lists with focus/scroll feedback.
- Support reviewed VerseDB links, source-owned profile sections, approved VerseDB relationship lists, attribution, paging, and separation of remote facts from local shelf/read state.
- Do not edit ComicRack CE issue fields or issue-write behavior.
- Preserve all pre-existing uncommitted checkout changes. Do not revert, stash, switch branches, create worktrees, or commit.
- Keep code, XAML, and project files comment-free. EF-generated migration markers are allowed.
- Keep one owner for the new EF migration and model snapshot. Do not run builds or tests concurrently.

## Step 1 — Source-aware entity facts and relationship-list persistence

**Owner:** Data/migration worker.

**Files:**

- `src/Paperbunkr.Data/Entities/EntityPageData.cs`
- `src/Paperbunkr.Data/PaperbunkrDbContext.cs`
- `src/Paperbunkr.Data/Metadata/EntityFacts.cs`
- `src/Paperbunkr.Data/ComicVine/EntityProfile.cs`
- New relationship list/page persistence entities under `src/Paperbunkr.Data/Entities/`
- `src/Paperbunkr.Data/Migrations/` (one additive migration and the model snapshot)
- Focused tests under `src/Paperbunkr.Data.Tests/`

**Work:**

1. Add missing entity profile field kinds and DTO support for localized/original-language values and factual counts. Add explicit source kinds for Provider, User, and Existing/Legacy. Keep provider identity and `IsUserEdited` independent; persist only the minimal user-selection state needed to honor explicit Manage/review choices.
2. Backfill rows with known `SourceProvider` as Provider while preserving that provider; backfill rows without known provenance as Existing/Legacy. Add uniqueness/indexing only after duplicate positions have been resolved deterministically.
3. Make provider replacement scoped to the selected provider, entity, and fact kind. Never clear null/empty facts or rows owned by another provider. Keep user locks on the logical field across providers. Project the source-owned sections from the design: Metron base profile/relationships; ComicVine mock-specific Character facts only under ComicVine mode; VerseDB-only profile fields in a separate Story block. Keep one canonical value/set per fact, no sheet alternatives or unions, and source labels at block level. User edits and explicit Manage/review selections win without deleting other source rows. Retain profile aliases separately from `EntityAlias`, which is used for issue/entity matching.
4. Add provider-aware cached relationship lists and pages with an owner key, relation, external owner, ordered rows, page continuation/total, page freshness/ETag, and generation state. Retain the last complete generation while a replacement refresh is incomplete.
5. Keep remote relationship cache data separate from local issue ownership/read projections.

**Verify:** Synthetic database migration/backfill, correct source-owned block assignment, one displayed set without cross-provider unions, user edits and explicit source choices, preservation of every unselected source row, provider-scoped replacement, deterministic per-list fallback, continuation/generation promotion and failure preservation, and no writes to the shared development database.

## Step 2 — VerseDB entity profiles and related-list transport

**Owner:** Provider/API worker. Depends on the DTO and persistence contract from Step 1 for cache writes; transport and mapping can proceed while that contract is being finalized.

**Files:**

- `src/Paperbunkr.Data/Metadata/VerseDbClient.cs`
- `src/Paperbunkr.App/Services/VerseDbEntityProfileSource.cs`
- New VerseDB relationship source/mapper files under `src/Paperbunkr.App/Services/`
- New or focused tests under `src/Paperbunkr.App.Tests/` and `src/Paperbunkr.Data.Tests/`

**Work:**

1. Add typed search/detail mapping for Character, Team, Creator, and Publisher using only documented VerseDB resources and fields. Keep Location unsupported.
2. Preserve populated scalar, repeated, localized-name, alias, role, link, count, date, image, and source fields without fabricating values.
3. Add paged relationship requests for Character teams; Team roster/series; Creator credits/series; Publisher series/characters. Respect the documented page-size ceiling and expose total/continuation without eagerly loading whole catalogs. Do not add unapproved remote issue catalogs.
4. Carry response cache directives, ETag and freshness into the persistence layer; never persist `no-store` responses.
5. Map remote issue identity to a local issue only when the match is unique. Leave local status unknown for ambiguous or absent matches.

**Verify:** Canned JSON and fake HTTP handler tests for all type mappings, sparse responses, paging, continuation, cancellation, cache metadata, failures, and ambiguous local matches. Automated tests must not call VerseDB.

## Step 3 — Explicit link/review transaction and source-safe profile refresh

**Owner:** App workflow integrator.

**Files:**

- `src/Paperbunkr.App/Services/EntityProfileCompletion.cs`
- `src/Paperbunkr.App/ViewModels/MetadataEntityDetailScreenViewModel.VerseDb.cs`
- App service wiring/registration files only where required
- Focused workflow tests under `src/Paperbunkr.App.Tests/`

**Work:**

1. Generalize current Character-only search, candidate, detail, review, refresh, and attribution behavior to Character, Team, Creator, and Publisher.
2. Stage candidate identity through field review. Commit the VerseDB external identity and accepted fields in one transaction only after explicit final confirmation; cancellation and uniqueness failures leave neither committed.
3. Preserve existing provider rows and user locks. Keep the sheet's canonical projection to source-owned blocks: Metron base profile/relationships, ComicVine mock-specific Character facts only when `S.cv` is active, and VerseDB-only profile fields in a distinct Story block. Put source labels at block level; show no alternatives or unions on the sheet. Show alternatives only in existing Manage/review, and persist an explicit user selection without deleting alternatives. Permit link-only confirmation with no accepted facts. Do not auto-match by name.
4. Respect VerseDB cache restrictions and the current custom-image/user-edit protections.

**Verify:** Link confirmation/cancel atomicity, uniqueness conflict rollback, link-only confirmation, conflicting values and explicit choices, source-owned block labels, user locks across refresh, empty provider values, and no changes to ComicRack issue data.

## Step 4 — Entity sheet presentation, full-list overflow routes, and paged tabs

**Owner:** Avalonia UI worker. Depends on the Step 2 mapping contract and Step 3 page state; code can be staged in its own partial ViewModel file while those APIs land.

**Files:**

- `src/Paperbunkr.App/Views/MetadataEntityDetailScreenView.axaml`
- New `MetadataEntityDetailScreenViewModel` partial file for sheet groups, list paging, and target-section focus
- Existing entity tab/item types only when required for a supported VerseDB relation
- Focused view-model/render tests under `src/Paperbunkr.App.Tests/`

**Work:**

1. Keep Metron's base profile/relationships in their existing sections. Show ComicVine real name, origin, debut, powers, and Ally/Enemy facts only when ComicVine mode (`S.cv`) is active, with ComicVine labels at block level. Put only VerseDB-only profile fields and factual counts in a separate VerseDB-labelled block inside Story. Keep one canonical value/set per logical fact; no provider alternatives or unions on the sheet. Publisher continues to use its existing facts strip because it has no Story tab.
2. Make each approved overflow point at the complete list it summarizes: add/fill a source-labelled facts section in Story, Connections, Career, Credits, or the corresponding existing list tab as appropriate. Creator Born routes to Career and focuses `CareerFacts`. Emit a Story/Powers overflow only for entity kinds with a Story tab and matching section; Creator has no Story tab, so omit its Power overflow unless a matching section exists in an existing tab. Never target missing `Overview/StoryFacts` or leave a visible overflow without a destination. Select the existing tab, then after layout scroll the target section into view and apply a short focus treatment. The timeline missing `+N` action must route to Not on shelf and focus/scroll to MissingPanel; tab selection by itself is insufficient. Preserve every other existing overflow destination and back/tab/scroll history.
3. Integrate VerseDB related lists into the matching existing tabs with source, loaded/total state, on-demand continuation, and loading/empty/error/retry states. Follow the per-list fallback in the design: Metron then VerseDB for Character Teams and Team roster; retain each other list's approved source order. Skip unsupported, unlinked, or empty sources. Show only the selected complete set on the tab; keep alternatives in Manage/review. Keep local owned/read/appearance lists local and separate from remote relationship lists and counts. In Creator Credits, suppress a VerseDB row that uniquely matches a local issue already shown in the local Credits grid, while retaining the remote total and the matched local read/owned state.
4. Keep local shelf/read counts and actions derived only from local data. Keep provider counts separate and factual.
5. Keep the existing sticky action and card behavior type-specific. Publisher facts obey the existing Facts setting; its mark remains static.
6. Reuse shared controls, dynamic theme tokens, motion policy, input service, accessibility labels, and the single-scroll layout. Do not add a new tab or local card flip for overflow.

**Avalonia guidance:** `avalonia-xaml`, `avalonia-layout`, `avalonia-data-binding`, `avalonia-mvvm`, `avalonia-controls`, `avalonia-graphics-animation`, `avalonia-input-interaction`, and `avalonia-pro-max` layout/design-system/components/motion/accessibility/review-checklist. The project design-language skill governs tokens, spacing, shared controls, dialogs, and typography.

**Verify:** Tab selection and section focus for every existing route/type, including Creator Born → Career/`CareerFacts`; no visible Creator Power overflow targets missing `Overview/StoryFacts`; source-owned fact blocks and per-list fallback; the separate VerseDB Story block; ComicVine mode gating; block-level labels; no sheet alternatives/unions; explicit Manage/review alternatives; neutral Connections heading; Creator Credits de-duplication with remote totals/local state preserved; pagination state for the selected source; theme-safe XAML; keyboard/pointer operation; focus visibility; reduced motion; and rendered layouts at 1366×768 and a narrow width. Replace the existing `TheStage_ShowsCollage_MoreOnlyWhenItOverflows_AndPlusNFlips` assertion with route/focus behavior (including timeline missing `+N` focus/scroll to MissingPanel) while keeping the explicit card flip control independent.

## Step 5 — Integration, parity, review, and app build

**Owner:** Integrator; all contributors stop editing before this step.

**Files:**

- `docs/superpowers/specs/2026-12-16-entity-profile-longbox-expansion-parity.md`
- `docs/paperbunkr-todo.md` (update existing dirty section without overwriting unrelated edits)
- Any implementation files required to resolve integration findings

**Work and verification:**

1. Cover every type, existing overflow route, source-labelled block, link/review state, list state, and mock control in the parity checklist. Specifically verify timeline missing `+N` focus/scroll, a neutral Connections heading, and Creator Credits remote/local duplicate suppression with remote totals and local read/owned state intact.
2. Run focused Data coverage (`EntityCastDataTests`, `EntityProfileParserTests`, `EntityProfileFetchTests`, `EntityPageResolverTests`, `EntityRelationsTests`, `EntityIndexSyncTests`, `ComicMetadataExternalIdSyncTests`, and migration tests) and App coverage (`EntityProfileCompletionTests`, the entity page view-model/kind/control/text/parity tests, and `SeriesStructureUiTests`). Run `XamlConsistencyLintTests`, `ThemeHardcodedColorLintTests`, and `SharedControlsStyleTests`. Automated provider tests use fixtures only.
3. Run the Avalonia pre-delivery review checklist and inspect renders for 1366×768 and narrow layout across light, dark, and Matrix themes; verify reduced-motion and keyboard focus.
4. Scan changed source/XAML/project files for comments and hard-coded theme colors; inspect migration status and ensure test databases are isolated.
5. Confirm no concurrent build/test and that Paperbunkr is not running. Build Debug into `src/Paperbunkr.App/bin/Debug`; if the user app locks outputs, use a scratch `OutDir` and do not terminate the app.
6. Do not tell the user to open the app until every parity item is covered and the built output is verified.

## Dependency order

```text
Step 1: data schema and persistence
  ├─ Step 2: provider DTOs, endpoints, mapping, and paging
  └─ Step 3: reviewed identity/profile transaction
       └─ Step 4: sheet UI, destination focus, and paged tabs
            └─ Step 5: parity, tests, review, and Debug build
```
