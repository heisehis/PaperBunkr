# Local entity preview inventory

Source: `C:/Users/Ehis/AppData/Local/Temp/paperbunkr-character-sheet-brainstorm/.superpowers/brainstorm/659-1797397699/content/character-sheet-layouts.html`, including every later style/script override, and `C:/Users/Ehis/AppData/Local/Temp/paperbunkr-character-sheet-brainstorm/mock.js`. This inventory describes that local preview, not the earlier Claude mock. Reference viewport: 1366×768.

## Shared product composition

- Library → type → entity breadcrumb; command search, View and shortcuts controls.
- Compact hero: card/static mark, sourced overline, Anton uppercase name, aliases, brief bio, primary and secondary actions, local read ring. Warm surfaces, paper text, orange accent and gold detail; use application DynamicResource tokens rather than literal preview colours.
- Preview hero grid: 122 px / flexible / 112 px, 18 px gap; location uses 160 px in the first column. Parent implementation uses its approved 20 px gap and 20,12,20,16 margin, then hides the right panel and uses a 12 px gap below 760 px.
- Compact fact strip with labelled values, chips and routed overflow controls; sticky type-specific tabs with a right-aligned primary action added by the final script override; one page scroll.
- Body uses sourced count cards, profile groups or catalogue rows. Local owned/read counts remain distinct from remote catalogue totals. Source tags accompany facts and relationships; conflicting provider/user values retain provenance.
- VerseDB attribution appears for supported types, never Location. Linking has search, selected candidate, fact review, preservation of user edits, and explicit confirmation. List footer provides load-more for paged relationships.

## Collector card: exact local shapes and states

| Type | Front / shape | Back / interactions |
| --- | --- | --- |
| Character | 100×142; 3 px paper border, rounded corners, full-bleed art, orange uppercase Anton nameplate | Flips on click or the remappable Cast.Flip action; brief real identity/origin summary, powers when supplied, local shelf/read totals |
| Team | Same 100×142 portrait treatment | Actual team card fields, local shelf/read totals; same flip/tilt/fan interaction |
| Creator | Final override: 108×108 square; nameplate suffix “portrait” | Actual career card summary and local counts; same interaction |
| Publisher | 58 px high paper-backed static name mark | No card, fan, tilt, flip hint, focusable flip target or read ring; the actual publisher name is always legible |
| Location | Final override: 142×82 landscape; nameplate suffix “setting”; 160 px outer slot | Brief actual location summary and local counts; same interaction; no VerseDB dependency |

Card details: fans inset 6 px, resting rotations −7°/+7°, hover rotations −15°/+15° with −11/+11 px translations; card sits approximately 9 px from the slot edge. Product uses an 8 px margin, application radius/shadow/motion tokens, and the supported 15 px Anton plate/title scale instead of the preview's 14/16 px. Outer slots are 122 / 128 / 160 px for portrait / creator / location, including clearance. Border stays paper-coloured on both faces. Below the card, the wrapped caption reads “COLLECTOR CARD · CLICK / [current binding] TO FLIP”; an unbound action leaves “CLICK TO FLIP”. Existing pointer tilt and sheen are preserved. Reduced motion swaps faces immediately and disables pointer tilt/fan motion.

The preview back is a single static Peter Parker sample for every type: title, Real name, Origin, shelf/read line. Product uses existing `CardRows` instead, never that stale sample. It displays at most two identity rows (one for Location), prioritises Real name/Origin for Character, and separates an available Powers row. Counts come directly from `ShelfCount`/`ReadShelfCount`, without the old three-column stat grid. Long summaries trim, with full text in tooltips; full facts remain in Story/Career. No expansion or nested scroll is needed.

## Type-specific page inventory

