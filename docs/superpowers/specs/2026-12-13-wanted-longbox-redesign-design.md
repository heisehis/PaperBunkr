# Wanted redesign "Longbox"

## Background

Part of the Longbox rollout (`2026-12-10-library-longbox-redesign-design.md`). An audit scored Wanted 5.5/10: behaviour solid and user-verified,
look flat and unlike the redesigned screens. Approved mock (private artifact): https://claude.ai/artifact/LLLVa8MkK9K4a35xBPQd5s, source in the
session notes folder (`wanted-mock-src/`). Where the mock and this document differ, this document wins; every difference is listed below.
ComicRack CE has no wanted list, pull list, release calendar or acquisition (`_reference/ComicRackCE`), so there is no CE behaviour to match.

## Kept from the earlier redesigns (user-verified 2026-09-21, built 2026-12-02)

- Four tabs, names and order: This week, Releases, Pull list, Queue. No rename, merge or new nav item.
- Week-paged Releases with a month calendar showing release (red) and followed (green) dots; on-demand week fetch.
- Queue: one reconciled flat list (series group, issue, candidate rows), stage chips with live counts, sort names, scrape-review rows.
- Request / Follow / Hide / Restore semantics, the Metron mark, the New #1 mark, Order by, pull sheet, In your library.
- Track a series search with a source choice. Follow rules (pause, stop after, pause when it ends).
- Connect Metron card, optional download service, primary button Search now / Refresh releases, F5, toasts for transient messages, confirm for destructive ones.

## Changes

1. **Header, one row (Q1, Q2, Q9):** title, tabs with counts (This week none), spacer, Find box (`/`), status chip, primary button, overflow ⋯.
   - Status chip: dot + short text ("Metron · 2 h ago", "Metron · no download service", "No release source", "Updating…"). Click opens a Sources popover:
     release source (with Refresh / Connect), download service (Settings / Set up), weekly releases task (Run now), and "Stop reminding me".
     The chip carries a gold dot while no download service is connected and the hint is not dismissed; `WantedDownloadHintDismissed` keeps its meaning.
     This replaces the hint strip and the Releases freshness text (tooltip content moves into the popover).
   - Overflow: Copy pull sheet, Show hidden releases (switch row), Open Acquisition settings, Open Connections, Keyboard shortcuts.
   - Find filters the active tab (Releases tiles, Pull list rows, Queue issues). On This week, typing switches to Releases with the query.
   - Below 1000 px: Find shrinks to an icon, then the chip shows only its dot (Q16).
2. **This week (Q4):** a theme-driven stage (surface plus accent wash, like the Reading Lists and Home stages; Q15 assumed the Library stage stays dark, which is wrong: it follows the theme): date headline, "New comic day", issue count and cost, followed-series count,
   Copy pull sheet, Open in Releases; a Mon–Sun strip (today highlighted, per-day pull counts); the pull list as one rail with edge fade.
   Empty variants inside the stage: following nothing; quiet week (with the next announced issue). Below: New #1s rail, then two cards:
   Order by (rows with cover, FOC chip; "Order today" gold) and In your library (rows with Read).
   No release source: the Connect Metron setup card plus a dimmed preview rail.
3. **Tiles (Q3):** cover 120×180, status tag (Wanted / Following / In your library / Hidden), #1 tag, Metron tag. Request/Follow/Restore and ⋯ appear over the
   cover on hover or keyboard focus, never in a permanent button row. Title and publisher below. Hover lift on the artwork only.
4. **Releases (Q5):** one toolbar row (previous, date button with caption, next, Today, count, updated text, refresh, Filters) and a chip row (All, New #1s,
   Ongoing, Limited, One-shot, Collected, Other with counts; Other hidden when 0). Filters menu: publisher list with counts, Followed only and Show hidden
   as switch rows; it applies as clicked and stays open. Day sections with a header, "New comic day" badge on Wednesday, counts. Calendar popup restyled
   (week highlighted, Wednesday column accent, legend, Jump to today).
