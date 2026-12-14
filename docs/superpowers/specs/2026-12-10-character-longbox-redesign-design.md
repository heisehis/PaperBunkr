# Character pages "Longbox" and the Cast

## Background

The entity page (one screen for characters, teams, locations, creators and publishers) was audited at 4.5/10: with one appearance per
character the overview is nearly empty, there is no way to browse characters, the header is small, nothing says what you are missing, and
Metron's creators and teams are fetched and dropped. Approved mock (2026-12-10): https://claude.ai/artifact/6Cpm5kUp2sAoG6wztJX4qa.
Where the mock and this document differ, this document wins. The mock's art is stand-in art.

This replaces the layout in `2026-11-12-entity-pages-redesign-design.md`; its routing, generation guard, continuity filter, virtualization,
creator runs and context menus stay.

**CE parity:** ComicRack CE has no entity pages, so there is no behaviour to match. Two CE book fields are used as they are:
`Characters`/`Teams` (what "Not this character" edits) and `MainCharacterOrTeam` (the starring filter). Nothing new is written to files
except through the existing issue editor path.

## Decisions

| Question | Decision |
|---|---|
| Features | All eleven proposed, including merge and the spoiler-safe bio. |
| The Cast | A new nav rail item, also reachable from the command box and the breadcrumb. |
| ComicVine | Build both. Without a key (the user has Metron only today) the ComicVine parts are hidden and the debut reads "Earliest on Metron". |
| Missing issues | Fetched when the page opens, kept 7 days, "Check again" forces it. |
| Want on an unfollowed series | Adds the series with following off. |
| Want all | Acts on the filtered list, at most 50 per press, shows the count first. |
| Merge | Pick, preview, confirm. The old name is remembered, "Unmerge" lives under Manage. Comic files are not touched. |
| Not this character | Removes the name from the issue's field like the issue editor does (write-back setting applies), with Undo. |
| Spoiler-safe bio | Off by default. On: bio and card back stay behind "Show" until one issue with that character is read. |
| Pin | Characters, teams, creators, locations. Pinned ones lead the Cast. |
| Not on shelf | Characters and teams (Metron issue list), creators (Metron issues by creator), locations (ComicVine only). Not publishers. |
| Page types | All five move together. |

## Layout (1366x768 is the design size)

- Header row: back, "Library / Characters / name" (the middle crumb opens the Cast), command box, View, shortcuts. Replaces the Back link
  and the shell breadcrumb on this screen.
- Stage: collector card with two fanned covers behind it; overline, name (display font), aliases, two-line bio with More only when it
  overflows; Continue / Read in order, Pin, Save as reading list, Show in Library, Manage; continuity or role segments; read ring and the
  "N of M on your shelf" bar (opens Not on shelf). A faint cover collage and a portrait-derived tint colour the stage only.
- Facts row, one line: first appearance, then per type (creators, teams, powers / members / most seen here / created). Overflow is "+N",
  which flips the card.
- Sticky tab bar with the sliding underline; when stuck it also shows the portrait, name and Continue.
- Tab content. The page scroller stays the only vertical scroller.

## Per type

| | Card | Tabs |
|---|---|---|
| Character | 3:4 portrait | Story, Appearances, Connections, Series, Events, Not on shelf |
| Team | 3:4 portrait | as Character |
| Creator | square | Career, Credits, Collaborators, Series, Not on shelf |
| Location | 16:9 | Story, Appearances, Who's been here, Series, Not on shelf (key only) |
| Publisher | brand mark, no flip | Series (imprint chips), Continuities, Characters, By year |

Tabs with nothing in them are hidden. Primary action: Continue (character, team), Read in order (creator, location), Show in Library
(publisher). Publisher keeps no Pin and no Save as reading list.

## Pieces

- **Collector card.** Pointer tilt with a sheen, click or F to flip. The back lists real name, debut, creators, origin, powers (whatever
  is known) and shelf/read/series counts. Reduced motion: no tilt, no sheen, a cross-fade instead of a turn.
- **Story timeline.** Columns by year: owned covers fanned (spread on hover or focus), one "+N missing" slot, gap years collapsed, read
  ticks, progress, "Up next". Horizontal scroll; arrows walk it. Creators get Runs above it. "Show what's missing" hides the slots.
- **Appearances / Credits.** Reading order, Newest, Series; Unread only; Starring role (characters and teams, from
  `MainCharacterOrTeam`); search within these issues.
- **Connections.** Centre portrait, others placed and weighted by shared issues (up to 12), green allies and red enemies when ComicVine
  data exists, with Everyone/Allies/Enemies. Selecting one shows the shared issues with Open and Read these. Keyboard focusable nodes.
