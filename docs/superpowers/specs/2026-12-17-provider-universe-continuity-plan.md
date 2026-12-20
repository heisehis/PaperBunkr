# Provider Universe Identity and Continuity Linking — Implementation Plan
*Implements: docs/superpowers/specs/2026-12-17-provider-universe-continuity-design.md*

## Step 1: Persist provider universe evidence on matched issues
**Files:** `src/Paperbunkr.Data/Entities/IssueUniverse.cs` (new), `src/Paperbunkr.Data/PaperbunkrDbContext.cs`, `src/Paperbunkr.Data/Metadata/IssueUniverseSync.cs` (new), `src/Paperbunkr.Data/Metadata/ComicProviderMerge.cs`, VerseDB adapter and related test files.
**What:** Add a source-scoped issue↔universe evidence table containing local issue ID, provider, external universe ID, and provider display name. Map VerseDB `universes[]` IDs and persist universe evidence from both VerseDB and Metron issue details. Enforce duplicate safety for the same local issue/provider/universe identity.
**Depends on:** none
**Verify:** Adapter fixture tests for VerseDB IDs, null/empty arrays, multiple universes, and persisted Metron/VerseDB evidence on the same local issue.

## Step 2: Make continuity provider identities source-scoped
**Files:** `src/Paperbunkr.Data/Entities/ComicMetadataEntityKind.cs`, `src/Paperbunkr.Data/Metadata/ContinuityProviderIdentity.cs` (new), `src/Paperbunkr.Data/Metadata/ContinuityMetronMatchResolver.cs`, `src/Paperbunkr.Data/PaperbunkrDbContext.cs`, new EF migration and model snapshot, migration tests.
**What:** Add `Continuity` to the existing external ID entity kinds and a helper to safely attach/read Metron and VerseDB universe IDs. Backfill unique, valid legacy `Continuity.MetronId` values into the existing external ID table; retain compatibility reads for the legacy column during the transition. Provider ID collisions must return a reviewable conflict and never resolve by name.
**Depends on:** Step 1
**Verify:** Migration tests for unique, blank, malformed, and duplicate legacy Metron IDs; identity tests for provider-scoped uniqueness, same-name/different-ID records, and conflict non-overwrite.

## Step 3: Generate explicit cross-provider universe suggestions
**Files:** `src/Paperbunkr.Data/Entities/ContinuityUniverseLinkDismissal.cs` (new), `src/Paperbunkr.Data/Metadata/ContinuityUniverseLinkSuggestionResolver.cs` (new), `src/Paperbunkr.Data/PaperbunkrDbContext.cs`, new EF migration/snapshot updates, resolver tests.
**What:** Pair Metron and VerseDB universe identities only when they occur on the same already-matched local issues. Require evidence from at least two distinct issues. Aggregate supporting issues and series, skip pairs with provider ID collisions or prior dismissal, and create no links while generating suggestions. Persist dismissals by the exact source-scoped universe ID pair.
**Depends on:** Steps 1–2
**Verify:** Resolver tests for repeated evidence, single crossover issue, multiple universes on one issue, absent provider bridge, provider ID conflicts, and dismissal.

## Step 4: Review and accept/dismiss suggestions in the app
**Files:** `src/Paperbunkr.App/ViewModels/SuggestionsChecksViewModel.cs`, `src/Paperbunkr.App/ViewModels/ContinuityUniverseLinkSuggestionRowViewModel.cs` (new), `src/Paperbunkr.App/Views/SuggestionsChecksView.axaml`, continuity identity display in `ContinuityPageViewModel.cs` / its view, and focused app tests.
**What:** Add a dedicated review section showing both provider IDs/names and the supporting matched issues/series. Accept links the VerseDB ID to the continuity already identified by the Metron ID, or creates that continuity using the Metron name if none exists; add only the memberships supported by the reviewed evidence. Dismiss stores the exact pair and does not alter memberships. Show confirmed Metron and VerseDB identities on the continuity page.
**Depends on:** Steps 1–3
**Verify:** View-model tests for accept/dismiss, existing-continuity reuse, create-on-accept, collisions, and no pre-confirmation mutation; render test for the new section. Review XAML with Avalonia component/theming guidance and the project review checklist.

## Step 5: Validate and record completion
**Files:** `docs/paperbunkr-todo.md` and any fixes revealed by targeted verification.
**What:** Update the roadmap with the verified implementation reference and evidence. Review migration startup work for bounded local processing and check the working tree to ensure unrelated in-progress changes remain untouched.
**Depends on:** Steps 1–4
**Verify:** Run the focused Data and App test classes listed in the implementation notes, then the fast App test set if runtime permits. Do not run builds/tests concurrently.

## Implementation verification (2026-12-17)

Completed in the working tree. Data build succeeded; the 17 focused adapter/resolver/sync tests and one isolated SQLite migration backfill test passed. App/test projects compiled; 30 focused continuity page and suggestions tests passed. `dotnet ef migrations has-pending-model-changes` reports no drift. The generated migrations were not applied to the user's library database. Visual runtime review at compact/wide sizes and alternate themes was not performed in this session.