5. **Pull list (Q7):** segmented All / Following / Tracked only / Paused with counts and Track a series on the right. Sections stay when All is chosen.
   Rows: cover, name, tags (Paused, Stops after #N, Stopped at #N, Series ended, Metron), line with publisher, year, next issue or "Nothing announced",
   wanted count, "pauses when it ends". Follow is visible on tracked-only rows; Open on hover; ⋯ opens the rules menu. Track a series is a popover with a
   source segment (Metron / ComicVine), search, result rows with covers and Track / Tracked.
6. **Queue (Q6, Q11, Q12):** Catalog downloads is one collapsible card (collapsed by default, opens itself on a failure) with its rows; a slim Now downloading strip
   above the chips when something is downloading; chips (All, Wanted, Upcoming, Has candidates, Downloading, Failed, In your library, Ignored, Needs details)
   with counts, Failed counts in gold, Needs details hidden at 0; Sort is a menu button (Attention, A–Z, Recently added, Most likely to read). Groups are bordered
   cards; each issue row shows one primary action (Retry, Cancel, Read, Want again, or the candidates toggle) plus ⋯ holding I have this, Stop wanting, and the rest.
   Group ⋯ holds Expand/Collapse, I have all, Stop wanting all. Candidate rows: Grab, Copy link, Reject (icon). Needs details is its own filter with Retry all / Dismiss all.
   Without a download service: Has candidates, Downloading, Failed chips and Grab/candidates/progress are hidden (unchanged rule).
7. **Menus and dialogs:** every menu uses the dropdown family (`menuRow`, `menuHeader`, `menuCheck`, `menuIcon`, `menuDivider`, `menuCount`) through the shared
   `ContextMenuHost`; Wanted's provider implements `IContextMenuHeadingProvider` (cover, title, subtitle). Tile menu: Request this issue, Follow this series,
   Hide / Restore (Q14: no extra items). Series menu: Following (check), Pause / Resume, Stop after issue…, Pause when it ends (check), Open series, Stop tracking.
   Issue menu and group menu as in the Queue item above. Stop after becomes a `DialogCard` (Small): series summary, stepper, hint, Clear the rule. Untrack and bulk
   confirms show the cover and the counts. Empty states use `controls:EmptyState` with cover art.
8. **Keyboard (Q10):** new Wanted actions through `IInputService`: `FocusSearch` (shared, `/` and Ctrl+F), `TabNext`/`TabPrevious` (existing), `[` and `]` as default
   bindings for them on this scope, Request (R), Follow (F), Hide (H) acting on the focused or hovered tile, Enter opens the focused row's menu. All remappable.

## Differences from the mock

- Layout is full width with the 24 px gutter, not capped at 1100 px.
- The mock's tile-menu extras (Open in the calendar, Copy title) are dropped (Q14).
- Candidate Reject is an icon button with a tooltip and accessible name.
- The mock's "Keys" footer button and state switcher are mock-only. The shortcuts dialog is the app's existing sheet.
- Mock toasts sit top-right; the app keeps its own toast and Activity Center mechanism.
- Hover-only actions need the tile to be focusable only as one control; the three actions are inside it and reachable by Tab.
- Mock data (prices, order-by dates, cost) is illustrative; the app keeps its own sources and shows cost only when prices exist.

- Shelves wrap (existing WrapPanel) instead of one scrolling rail with edge fades.
- Find shrinks to 120 px below 1000 px; the status chip drops its text and keeps the dot.
- Stop after is an in-screen DialogCard with a stepper. Untrack and bulk confirms keep the shared destructive confirm dialog (no cover).
- Candidate Reject is an icon button.

## Not in this change

- Request-preview dialog from the 2026-12-02 spec (never built; its own task, Q13).
- Creator/character follows, any new data, any migration. No view-model behaviour changes beyond Find, the Paused segment, Catalog card state and the new actions.

## Testing

View-model tests for Find filtering, segment filtering, the chip state, new input actions. Headless view tests for tab content, hover/focus actions and keyboard reach
(`RealWindowKeyboardTests` for the real window). XAML lint set. Renders at 1366×768 in default and Daylight for each tab and state, plus each menu and dialog.
