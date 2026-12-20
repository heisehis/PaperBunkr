# Entity Profile Longbox Expansion — Parity Checklist

Tracks the approved [design](2026-12-16-entity-profile-longbox-expansion-design.md) and [implementation plan](2026-12-16-entity-profile-longbox-expansion-plan.md). The 2026-12-10 character Longbox checklist remains the baseline for existing controls and states; this checklist covers the expanded sheet, VerseDB flows, destination routing, and regressions specific to this pass.

## Character profile and facts

- [ ] Story shows every populated Metron base-profile field and keeps existing local bio/profile values intact.
- [ ] ComicVine real name, origin, debut, and powers are limited to the gated ComicVine block in Story; Ally/Enemy facts are in Connections, not Story.
- [ ] Metron Creator/Team/Member relationship facts appear in the Metron-labelled Connections section; ComicVine Ally/Enemy facts appear only when `S.cv` is active.
- [ ] Story shows VerseDB factual appearance, series, team, and story-arc counts separately from local shelf/read counts.
- [ ] Count labels identify VerseDB as source; counts without an approved list endpoint remain informational.
- [ ] Empty fields are omitted; no invented power score, rating, graph, or inferred fact appears.
- [ ] VerseDB profile aliases remain profile data and do not enter `EntityAlias` name-matching rows.
- [ ] Metron remains the labelled base-profile source and the source for its Creator/Team/Member relationship section; provider-backed rows are never headed “Local relationships.”
- [ ] By default, ComicVine real name, origin, debut, and powers appear in the ComicVine-labelled Story block only when the existing ComicVine mode (`S.cv`) is active; user-edited or explicitly selected values remain canonical.
- [ ] By default, ComicVine Ally/Enemy facts appear in the ComicVine-labelled Connections block only when `S.cv` is active; they are not unioned with Metron relationship sets, and user-edited or explicitly selected values remain canonical.
- [ ] The mock's “First on your shelf” debut fallback remains when no eligible ComicVine debut is available.
- [ ] VerseDB fields with no equivalent established-source field appear only in a distinct, VerseDB-labelled block inside the existing Story tab; a user-selected VerseDB value for an established field remains in its original logical section, not the VerseDB-only block.
- [ ] VerseDB factual counts appear in that VerseDB block and remain separate from local shelf/read counts.
- [ ] Provider source labels appear at block level. Each logical field/set appears once; no provider alternatives or cross-provider unions appear on the sheet.
- [ ] User-edited and explicitly user-selected values remain canonical and retain provenance; provider refresh replaces only that provider's rows, and empty/null results never clear stored facts.
- [ ] Profile aliases remain separate from `EntityAlias` issue/entity matching rows.

## Team, Creator, Publisher, and Location

- [ ] Team profile shows all populated aliases/localized names/original locale, formation/disbanded dates, headquarters, and member/series/appearance/public-list counts.
- [ ] Creator profile shows all populated roles, gender, birth/death dates, birthplace, country, aliases/localized names/original locale, external links, and awards with years.
- [ ] Publisher Facts strip shows all populated founded/first-published years, aliases/localized names/original locale, headquarters, parent company, website, and status.
- [ ] Publisher facts wrap readably at 1366×768 and follow the existing Facts row setting.
- [ ] Publisher mark remains static; no Publisher Pin, Save as reading list, or card flip appears.
- [ ] Sticky primary action and label match each type: Continue, Read in order, or Show in Library.
- [ ] Location continues its existing Metron/ComicVine behavior and sends no VerseDB profile or relationship request.
- [ ] Per-type tabs, default tab, visibility, counts, filters, and primary actions remain correct.

## Explicit VerseDB link and field review

- [ ] Unlinked Character, Team, Creator, and Publisher expose Link VerseDB in the existing Manage flow; Location does not.
- [ ] Search results match the current entity type and show name, useful details, and VerseDB record link.
- [ ] Selecting a candidate does not persist an external identity link.
- [ ] Candidate profile type and external ID are revalidated before review.
- [ ] Field review in Manage shows all populated alternatives, source labels, current canonical values, and user locks; this is the only place provider alternatives are presented.
- [ ] Choosing a provider candidate makes that complete value/set canonical and source-labelled without deleting other stored candidates or changing their provenance.
- [ ] User may accept a link with no profile facts.
- [ ] Final Apply stores the external link and accepted profile values in one transaction.
- [ ] Cancelling search, candidate confirmation, or field review leaves no new external link or accepted values.
- [ ] Duplicate external identity or a concurrent uniqueness failure saves neither link nor accepted fields.
- [ ] Custom image and user-edited values are protected.
- [ ] A `no-store` profile can be previewed and explicitly linked, but no profile value, image, cache, or checked timestamp is persisted; the restriction is explained and fields are disabled.
- [ ] `no-cache` profile data is revalidated; credential values never appear in UI errors or logs.
- [ ] VerseDB attribution is visible and clickable whenever a VerseDB link, profile value, or relationship list is present.

## Overflow destinations and complete lists

