# Local entity preview parity correction

The user approved the saved local `Longbox Entity Profile Study` as the visual authority on 2026-12-16. Its file is `%TEMP%/paperbunkr-character-sheet-brainstorm/.superpowers/brainstorm/659-1797397699/content/character-sheet-layouts.html`; the companion source is `mock.js` in the brainstorm root. The latest request explicitly requires the app to match that preview across Character, Team, Creator, Publisher, and Location. This corrects the earlier implementation against the older Claude artifact.

## Implementation

1. Replace the generic Story fact tiles with the preview's stats row, identity grid, powers/abilities chips, and source-aware facts. Use stored values and actual local counts; omit absent data and prototype fixture counts. Preserve the existing timeline after the profile.
2. Replace concatenated team, member, creator, ally, and enemy paragraphs with individual source-labelled relationship rows, a responsive desktop grid, and incremental disclosure for large lists. Retain existing remote-list loading/retry/continuation and local navigation.
3. Match the compact collector card, type-specific proportions, plate, flip, fans, and reduced-motion behavior to the saved local preview.
4. Integrate the enriched Team Story, Creator Career, and Publisher header facts into their existing destinations. Keep Location on its current sources.
5. Check overflow focus, link/review flows, empty/loading/offline presentation, and source provenance. Preserve manual edits and local/provider state separation.
6. Render real controls in an isolated test database at 1366×768 in Default, Daylight, and Matrix and at 640 px. Inspect the actual images and run targeted entity and style tests before building Debug output.

Avalonia implementation follows `avalonia-layout`, `avalonia-data-templates`, and the pre-delivery review checklist. Paperbunkr semantic theme resources and input service remain the platform foundation. No database schema or provider API changes are required for this presentation correction. ComicRack CE has no corresponding entity profile pages; the existing Characters/Teams/Locations comic fields and starring semantics remain the established data inputs.

## Ownership

- Profile worker: new EntityProfileSheet view and ProfileSheet view-model partial.
- Relationship worker: new EntityRelationshipList view and RelationshipDisplay view-model partial.
- Collector worker: CollectorCard and its scoped styles; local-preview inventory.
- Integrator: existing entity screen, projection hooks, focused tests, parity evidence, and serialized builds.

The preview toolbar's entity/state selectors and fixture names/counts are design controls, not application data or new navigation destinations.
