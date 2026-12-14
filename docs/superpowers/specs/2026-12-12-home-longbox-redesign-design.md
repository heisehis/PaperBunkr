# Home redesign "Longbox"

## Background

Seventh Longbox screen after Library, Smart Lists, Events, the detail pages, characters, Insights and the reader. An audit scored the
old Home 4/10: a 210 px banner plus a 300 px carousel pushed the first row of covers below the fold; the carousel showed random picks with
no reason and rotated every 7 seconds; eleven sections of equal weight, several repeating the Library stage or Insights; a "Refresh
library" label that only reloads Home.

Design reference, approved on 2026-12-12: https://claude.ai/artifact/LVEupXFfrGg8YRxCwteaNH. Mock source:
`side-session-notes/.../home-mock-src/`. The one-for-one list of what must exist is
[2026-12-12-home-longbox-parity.md](2026-12-12-home-longbox-parity.md); where the mock and the list differ, the list wins.
Brand tokens, fonts, scroll bars and the control families are the Library spec's (`2026-12-10-library-longbox-redesign-design.md`).

## What Home is for

The Library resumes what you were reading. Insights reports how you have been reading. **Home picks what to read next and shows what is
new.** Nothing on Home is a second resume stage or a second statistics view.

## Decisions (all approved 2026-12-12)

| # | Decision |
|---|---|
| R1 | "Spotlight" becomes **Today's picks**: a longbox of reasoned picks replaces the accordion. |
| R2 | "From your pull list this week" keeps its name. |
| R3 | Recently added + Recently added books become **Just arrived**; Next in your book series + New books become **Book shelf**. |
| R4 | Because you read is one row with a seed switcher. |
| Q3 | The picks are the same all day (seeded by the local date); no rotation. **Not today** hides a pick until midnight. |
| Q4 | Continue reading, Up next and Needs attention start switched off, for current installs too (once), and stay available in Customise. |
| Q6 | Home keeps Because you read. Insights is not touched. |
| Q8 | Customise opens on Home; Preferences > Appearance > Home keeps the same list. |
| Header | Only the bold greeting and the search bubble survive from the old banner (user, 2026-12-12). |

## Layout

- **Header, one 60 px row:** greeting (day phase, seasonal), sub line of counts, refresh, Customise, search bubble. Ctrl+K opens the
  app-wide Quick open, as on the other Longbox screens.
- **Today's picks:** the longbox stage, up to seven books from four sources: Next up (top three of `UpNextResolver`), Just in (new
  arrivals of the last 14 days, two), Try (one recommendation from the most recently opened series), Wildcard (one weighted unread issue).
  One pick per series; each states why it is there. A spare wildcard replaces a skipped pick.
- **Sections** in the user's order, default order: Today's picks, Needs attention, Continue reading, Up next, Just arrived, Pull list this
  week, Book shelf, Collections, Because you read, Reading list (Just arrived comes first so an empty pull list does not take the first
  screen). The first three of the optional ones start off.
- **Customise panel:** a live page map, one row per section (drag, up/down, switch), Seasonal flourish, hidden recommendations, Reset.

## Data

- `TodaysPicksResolver` (Data) builds the picks; skips are stored in `home-picks.json` next to the database (no migration).
- `RecentArrivalsResolver` (Data) groups the last 14 days of added issues and books by local day and series.
- Counts for the sub line come from the same resolvers and `WeeklyDigest`.
- `HomeSectionKey` keeps its keys so skin layouts keep working; `bookRecentlyAdded` leaves the default list and is ignored if an older
  layout names it. A one-time upgrade (marker `home-longbox.applied`) hides the three optional sections.

## Not changing

Reading data, collection rules, reading-list rules, recommendation rules, the Wanted data, plugin and skin layout contract slots.
No database migration.

## Testing

Resolver tests (picks, skips, arrivals), view-model tests for the header counts, picks, skip and undo, arrivals, merged sections and the
upgrade, headless view tests for the stage, sections, Customise and keyboard reach, the XAML lint set, and renders at 1366×768 in the
default and Daylight themes.
