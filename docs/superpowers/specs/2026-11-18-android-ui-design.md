# Android UI — whole-app design

*Follows: docs/superpowers/specs/2026-11-17-android-reader-foundation-design.md (built and verified on the user's
Galaxy S20 FE, evidence in `docs/android/foundation-evidence.md`). Designed 2026-11-18 in a grilling round with the
user, with the visual companion wireframes in `.superpowers/brainstorm/927-1795001539/content/`.*

## 1. Goal and scope

Design the whole Paperbunkr Android UI: every screen Android can support, the shared visual system, and the storage
model under them, then build it in slices. Each slice is usable on its own; an area appears in the app only when its
slice lands (no empty or "coming soon" tabs).

**Screens designed here:** Welcome, Home, Library, Series page, Issue sheet, Reader, Lists (list detail, `.cbl`
import), Insights, Settings. **Books** gets a slot (the fifth tab) whose screens belong to the Books format milestone.
**Desktop-only, never on Android:** Wanted, Continuity map, plugins, the bulk editors, Compare.

**Out of scope:** desktop sync, formats other than CBZ, a continuous/webtoon reader mode, double-page spreads,
hardware-key and gamepad input (including volume-key page turns), a smart-list rule builder, tablet two-pane layouts,
iOS.

**Design target:** a library of **5,000 comics**.

## 2. Build slices

1. **Foundation v2:** SQLite storage with a one-time import of `catalog.json`; the light and dark palettes that
   follow the system setting; icons; the shared control families; the tab shell and navigation service; Settings.
2. **Library:** library folders and rescans; series grouping; series grid, All issues, filter chips, sort, search;
   series page; issue sheet; multi-select; mark read and unread.
3. **Home and Reader v2:** Home's rows; the reader bar (slider, fit modes, direction); hidden system bars;
   keep-screen-on; the page-turn animation setting; the "Next issue" end card.
4. **Lists:** reading lists, collections, `.cbl` import, built-in smart lists, Home's "Up next" row.
5. **Insights:** recording reading events; today, streak, week and month totals; one goal.

Every slice ends with a TalkBack pass on the phone and an entry in the evidence log.

## 3. Navigation

- **Bottom tabs:** Home, Library, Lists, Insights (Lists and Insights appear with their slices; Books becomes the
  fifth tab when it ships). Settings is a gear icon in each tab's header.
- Each tab keeps its own back stack. Series page and list detail push inside their tab; the reader opens on top of
  every tab. The tab bar hides in the reader and on Welcome.
- Re-tapping the current tab scrolls to the top; tapping it again at the top returns to the tab's main screen.
- Android back goes back within the current tab, clears an active search or selection first, and leaves the app from a
  tab's main screen.
