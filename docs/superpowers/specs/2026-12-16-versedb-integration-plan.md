# VerseDB Integration — Implementation Plan

Implements [2026-12-16-versedb-integration-design.md](2026-12-16-versedb-integration-design.md).

## Step 1: Shared API client, credentials, and attribution foundation

**Files:**

- `src/Paperbunkr.Data/ComicVine/ComicProvider.cs` (edit)
- `src/Paperbunkr.Data/Entities/ExternalMetadataProvider.cs` (edit)
- `src/Paperbunkr.Data/Metadata/VerseDbClient.cs` (new)
- `src/Paperbunkr.Data/Metadata/VerseDbModels.cs` (new)
- `src/Paperbunkr.App/ViewModels/PreferencesScreenViewModel.cs` (edit)
- `src/Paperbunkr.App/Views/Preferences/ConnectionsSection.axaml` (edit)
- `src/Paperbunkr.App/Views/Preferences/ConnectionsSection.axaml.cs` (edit only if needed)
- Focused adjacent tests under `src/Paperbunkr.Data.Tests` and `src/Paperbunkr.App.Tests` if the existing project has matching coverage.

**What:** Implement the official REST calls, cancellation, cache/rate-limit handling, typed API outcomes, and credential read/write/remove using `CredentialStore`. Add the VerseDB connection row, required scopes help, and a reusable visible attribution link/pattern. Keep the client injectable for local deterministic validation.

**Depends on:** none.

**Verify:** Inspect API serialization and auth behavior; confirm the token is never included in logs/errors; review attribution placement against the Terms requirement. Live smoke checks remain opt-in.

## Step 2: Series search/link and issue UPC/ISBN lookup

**Files:**

- `src/Paperbunkr.Data/Entities/Series.cs` and `Issue.cs` (edit)
- New EF migration under `src/Paperbunkr.Data/Migrations/` plus its model snapshot (add Medium, Format, PublicationType; reuse existing `Issue.ISBN`)
- `src/Paperbunkr.Data/Metadata/VerseDbMetadataProvider.cs` (new)
- `src/Paperbunkr.Data/Metadata/MetadataLinkResolver.cs` (edit only if existing generic resolver needs a mapping extension)
- `src/Paperbunkr.Data/Entities/ComicMetadataExternalId.cs` mapping path (reuse)
- `src/Paperbunkr.App/ViewModels/DetailTabsViewModel.cs` and `src/Paperbunkr.App/Views/DetailTabs.axaml` (edit)
- `src/Paperbunkr.App/ViewModels/IssuePropertiesScreenViewModel.cs` and `src/Paperbunkr.App/Views/IssuePropertiesScreen.axaml` (edit)
- Existing issue property/editor persistence paths surfaced by `rg` during implementation (edit)

**What:** Add series medium/format/publication type. Add VerseDB to series search/link with confirmed candidate selection and field review. Expose the existing issue ISBN in the editor; add UPC/ISBN lookup, ambiguous-result selection, field-by-field preview, and explicit apply. Store selected issue identity using `ComicMetadataExternalId`; never change its SeriesId. Keep unmodeled fields as reference-only.

**Depends on:** Step 1.

**Verify:** Review all field mappings against the current `Series` and `Issue` entities, migration, and ComicRack CE ISBN behavior. Check that declined fields and null values remain unchanged and ISBN round-trips through its existing property.

## Step 3: Character search and reviewed character-sheet facts

**Files:**

- `src/Paperbunkr.Data/Entities/EntityPageData.cs` (append fact kinds)
- `src/Paperbunkr.Data/Entities/ComicProvider.cs` (VerseDB identity provider from Step 1)
- `src/Paperbunkr.Data/Metadata/VerseDbCharacterSource.cs` (new)
- `src/Paperbunkr.App/Services/EntityProfileCompletion.cs` (edit)
- `src/Paperbunkr.App/ViewModels/MetadataEntityDetailScreenViewModel.cs` and `.Longbox.cs` (edit)
- `src/Paperbunkr.App/Views/MetadataEntityDetailScreenView.axaml` (edit)
- Entity fact display/edit files located from the existing character page during implementation
- New additive EF migration if per-fact source/ownership requires schema storage

**What:** Add explicit VerseDB character search/confirm/link and profile retrieval. Reuse `EntityFact` for structured character sheet facts; add missing fact kinds and durable per-fact source/ownership so refreshes respect manual values. Present a review/apply stage for the profile and new facts. Route profile images through existing cache behavior and include attribution.

**Depends on:** Step 1.

**Verify:** Review that candidate choice is required, accepted facts persist with their source, manual facts survive later refreshes, missing values do not clear local data, and profile attribution remains visible.

## Step 4: Story arc and crossover identity

**Files:**

