# Saved local entity preview parity

Visual authority: the saved local `Longbox Entity Profile Study`, last edited 2026-12-16 07:36, and the user's comparison screenshots. This checklist supersedes visual claims based on the older Claude-hosted character mock. Prototype fixture data and its type/state toolbar are excluded from application UI.

## Profile and character box

- [x] Compact 100×142 Character/Team collector card, square Creator, landscape Location, static Publisher mark.
- [x] Card border, orange plate, fans, own flip action, hover motion and reduced motion match the saved preview.
- [x] Header contains identity, aliases, bio, existing actions, and actual local reading progress.
- [x] Facts strip contains separate compact groups with working destination overflows.
- [x] Story starts with profile heading and local/catalog counters, then a responsive two-column sheet.
- [x] Identity and physical profile uses a dense three-column datum grid with provenance.
- [x] Powers use individual wrapping chips; weaknesses, equipment, abilities and roles have their own groups.
- [x] Source-aware facts use a compact datum grid; provider IDs are hidden and manual edits retain provenance.
- [x] All populated fields are reachable without duplicate provider alternatives or joined paragraphs.
- [x] Local timeline follows the profile; local read/owned state remains distinct from remote catalog counts.

## Teams, affiliations and related lists

- [x] Each team, member, creator, ally and enemy is a separate row card with its own source.
- [x] Rows use three responsive desktop columns and one compact column; no narrow centered text column.
- [x] Large relationship sets remain bounded per page and every entry is reachable.
- [x] Local entity links open their actual existing route; unmatched names never masquerade as owned/local entities.
- [x] Remote roster/series/credit rows use the same responsive layout with loading, offline, empty, retry and continuation states.
- [x] Character Teams and Team Members overflow select Connections and focus the complete list.
- [x] Existing local relationship graph and shared-issue actions remain available after the profile relationship list.

## Other entity types and flows

- [x] Team Story shows formation/headquarters/profile and roster highlights from held data.
- [x] Creator Career shows career facts, roles and awards in the preview layout, preserving runs and local credits.
- [x] Publisher header facts remain compact and populated-only; Series/Continuities/Characters/Years remain reachable.
- [x] Location uses existing sources with no VerseDB link or request.
- [x] Search/link/confirm/review/cancel, provenance, user-edit locks, image/edit/merge, pin, View settings and keyboard actions retain behavior.
- [x] Each existing tab, sort/filter, Want action, context menu and back/scroll state remains functional.

## Evidence

- [x] Actual control renders reviewed at 1366×768 in Default, Daylight and Matrix.
- [x] Compact layout reviewed at 640 px with no clipped facts or horizontal text spill.
- [x] Dense fixture includes physical fields, 17 powers and 130 allies; every relationship is reachable.
- [x] Relevant entity, provider projection and style tests pass.
- [x] Debug output is current in `src/Paperbunkr.App/bin/Debug`.

Evidence: 100 entity-page tests passed after the final typography change; the 23 rendered page cases also passed after the Publisher mark fix. Six relationship pagination/link tests and 26 VerseDB profile tests passed. Actual 1366×768 captures were reviewed for Character, Team, Creator, Publisher, and Location in Default, Daylight, and Matrix; Character was also checked at 640 px with 17 powers and 130 allies. The final Debug build succeeded and its app DLL was updated at 23:07 on 2026-12-16.

The full XAML lint run passed 17 of 19 checks. Its two failures are in untouched BookReaderScreen, BooksScreen, and PdfPageReaderScreen views. No live VerseDB call was made in this visual parity pass; the provider projection was exercised with the stored-data fixtures and 26 VerseDB profile tests.

## Long biography polish · 2026-12-17

- [x] Biography is removed from the compact datum grid and rendered as a readable paragraph in the Source-aware facts card, with its source label intact.
- [x] The Source-aware facts card spans the profile width; the biography stays within a 720 px reading measure and remains fully visible in the page scroll.
- [x] Desktop 1366×768 and compact 640×768 captures show the card without a narrow prose column or horizontal clipping.
- [x] All 15 `EntityPageOverflowNavigationTests` cases pass, including the new long biography layout test.
- [x] The normal Debug app build succeeded and updated `src/Paperbunkr.App/bin/Debug/net10.0/Paperbunkr.App.dll` on 2026-12-17.