- All of this lives in the shell's single navigation service (`TopLevel.BackRequested` or the Avalonia 12 equivalent).
  Screens do not add key handlers of their own (the project's input rule; gesture mechanics stay in their controls).

## 4. Visual system

Load `.claude/skills/paperbunkr-design-language` and the `avalonia` subskills (`CLAUDE.md`) for every step.

- **Palettes:** dark = the desktop's default tokens (`AppTokens.axaml`); light = the desktop's **Daylight** skin
  (`src/Paperbunkr.App/Assets/Skins/daylight/theme.json`: bg `#F7F3EC`, chrome `#FDFBF8`, border `#E2DBCB`, text
  `#2A2620`, textMuted `#6B6357`, textFaint `#948C7C`, accent `#985A27`, accentText `#8A5322`, accentSoft `#29985A27`,
  badge `#D19A3D`, badgeText `#241505`, success `#3E7A56`, surface0–3 `#EDE7DA/#F7F3EC/#FDFBF8/#FFFFFF`). Theme follows
  the system unless Settings overrides it (System / Light / Dark). Colours come only from `Pb*Brush` tokens.
  Danger and the cover scrim need light values; take them from the desktop if Daylight defines them, otherwise derive
  them and record the derivation.
- **Type:** the desktop scale, unchanged: 10 / 11 / 12 / 13 / 15 / 18 / 22, the same `pbText*` classes and values. No
  mobile override (the user rejected a larger phone scale). Text follows Android's font-size setting; if Avalonia does
  not apply it by itself, the app applies Android's font scale to the type tokens. Verify on the device.
- **Sizes:** controls look desktop-sized (28 dp chips, fields and segments; 40 dp primary button) and every tappable
  control has an invisible hit area of at least **48 dp** (Android's minimum). Desktop radii (squircles, never oval
  pills) and icon sizes 16 / 18 / 24 / 40; 24 dp icons in headers and tabs, 20 dp inline.
- **Spacing:** 4 dp grid, 16 dp page gutter (deviation from the desktop's 24, already logged in the foundation).
- **Shared families** in `src/Paperbunkr.Mobile/Styles/MobileControls.axaml`, built from the tokens: primary,
  secondary, ghost and danger buttons; icon button; filter chip; card; tab bar item; bottom sheet; confirm card; list
  row; cover tile. Views reuse them and never restyle them locally.
- **Icons:** Fluent UI System Icons via `FluentIcons.Avalonia` and `FluentIcons.Avalonia.Fluent` 2.1.337, the MIT-licensed
  package family already used by desktop. The arm64 Release comparison (docs/android/ui-evidence.md) showed the package
  implementation smaller than the copied-path baseline, so mobile uses the shared icon family. No text glyphs as icons;
  every icon-only control has an accessible name.
- **Motion:** the desktop's roles and tokens — Acknowledge (press), Reveal (sheets, confirm cards), Replace (tab
  content), Travel (pushing a screen; the reader fades in). Android's "remove animations" setting zeroes movement so
  surfaces only fade. No overshoot or bounce curves.
- **Page turns:** Settings offers None, Slide (default) and Crossfade; "remove animations" turns them off. *Deviation:*
  the desktop also offers Vertical, Book and Curl.

## 5. Screens

**Welcome** (first launch only): "Add a folder of comics" (primary), "Pick single files" (secondary), one line saying
files stay where they are. After the first add it opens Library and is never shown again; an emptied library shows
Library's empty state.

**Home:** a resume card for the last-read comic ("Page n of N"); rows for Continue reading (in progress = highest page
read above 0 and not finished; most recent first; up to 12), Recently added (12), and Up next in your lists (next unread
issue per reading list; Lists slice). An empty row hides; with nothing at all, one "Add comics" card. Tap a cover to read,
long-press for the issue sheet.

**Library:** header with search, sort and add (folder or files). Chips: Series / All issues switch the view; Unread and
In progress filter either view. Sort by recently read, title or date added, remembered per view. Pull down to rescan.
Search matches series, title and number as you type. Long-press starts multi-select: a bar replaces the tabs with Mark
read, Mark unread, Add to list (Lists slice) and Remove (confirm card first). Missing files keep the foundation's
"Can't reach this file" scrim and "Find file again" action.

**Series page:** cover, name, publisher and year, "n of N read"; "Continue #n" (first unfinished issue) or "Read again"
when done; issues in the desktop's issue-number order with progress bars; overflow menu with Mark series read / unread.

**Issue sheet** (long-press anywhere): cover, title, number, page count, file name and folder; Mark read / unread, Add to
list, Find file again (only when missing), Remove from library. Drag down or press back to dismiss.

**Reader:** the foundation's tap zones and swipes. A centre tap shows the bar: back, title, a page slider with "n / N"
(shows the target page while dragging, jumps on release), fit mode (Fit page, Fit width, Original — a subset of CE's
`ImageFitMode`), and the direction toggle. System bars hidden; screen kept on while the reader is open. Fit mode is
remembered per comic like direction; new comics use the Settings defaults. On the last page an end card offers "Next
issue" in the series.

**Finished** (used by Home, Library filters, the series page and Insights): an issue is finished when its highest page
read reaches 95 % of its pages (the desktop's `ReadThresholdPercent`, `IssueMetadataExtensions.cs:24`) or it was marked
read. The desktop also counts reaching the "story end" (after trailing ad pages); mobile has no ad-page detection, so
there the story end is the last page — a logged deviation.

**Lists:** reading lists and collections, then the built-in smart lists (Unread, In progress, Recently read). New list;
Import `.cbl` from a file. List detail shows issues in list order with progress; unmatched `.cbl` entries are greyed,
unopenable rows (verify the desktop's handling and match it). Collections reorder by drag handle; reading lists keep their
imported order.

**Insights:** Today (pages and time read, current streak); This week / This month (comics finished, pages read, a bar per
day or week); one goal (e.g. 20 comics this month), set here, counted from Finished events like the desktop's
`GoalResolver`, shown as a progress bar.

**Settings:** Appearance (theme); Reader (default direction, default fit, page-turn animation, keep screen on); Library
(folders: add, remove, rescan; "Clean up missing files" with a confirm card); Storage (cache size, clear thumbnails); About
(version, licences).

**Dialogs:** long-press actions use a bottom sheet; confirmations use a centred confirm card (the phone counterpart of the
desktop's `DialogCard`). Nothing is full-screen except the reader.

## 6. Storage and data flow

- **Engine:** SQLite via `Microsoft.Data.Sqlite`, hand-written SQL in `src/Paperbunkr.Mobile.Core/Data/`, WAL mode,
  app-private files directory, schema version in `PRAGMA user_version`, forward-only migrations with a test each.
  No EF Core (rejected: reflection fights trimming, and the desktop model pulls in `Paperbunkr.Engine`). No database work
  on the UI thread; view models call repositories. Measure the native library's APK cost in slice 1.
- **Tables:** `Comics` (the current catalog entry fields plus SeriesId, FolderId, Volume, Year, Publisher, Format, fit and
  direction overrides); `Series` (name, normalised key, publisher, year); `Folders` (bookmark, display name, last scan);
  `Lists` and `ListItems` (items keep the `.cbl` reference — series, number, volume, year, provider ids — when unmatched);
  `ReadingEvents` (desktop shape, below); `Settings` (key/value). Thumbnails stay cache files.
- **Moving off `catalog.json`:** on the first launch of the new version, import it in one transaction and rename it
  `catalog.v1.imported.json`. On failure, show the error and leave the file untouched for the next attempt. Test with real
  v1 files from the foundation.
- **Folder scans:** recursive walk of each folder through Avalonia folder bookmarks. That these are persisted tree-URI
  grants that survive process death and reboot is unverified: check it on the phone first, as the foundation did for
  files, with a native `ACTION_OPEN_DOCUMENT_TREE` fallback behind the same interface. Skip files whose reference, size and modified time are unchanged; fingerprint and read ComicInfo for new or
  changed ones; apply the foundation's identity rules, so a folder file matching a separately added comic becomes that
  comic; mark vanished files missing (never delete). Runs in the background with progress in the Library header and can be
  cancelled. Measure a 5,000-file scan on the phone; if Avalonia's folder walk is too slow, query Android's document
  provider directly behind the same interface.
- **Series rule** (matches CE and the desktop): key = ComicInfo `Series`, else the series parsed from the filename
  (`ComicNameInfo`); case-insensitive match, then `TitleNormalizer.NamesMatch`; trade paperbacks (Format tpb/trade
  paperback/trade) fold into an existing series by the desktop's `StripCollectionWording`. Volume is shown but is not part
  of the key (CE's `ComicBookGroupSeries` groups by `ShadowSeries` only). Link `src/Paperbunkr.Data/Metadata/TitleNormalizer.cs`;
  link `src/Paperbunkr.Engine/ComicNameInfo.cs` with shims for its `EngineConfiguration` and `StringUtility` uses; copy
  `StripCollectionWording`/`IsTradePaperback` with a source comment. *Deviation:* the desktop records a series-mismatch
  proposal when filename and ComicInfo disagree; mobile has no review screen, so ComicInfo wins silently.
- **`.cbl` import:** link the BCL-only desktop pieces (`CblFile`, `Matching/ComicReference`, `Matching/SeriesKeys`,
  `Matching/IssueNumberKey`, `TitleNormalizer`); extract `MatchEngine` from its EF-bound `LibraryIssue`; rewrite the
  `<Book>` parse with XDocument (CE's XmlSerializer container is not trim-safe).
- **Progress:** current page and highest page read with CE's rule; debounced writes, flushed on backgrounding. Mark read =
  CE `MarkAsRead` (both set to the last page; 1-page books to page index 1); Mark unread resets both to 0.
- **Reading events:** the desktop `ReadingEvent` shape (ItemType, ItemId, Kind Opened/Finished, TimestampUtc, PagesRead,
  ActiveSeconds, SeriesId, Publisher, PrimaryGenre, SeriesTitle, ItemLabel, HiddenFromHistory) and the desktop recorder's
  triggers: Opened when an issue loads; Finished once per session when the issue becomes finished (§5); session pages and active seconds
  when leaving the issue. Insights uses the desktop resolvers' rules (`GoalResolver`, `StatsResolver` for streaks and totals).

## 7. Errors

The foundation's rule stands: every failure explains itself where it happens and offers the next step; progress is never
discarded. Additions: a scan that can't reach its folder marks the folder "Can't reach this folder" with Reconnect, and its
comics stay, marked missing; a database that won't open (corrupt or from a newer version) is kept and renamed, never
overwritten.

## 8. Accessibility

Required in every slice: a TalkBack pass on the phone; names on every icon-only control; headings on screen titles and
sections; live announcements for scan progress and errors; contrast checked in both palettes (faint text only for icons
and dividers); text that grows with Android's font size without clipping, checked at the largest setting.

## 9. Testing and evidence

- **Mobile.Core (xUnit):** repository, migrations, `catalog.json` import, series grouping, scans against a fake folder
  tree, mark read/unread, reading events, Insights maths.
- **Differential tests against the desktop:** series rule, `.cbl` matching, issue-number order, the Finished threshold.
- **Headless (Mobile.Tests):** every view model; navigation (tab stacks, back, re-tap, search and selection clearing).
- **Lint on mobile XAML:** no hex colours, only `pbText*` type classes, no glyph icons, names on icon-only buttons.
- **On the phone** with the foundation's guarded adb scripts (see the user's phone-screenshot rules): each slice's
  behaviour; measurements of the SQLite size cost, cold start, a 5,000-file scan, scrolling and memory, reported as
  observations, not targets.
- Append every result, CE check and deviation to the evidence log.

## 10. CE parity and deviations

**Verified:** series grouping by `ShadowSeries` with filename fallback (`ComicBookGroupSeries.cs:9`, `ComicBook.cs:1489-1498`);
`ImageFitMode` values (`Display/ImageFitMode.cs`); `MarkAsRead` (`ComicBook.cs` MarkAsRead); progress rule
(`ComicBook.cs:353-392`).

**Deviations:** desktop type scale kept but 16 dp gutter; 48 dp hit areas; per-comic fit and direction memory; page-turn
choices limited to None/Slide/Crossfade; story end = last page (no ad-page detection); ComicInfo wins series mismatches without a proposal; built-in smart lists only;
Fluent icons as copied paths rather than the package (pending the size check).