| Type | Hero actions and compact facts | Tabs and default content |
| --- | --- | --- |
| Character | Continue reading, Read in order, Pin, Show in Library, Manage/VerseDB link or refresh; Debut, Powers, Teams, Created by | Story; Appearances; Connections; Series; Events; Not on shelf. Story: local shelf/read, remote appearances/series/team/arc counts, Identity & physical profile, Powers & abilities, Source-aware facts, local milestones |
| Team | Continue reading, Read in order, Pin, Show in Library, Manage/VerseDB; Formed, Roster and Series overflow | Story; Appearances; Connections; Series; Events; Not on shelf. Story: team profile and roster highlights, sourced catalogue counts; Connections holds full roster |
| Creator | Read in order, Pin, Show in Library, Manage/VerseDB; career roles, Awards, Credits, final Collaborators overflow | Career; Credits; Collaborators; Series; Not on shelf. Career: roles, awards, series/local credit summaries; born/died/birthplace/country/aliases/links; award names and available years |
| Publisher | Show in Library and Manage/VerseDB; no Pin/read ring. Final facts override: Founded, First published, HQ, Parent, Website, Status, Aliases; Series/Characters overflow | Series; Continuities; Characters; By year. Default Series: publisher summary cards and series list; catalogue totals are informational |
| Location | Read in order, Pin, Show in Library, Manage; Most seen here/Appearances plus final people-overflow control | Story; Appearances; Who’s been here; Series; Not on shelf. Story: current-provider notice and local appearances; no VerseDB link, badge, attribution or request |

Character identity group includes real/hero names, aliases/other identities, gender, birthday, real-person flag, rights, race, birthplace, occupation, height/weight, citizenship, education, eyes/hair and publisher. Powers group includes complete powers, weaknesses, equipment and abilities/roles. Source-aware facts cover debut, creators, origin, bio and catalogue relationships. Show only genuinely held values.

## State and routing inventory

| State / action | Preview result and product expectation |
| --- | --- |
| Ready | Type's selected body, sourced facts and real local/remote counts |
| Empty | Body says no VerseDB facts/relationships and offers link/refresh; held local/provider profile and shelf remain |
| Loading | Body loading message; existing profile/card/shelf remain available |
| Offline | Unavailable-source message; cached sourced facts and local collection remain usable |
| Unlinked | Supported types replace verified badge with unlinked badge and link action; local facts remain; Location ignores it |
| Overflow | Opens the correct existing tab and focuses its complete section; Powers overflow never flips the card |
| Load more | Appends the next real provider page; footer count and button state follow actual results |
| Card front/back | Maintains the selected type's shape; resetting entity cancels an in-flight flip and returns to front |
| Reduced motion | No pointer tilt; immediate face change; fan transforms suppressed; content and keyboard action remain available |

## Prototype-only content and verification limits

The top 46 px study toolbar, type/state switches, “Unlinked demo”, viewport caption, “Same shared entity page”, “EXISTING TAB/EXPANDED/ENRICHED”, instructional notes and toast-only handlers are prototype scaffolding. Sample people, dates, facts, counts, awards, gradient placeholder art/fans, `#001` collection numbers, the static Peter Parker back, six sample rows, generated “Catalog entry N” rows and the sample VerseDB candidate/ID are demo data, not product defaults or real API results.

Collector implementation touches only its AXAML/code-behind and `Styles/EntityCollectorCard.axaml`. It uses the existing `CardRows`, image/fan keys, name/type properties, local counts and `FlipCardCommand`; no new view-model binding is required. `RebuildCard` remains the authority for provider and spoiler visibility, so a fact omitted there is deliberately not recovered by the view. Parent review should confirm that projection supplies any desired VerseDB-only identity/power summaries.

Source review only in this worker: no builds, tests or application renders were run. Parent owns serial compilation, visual comparison and runtime input/theme checks. No explicit old card-size assertions were found in `Paperbunkr.App.Tests/EntityPages`; any external assertions using 164×236, 188×188 or 244×156 must change to 100×142, 108×108 or 142×82 respectively. Existing named controls (`Frame`, `CardButton`, `Tilt`, `Front`, `Back`) and `cardFan` classes remain for the interaction checks.

CE check: `_reference/ComicRackCE/ComicRack.Engine/ComicInfo.cs` exposes Characters, Teams and Locations as metadata strings; `ComicBook.cs` resolves publisher artwork. Collector cards and these provider profiles are the approved Paperbunkr UI extension, not inferred CE entity statistics.