- **Not on shelf.** Remote covers, filters All / Main series / Elsewhere / Wanted, plus per cover to add or remove from Wanted, Want all,
  Check again, "checked <date>". Owned is decided by the Metron issue id, then series, number and year.
- **The Cast.** Characters, Teams, Creators, Locations; Pinned then Everyone; find box; sort by most appearances, name or recently read.
  Virtualized card grid.
- **Dialogs** (all `DialogCard`): change image (cover grid, choose a file), edit details (name, real name, aliases, description, "Use
  fetched values"), merge, Want all, shortcuts.
- **Context menus:** tile (Open, Open on the map, Show in Library, Pin); issue (Read, Mark read/unread, Add to reading list, Open series,
  Use cover as picture, Not this character); missing issue (Want, View on Metron); series (Open, Read from the first appearance, Save as
  reading list); event (Open, Open on the map).
- **View menu:** Facts row, Missing issues on the timeline, Spoiler-safe bio. App-wide and remembered.

## Data

One migration:

- `EntityState` (kind, id): pinned, which profile fields the user edited, facts-checked and catalogue-checked times, catalogue total.
- `EntityAlias` (kind, id, name): merged and renamed names.
- `EntityFact` (kind, id, fact kind, order, value, provider id): real name, origin, powers, creators, teams, members, allies, enemies,
  born, debut.
- `EntityCatalogIssue` (kind, id, provider, issue id, series id and name, number, cover and store date, image URL).
- `AppSettings`: the three View toggles.

Rules that follow from how `EntityIndexBulk` works (it matches issue text to entities by name and prunes empty ones):

- Names are mapped through `EntityAlias` before links are compared, so merged and renamed entities survive rescans.
- Renaming records the old name as an alias.
- Pruning skips entities that are pinned, edited or have aliases.
- Unmerge removes the alias and re-syncs the affected issues.
- Profile completion never overwrites a field the user edited.

## Providers

- Metron: keep `creators` and `teams` from the profile call; new calls `character/{id}/issue_list/`, `team/{id}/issue_list/`,
  `issue/?creator_id=`. The first page gives the total; later pages load in the background at low priority within the existing quota, and
  the tab says it is still loading.
- ComicVine (only with a key): `real_name`, `first_appeared_in_issue`, `powers`, `origin`, `character_friends`, `character_enemies`,
  `teams`, `creators`; location and person issue credits. Whether issue credits carry dates and covers, and whether issues can be filtered
  by an id list, is unconfirmed and must be checked against a live call before relying on it.
- Failures show one quiet note and never block the page. Everything from the library works offline.

## Keys

Through `IInputService`, remappable, scope Detail: continue (R), flip (F), pin (P), edit (E), unread only (U), search (/ and Ctrl+F),
tabs (1-6, bumpers), next and previous in the Cast (] and [), open the Cast (C), refresh (F5), want the focused missing issue (W).
Arrows and Enter inside the timeline, grids and graph are the controls' own keys.

## Motion and theming

Design-language roles only, tokens only (the card stock and sheen get named tokens), every theme including Daylight and Matrix, hover lift
on artwork only, no chart sweeps.

## Testing

Data tests: alias-aware sync, prune exemptions, merge/unmerge, catalogue matching, Want from a catalogue issue, starring filter, parsers
for the new provider responses (recorded JSON). View model tests: per type tabs and actions, spoiler gate, filters. Headless real-window
tests: keyboard reach, 1,000-item virtualization. Lint set. 1366x768 renders per type in default and Daylight. No test touches the dev
database.

## Order of work

1. Migration, data rules, providers. 2. Header, stage, card, facts. 3. Tabs: story, appearances, connections, series, events, publisher
tabs. 4. Not on shelf and Want. 5. The Cast, rail item, command box. 6. Dialogs, menus, keys, pin, edit, merge. 7. Tests, renders, parity
pass, build into `bin/Debug`.

## Shared files

`EntityTile` is also used by `ContinuityOverviewView`; the nav rail, `QuickOpenService`, input actions, `Styles/Controls.axaml` and the
migration snapshot are shared with the other Longbox sessions. Code starts after the Events and detail-screen sessions have finished.

## 2026-12-11 navigation change

The Cast no longer has its own rail item or screen title. It is the third choice of the switch on the Continuity screen
(Continuities | Events | Cast); the command box, shortcuts and breadcrumbs still lead to it. Rail and title items above that say
otherwise are superseded.