- `src/Paperbunkr.Data/Entities/StoryEvent.cs` (add VerseDbArcId)
- Add migration/model snapshot for `StoryEvents.VerseDbArcId`
- Story-event search/identity services under `src/Paperbunkr.Data/Metadata/` or the existing continuity/event resolver area (new/edit)
- `src/Paperbunkr.App/ViewModels/SuggestionsChecksViewModel.cs` and its story-event UI (edit)
- `src/Paperbunkr.Data/ReadingLists/ReadingListCanonicalDiff.cs` (include VerseDB issue references only if required by event/list matching)

**What:** Search and confirm VerseDB narrative story arcs for local story events, store their IDs, and use details/member issues as identity evidence. Preserve existing providers. Do not treat conventions/store events as StoryEvents or infer chronology from arc membership.

**Depends on:** Step 1.

**Verify:** Check explicit selection and preservation of existing IDs; verify event issue membership can be matched without producing chronology/prequel/sequel claims.

## Step 5: Public VerseDB lists in reading-list import

**Files:**

- `src/Paperbunkr.Data/ReadingLists/Sources/ReadingListSourceRegistry.cs` (register VerseDB source)
- `src/Paperbunkr.Data/ReadingLists/Sources/VerseDbReadingListSource.cs` (new)
- `src/Paperbunkr.Data/ReadingLists/Sources/ArcModels.cs` (carry VerseDB issue IDs, series IDs, annotations, and position as required)
- `src/Paperbunkr.Data/ReadingLists/Matching/ComicReference.cs` or its actual source type (add VerseDB identity fields)
- Existing list search/review ViewModel and UI (edit)
- Existing reading-list source/review tests only if explicitly authorized by a later testing request

**What:** Search all public VerseDB lists, display owner/type/ranking/count and attribution, fetch list detail in API order, convert issue entries, skip other entity types with counts, and disable import if no issue entries remain. Preserve VerseDB issue identity through the existing reconciliation review. Do not expand character/series/creator entries or create local lists before review.

**Depends on:** Step 1; Step 2's VerseDB issue identity mapping is recommended but not required to render candidate issues.

**Verify:** Inspect page traversal, ranked/unranked order handling, mixed-list skips, empty issue-list state, and attribution in both search and review.

## Step 6: VerseDB in the interactive scraper

**Files:**

- `src/Paperbunkr.Data/ComicVine/ComicProviderFactory.cs` (register VerseDB name, credentials, and availability)
- `src/Paperbunkr.Data/Metadata/VerseDbClient.cs` (series-issues and any issue lookup calls the adapter needs)
- `src/Paperbunkr.Data/ComicVine/Scraping/` (VerseDB adapter to the current search/issue/detail contracts)
- `src/Paperbunkr.Data/ComicVine/Scraping/ScrapeOrchestrator.cs` (stored VerseDB issue identity and UPC/ISBN resolution)
- `src/Paperbunkr.App/Scraper/ScrapeCoordinator.cs` (create/switch the VerseDB scraper source)
- `src/Paperbunkr.App/Scraper/ComicVineMatchReviewDialogViewModel.cs` (source attribution state)
- `src/Paperbunkr.App/Scraper/ComicVineMatchReviewDialogView.axaml` (visible VerseDB attribution link)
- `src/Paperbunkr.App/ViewModels/OrganizeScrapeSettingsViewModel.cs` and `.Pipeline.cs` (saved VerseDB default-source state and token status)
- `src/Paperbunkr.App/Views/Preferences/OrganizeScrapeSection.axaml` (VerseDB default-source card)
- `docs/superpowers/specs/2026-12-16-versedb-integration-design.md` (approved scope; this addition)

**What:** Add VerseDB to the existing interactive match dialog and expose it as a saved default under Preferences → Organize & Scrape → Source. Search series and their issues through VerseDB's paginated endpoints; map series, issue summaries, and issue details into the scraper's shared contracts; use stored VerseDB issue IDs or local UPC/ISBN lookup when available; and apply a confirmed match through existing proposal and field-selection behavior. Keep the source user-started and request-driven. Include the required VerseDB attribution in the dialog and keep the existing Metron and ComicVine paths intact. The default choice does not enable automatic new-file scraping or add VerseDB field-level secondary lookups.

**Depends on:** Steps 1 and 2 (the VerseDB client, credential, series/issue identity, and ISBN paths).

**Verify:** Review source switching and missing-token behavior, candidate and issue pagination, stored-ID/UPC/ISBN matching, ambiguous barcode handling, provider identity persistence, visible attribution, and that existing sources still work. Build the app; do not run/add automated tests in this pass unless explicitly requested.

## Scope and verification notes

- Keep each commit limited to VerseDB files and avoid staging unrelated existing worktree edits.
- Do not add or run automated tests in this pass unless the user explicitly asks; use code review and build diagnostics only if needed for implementation confidence.
- The VerseDB commercial-use restriction is a release constraint: do not enable this provider for commercial distribution without the required developer license.
- Any new `.axaml` view must be added with its code-behind in the same change. Load the relevant Avalonia subskills before touching XAML and follow Paperbunkr's input-service rules.