- [ ] Character profile-fact overflow selects Story and focuses the complete source-labelled list.
- [ ] Character creator/team/ally/enemy overflow selects Connections and focuses the complete matching list.
- [ ] Team member/relationship overflow selects Connections and focuses the complete matching list.
- [ ] Appearances, Series, Events, and Not on shelf overflow route to their matching existing tabs and full lists.
- [ ] Creator Born overflow selects Career and focuses `CareerFacts`; career/awards overflow selects Career; credits/created-work overflow selects Credits; collaborator overflow selects Collaborators.
- [ ] Story/Powers overflow appears only for entity kinds with a valid Story tab and matching section. Creator has no Story tab, so its Power overflow is omitted unless mapped to a matching existing section; no visible action targets missing `Overview/StoryFacts` or does nothing.
- [ ] Location “Most seen here” overflow selects Who’s been here and focuses the complete local list.
- [ ] Publisher Series, Continuities, Characters, and By year overflow routes to each matching existing tab.
- [ ] Overflow selects the existing tab, scrolls the target section into view after layout, and applies a brief focus treatment.
- [ ] The timeline missing `+N` action selects Not on shelf and uses section navigation to scroll/focus MissingPanel after layout; tab selection alone does not satisfy this route.
- [ ] Overflow never flips the collector card; the card's own click/F action still flips it.
- [ ] Back navigation preserves the previous entity, selected tab, and scroll position.
- [ ] Every destination tab actually contains the values summarized by its overflow; no route lands on an unrelated list.

## VerseDB related lists and cache

- [ ] Character Teams loads only in Connections and resolves Metron → VerseDB; only the first populated complete set is displayed.
- [ ] Team roster loads only in Connections and resolves Metron → VerseDB; Team Series loads only in Series and retains its existing per-list source order, skipping providers without that exact list.
- [ ] Creator issue credits load only in Credits and resolve Metron → ComicVine → VerseDB; Creator Series loads only in Series and resolves the same order, skipping providers without that exact list.
- [ ] Publisher Series loads only in Series and Publisher Characters only in Characters; each resolves Metron → ComicVine → VerseDB, with VerseDB canonical when no established source has the same list.
- [ ] List selection respects user edits, then an explicit user source choice, then chooses the first populated equivalent set in the listed order; unsupported, unlinked, or empty sources fall through, VerseDB is last, and no populated candidate leaves the existing empty state.
- [ ] Each displayed relationship list identifies exactly one winning source and shows loaded count, known total, continuation, and loading/empty/error/retry state. Provider alternatives are source-labelled in Manage/review only.
- [ ] Relationship lists display the winning provider's full ordered set; they do not union providers or duplicate rows across source sections.
- [ ] The Connections heading is provider-neutral (for example, “Relationships”); it never describes provider facts as “Local relationships.”
- [ ] In Creator Credits, a VerseDB remote credit uniquely matching a local issue already shown in the local Credits grid does not render a duplicate item; VerseDB remote loaded/total counts remain based on remote results, and the matched local issue keeps its local read/owned state.
- [ ] Only the first page is fetched when a relevant tab is opened; Load more fetches the next page on demand.
- [ ] Large Publisher series lists are not downloaded eagerly.
- [ ] Complete cached generations remain visible during refresh; an incomplete refresh never replaces the last complete generation.
- [ ] `no-store` pages are session-only and never enter persistent list/page cache or a persistent generation.
- [ ] `no-cache` pages are revalidated; ETag, expiry, and response freshness follow provider directives.
- [ ] Remote provider counts/lists never become local owned/read/wanted state; local appearance and ownership/read lists remain local and separate.
- [ ] Local issue state appears only after a unique local match; ambiguous/unmatched entries show status as unknown.
- [ ] Remote relationship rows do not create or edit local issues.

## Existing features, layout, and quality checks

- [ ] Existing character Longbox baseline checklist passes, including header, commands, View settings, bio spoiler control, image/edit/merge actions, pin, continuity/role/imprint filters, local shelf/read bar, timeline, context menus, search/sort, Want controls, and keyboard actions.
- [ ] Existing Story, Appearances, Connections, Series, Events, Not on shelf, Career, Credits, Collaborators, Continuities, Characters, and By year panels remain reachable and functional.
- [ ] Single vertical scroller is preserved; no nested scrolling region is introduced.
- [ ] Layout is checked at 1366×768 and narrow width; all populated facts remain readable.
- [ ] Default/dark, Daylight/light, and Matrix themes render with semantic tokens; no hardcoded theme colors or local restyles of shared controls.
- [ ] Keyboard, pointer, remappable tab navigation, accessible names, focus order, and focus rings work.
- [ ] Reduced-motion behavior is checked; destination focus feedback remains usable without motion.
- [ ] XAML consistency, theme color, shared control style, accessibility, migration, and relevant view-model tests pass.
- [ ] App Debug output is built into `src/Paperbunkr.App/bin/Debug` and verified before handover.

## Screenshot follow-up — 2026-12-16

- [x] The facts strip grows to fit its wrapped groups instead of clipping them at a fixed 48 px height; headless renders checked the Character Story at 1366×768 and the Creator strip at 1366×768 and 640 px.
- [x] ComicVine powers collapse to one labelled set, including duplicate stored facts with different provider IDs; those IDs do not render.
- [x] VerseDB-only Character fields remain in their own Story block with one source label; the power overflow selects Story and focuses the complete list.
- [x] Creator role facts are grouped, and the card summary preserves Born / First work / Roles; creator credit de-duplication tests pass.
- [x] Targeted verification: 14 Entity page tests passed; 14 `EntityCastData` tests passed; Debug app build succeeded.
- [x] The 1366×768 Character Story first viewport keeps the approved Longbox sequence: hero, facts strip, tabs, then the timeline. The new source-labelled profile sheet follows the existing timeline and related strip.
- [x] Character Power renders once from the established ComicVine set by default; VerseDB-only Story facts contain only unique fields. Power overflow focuses that complete Story section without flipping the collector card.
- [x] Post-correction focused verification passed: 55 entity-page, resolver, Cast parity, and entity view-model tests. Both initial and overflow-route renders were reviewed at 1366×768.
- [ ] Full expansion parity remains open for the unchecked flows and themes above. The XAML lint subset ran 28 tests: 26 passed and two failures remain in untouched Book Reader/Books/PDF views.
