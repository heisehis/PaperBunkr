# Comic and manga detail screens "Longbox"

## Background

The detail screens were audited at 4.5/10: content starts below the first screen, controls are ordered by implementation rather than use,
read progress is hard to see, bulk actions hide behind right-click, and trackers sit three levels deep. Approved mock (2026-12-10):
https://claude.ai/artifact/X5KQ2WNeUnnthhvfvUzU6J. Where the mock and this document differ, this document wins.

The first mock replaced the credit and tag chips with a "box" of issue spines. The user rejected that: the chips stay on the page.

## Decisions

| Question | Decision |
|---|---|
| Picking an issue | The stage changes to that issue and offers "back to series". No side panel. |
| Under the stage | Credits and tags panel with picture chips, collapsed four columns, expanding in place; "See all in Details". |
| Metadata sources and trackers | Their own Sources tab. Details holds information, reader settings, credits and tags. |
| Dialogs | All restyled: edit issue, bulk edit, edit series, list options, cover picker, quick rate. Those opened from Library change there too. |
| New features | Mark all read, command box entries, new keys, View menu, tracker progress on the stage. |
| Book detail | Unchanged. It keeps `DetailHero` and `DetailBand`. |
| Spoilers and sub-groups | Data change in this build. |

## Layout (1366x768 is the design size)

- Header row: back, "Library / Series", command box, View, overflow, shortcuts. Replaces the "Back to Library" link and, on these two
  screens, the shell breadcrumb.
- Stage: cover, publisher/year/type line, native title (manga), title, status/content type/Undo/Needs review chips, facts, synopsis,
  actions (resume, mark all read, edit, change cover), progress ring with time left and missing count, tracker progress.
- Credits and tags panel. Hidden on the Details tab, which shows the full version.
- Sticky tab bar: Issues/Chapters, Specials, Related, Details, Sources, Activity, Plugins. When stuck it also shows cover, name and resume.
- Tab content.

## Credits and tags

- Collapsed: Credits (writer, art), Genres & themes, Characters, Teams & places; each capped with "+N more".
- Expanded: weight filter (All, Recurrent+, Defining+, Core), spoiler toggle, all eight credit roles, then a three-column flow of tag
  categories with sub-groups, then characters, teams and places.
- A category is the first segment of the tag's path; the second segment is the sub-group; deeper segments show as "Parent ›" on the chip.
  Tags with no category sit under "Genres" or "Tags".
- Weight marks: one, two and three chevrons for incidental, recurrent, defining; a ribbon and accent fill for core.
- Creator, character, team and location chips open their entity page (redesigned next, not here). Tag chips search the library.
  Right-click keeps today's menu, including reweighting.

## Data

- `IssueTag.IsSpoiler` (default false), one EF migration.
- A provider tag's category is stored as its full path without the tag name, not only the first segment. Existing rows keep working.
- Spoiler tags are still imported only when "Include spoiler tags when refreshing" is on; imported ones are flagged and shown blurred.
- Existing manga need a MangaBaka refresh to gain sub-groups and spoiler flags.

## Issues, chapters and selection

- Poster, list and card views as today, with "Next up", a read tick, progress bar, hover Read/details/more, and a select box.
- Plain click picks the issue for the stage; the select box, Ctrl and Shift click select. A floating selection bar offers read, mark
  read/unread, edit, scrape, rate, more and clear.
- Section headers keep progress, "Read this arc/run" and "Save as reading list".
- Manga chapters: filter and sort chips, grouping, volume blocks with a volume cover and progress, the configurable columns, missing
  chapters with MangaDex check and volume mapping.

## Keys

All through `IInputService`, remappable: read focused issue (R), mark read/unread (M), select (X), edit (E, Ctrl+I), peek (Space),
next view (V), tabs (1-7), list options, save layout. Existing Back, Ctrl+Enter, Ctrl+I and tab keys stay.

## Motion and theming

Design-language motion roles only; tokens only, so every theme works; Reduced motion removes travel and tilt.

## Testing

View model tests for grouping, filtering, spoiler handling and the new commands; provider tests for path and spoiler storage; migration
test; headless real-window keyboard tests; XAML lint set; 1366x768 renders in the default and Daylight themes.

## Order of work

1. Data and view models. 2. Header, stage, credits and tags. 3. Tabs: issues, chapters, related, details, sources, activity, plugins.
4. Selection bar, keys, command box, View menu. 5. Dialogs. 6. Tests, renders, parity pass, build into `bin/Debug`.

## As built (2026-12-11)

- Covers the layout, credits and tags panel, data change, tabs, tiles, selection bar, volume blocks, keys, View and overflow menus and
  command box entries above.
- The editor dialogs keep their field layouts. They already take the Longbox theme through `DialogCard` and the tokens.
- No peek key: Space already picks the focused cover.
- Cover size (Small, Medium, Large) is stored in the detail list layout (`PosterScale`).
- Also fixed while building: a finished issue counted as "in progress", so the resume button could point back at issue 1.
- Checked by headless renders at 1366x768 in the default theme with generated data. Not seen in the running app, not checked in a light theme.
