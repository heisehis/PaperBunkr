# Comic reader redesign "Longbox"

## Background

The Library, Detail, Events, Smart Lists, Insights and character screens are moving to the "Longbox" look. The comic reader is next.
An audit of the current reader scored it 4.5/10: features are deep, but controls sit in five floating groups plus a drawer and an
info panel that both cover the page, settings are split between drawer, command palette and Preferences, page dots show nothing until
hovered one at a time, and finishing an issue gets a small card.

Design reference, an interactive mock the user approved on 2026-12-11: https://claude.ai/artifact/GXPgw66VENP9LKsaMykoQu.
Where the mock and this document differ, this document wins. The checklist is `2026-12-11-reader-longbox-parity.md`.

## Decisions (user, 2026-12-11)

1. The EPUB/PDF book reader is out of scope and gets its own session.
2. One right-hand panel (View, Image, Notes, Info) replaces the Reader Tools drawer and the Info panel. It pushes the page.
3. Page ticks that fan out real pages replace the page dots. The thumbnail rail stays as a pin option; an All pages view is added.
4. The toolbar overlaps the page and auto-hides. A 3 px gold progress line stays while it is hidden.
5. Additions kept: zoom mini-map, hold to compare, stars on the end screen, shortcut list, keys B / T / S, background, margin and
   frame inside the reader. Those three last for the visit unless saved to a profile.
6. The compare screen is restyled too.

No CE equivalent exists for the new pieces; existing CE-parity behaviour (page types, spread position, rotation, bookmarks) is unchanged.

## Layout

- Top bar: back button, series eyebrow and issue title (display font); reading-order strip with a preview of the next issue; clock and
  battery; one button group (bookmark, info, all pages, settings, search, more, fullscreen). A gradient, not boxes.
- Dock: mode / fit (auto-scroll in strips) / zoom pills; the scrubber; previous issue, turn left, counter (click: go to page), turn
  right, next issue. Right-to-left reading mirrors the ticks and the fan.
- Side panel, 356 px. The page, top bar and dock shrink to make room. Pills lose their labels and the clock hides.
- Thumbnail rail, 112 px, left, off unless pinned.
- Overlays: command palette (grouped, page preview), report picker (page preview), All pages (filters: all, bookmarked, notes and
  clips, ads and deleted), shortcut list, finish stage, chapter and loading cards with covers.
- Page menu: a quick row (bookmark, copy, pin, clip) above the existing entries. Thumbnail menu: page preview header.

## Behaviour changes

- `S` opens settings in paged modes; in continuous modes it stays auto-scroll. `B` toggles the bookmark, `T` opens All pages, `?`
  lists shortcuts. All are `IInputService` actions and remappable.
- Escape closes the open panel before leaving anything else.
- Toolbar hover zones become two: top strip and bottom strip. "Ambient" chrome reveal still reveals both on any movement.
- Visit overrides (background, margin, frame, keep toolbar) are cleared when the reader is left, and are captured by "save as
  profile". `ReaderProfileState` gains an optional page frame style (JSON, no migration).

## Code shape

Reader-only files, so other sessions' shared work is not touched:

- `Views/Reader/ReaderTopBar`, `ReaderDock`, `ReaderScrubber`, `ReaderSidePanel`, `ReaderAllPages`, `ReaderFinishStage`.
- `Styles/ReaderLongbox.axaml`, included from `ReaderScreen` only.
- `ViewModels/ReaderScreenViewModel.Longbox.cs`.

Small additive edits to shared files: input action ids, one Escape branch and one delegate in `MainViewModel`, quick-row support in
`ContextMenuHost`.

## Testing

View model tests for the new state, headless view tests for panel, scrubber, All pages and keys, the XAML lint set, and renders at
1366×768 in the default and Daylight themes.

## As built

- Escape is handled by `ReaderScreenViewModel.TryCloseOverlay` (clip, palette, report, All pages, shortcuts, panel).
- The page menu's quick row shows for a right click only; the menu key lists the same entries as ordinary rows.
- All pages and the thumbnail rail have pictures for the first 200 pages, as the rail did before; later pages show their number.
- The page canvas and backdrop are drawn by the compositor, so headless renders show the chrome and not the page.
- On a new database the page background is the existing default (WhiteSmoke). It is unchanged.
