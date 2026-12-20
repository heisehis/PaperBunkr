# Provider Bridge Implementation Plan

Design: [2026-12-19-provider-bridge-design.md](2026-12-19-provider-bridge-design.md). Stage 1 only; Stage 2 (name-only series suggestions and the Provider links queue) follows after on-screen verification.

Rules for every step: no code comments (CLAUDE.md), no new worktrees, check `tasklist` for Paperbunkr.App.exe before any build, run only targeted tests.

## Steps

1. **Barcode matching helper** (`Data/Metadata/BarcodeMatch.cs`): digits-only normalization, 12-digit-prefix rule for UPC with add-on, ISBN-10 to ISBN-13 conversion, `Matches(local, remote)`. Tests: `BarcodeMatchTests`.
2. **Metron ISBN lookup** (`MetronClient.FindIssuesByIsbnAsync`, `IComicIssueLookup` stays unchanged; a new small `IComicIsbnIssueLookup` interface) using the `isbn` filter, with the post-fetch identifier check making an ignored filter harmless.
3. **ProviderIssueBridge** (`Data/Metadata/ProviderIssueBridge.cs`) with result enum and outcome text. Tests: `ProviderIssueBridgeTests` covering single hit, no hit, two hits, identifier mismatch, series conflict, evidence written, no continuity created, idempotent rerun.
4. **Orchestrator hook**: `ScrapeOrchestrator.ProviderBridge` optional init property; call it after a VerseDB issue is applied; collect a count for the summary. `ScrapeCoordinator` supplies it when the Metron client can be created. Tests: orchestrator test with a fake bridge proving it runs for VerseDB only and never breaks a scrape when it throws.
5. **ContinuityUniverseAutoLink entity, DbSet, configuration and migration** (`AddContinuityUniverseAutoLinks`), then a migration test.
6. **AutoAccept / Undo / threshold re-check** in `ContinuityUniverseLinkSuggestionResolver` (or a sibling `ContinuityUniverseAutoLinker` if the file grows past clarity). Tests: `ContinuityUniverseAutoLinkTests` for the 3-issue threshold, exclusivity, dismissal, conflict refusal, undo, below-threshold flag.
7. **UI**: "Linked automatically" list with Undo on the Shared universes tab (`SuggestionsChecksViewModel`, `SuggestionsChecksView.axaml`, a row view model), following `paperbunkr-design-language` (tokens, `iconButton`/secondary button classes, no local restyling). Auto-link runs when the screen's check runs and after a bridge batch. Add `ScreenInput` handling only if the list adds a new shortcut; it adds none.
8. **Verification**: build the Data and App projects, run the new test classes plus the existing VerseDb, universe and scrape-orchestrator classes. No wide runs.
9. **Docs**: record status, evidence and open items in `docs/paperbunkr-todo.md`; add a project memory.

## Out of scope for this plan

Stage 2, VerseDB account sync, Wanted merge, comments.
