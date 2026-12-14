# Home "Longbox" parity checklist

Mock: https://claude.ai/artifact/LVEupXFfrGg8YRxCwteaNH (version of 2026-12-12). Mock source:
`side-session-notes/local_8946adcf-.../home-mock-src/page.src.html`. Where the mock and this list differ, this list wins.
The mock's own "Mock controls" box is a review aid and is not part of the app.

Status key: **To build** = nothing written yet. Every row must be verified (test, render or keyboard drive) before the screen is handed over;
the **Verified** column is filled in during the build.

## Part A: every element of the mock, one for one

### Header (one 60 px row)

| ID | Mock element | In the app | Verified |
|---|---|---|---|
| H1 | Bold display greeting "Good evening" (Anton 34) | `HomeScreenViewModel.Greeting` (DayPhase), as today; "Spooky evening" in a season, "Welcome" on an empty library | |
| H2 | Sub line "21 new since Monday, 4 out this week" | New counts: issues and books added since Monday, pull-list releases this week. "A quiet week" when both are 0. "Add some books to get started" when empty | |
| H3 | Seasonal icon beside the greeting | Existing `SeasonIcon` / `SeasonLabel` tooltip, only while Seasonal flourish is on | |
| H4 | Refresh icon button, tooltip "Refresh library (F5)" | `RefreshCommand`, `iconButton`, accessible name "Refresh library" | |
| H5 | Customise button | Opens the Customise panel (P1 to P12) | |
| H6 | Search bubble with placeholder "Search for a comic series..." and a Search button; Enter submits; empty submit says "Type a series name first" | `SearchQuery` / `SearchCommand` (Library search), as today; id `HomeSearchBox` kept | |
| H7 | Ctrl+F focuses the search bubble; typing letters in it never fires a Home shortcut | `InputActionIds.FocusSearch` through `ScreenInput`; Home shortcuts ignore a focused text box | |
| H8 | "?" button opens the shortcut list | Help dialog (DialogCard), the Home actions listed in K1 | |
| H9 | Ctrl+K command box: groups Series and Commands, arrow keys, Enter, Esc, "no match" line | Reuse the shared command box; if it is Library-only, extract it first. Commands: Customise Home, Add folder, Open Library, Refresh Home | |
| H10 | Header sheds width: sub line hides below 1250 px, search narrows | Per the design language "Narrow windows" rule | |

### Today's picks (the stage)

| ID | Mock element | In the app | Verified |
|---|---|---|---|
| S1 | Stage card tinted by the open pick's cover colour, dot texture | `SpotlightAccentSampler` colour (existing), token fallbacks for light themes | |
| S2 | Title "Today's picks" and sub line "7 books set aside · Friday 11 December" | New (see rename table R1) | |
| S3 | Previous / next arrow buttons | Existing `PreviousSpotlight` / `NextSpotlight` commands, `iconButton sm` | |
| S4 | Longbox: back wall, front lip with "PAPERBUNKR", position "1 / 7", handhold slot | New `LongboxPanel` control; lip colours are tokens, the wordmark is the logo font | |
| S5 | Comics stand in a row; the open one rises 50 px, shows its full cover and its issue number chip | Same | |
| S6 | Closed comics show a vertical spine label "Series #n" over cropped cover art, NEW badge on new arrivals, never raw cut-off cover text | Same; label trims with ellipsis | |
| S7 | Hover on a closed comic: brightens and lifts 18 px, real cover art | Lift on the artwork layer, not the hit-tested button | |
| S8 | Divider tabs above each group (Next up, Just in, Try, Wildcard); clicking a tab opens the first pick of that group | Tabs follow the groups present, so an empty group has no tab | |
| S9 | Open pick: reason chip (icon + text), series name, Anton title, meta line, three-line synopsis | `SpotlightIssueSample` plus a new `Reason` | |
| S10 | Buttons Read now (Enter), Details (D), Not today (S), ⋯ | Read opens the reader, Details opens the series page, Not today = S12, ⋯ = menu M1 | |
| S11 | "After this" strip: label, up to two cover thumbnails (click opens that issue's series), trailing note such as "1 more, then the run is done" | New resolver: next issues of the series, or the issues that arrived, or the finished series that led to a recommendation | |
| S12 | Not today: the comic drops out, a spare slides in, toast "X put back until tomorrow" with Undo; once no spare is left the box simply shortens | Skips are remembered until midnight in a small json file next to the database (no migration); Undo restores | |
| S13 | Finished box: "Those were today's picks", Pack another, Browse the Library | Pack another draws a fresh set for the rest of the day | |
| S14 | Empty library: "The box is empty", Add folder, Import files | Buttons call the same actions as the Library's Add menu | |
| S15 | Click a closed comic opens it; click the open one reads it | Existing `ActivateSpotlightPanel` behaviour | |
| S16 | Keyboard: Left / Right flip (roving tab stop), Enter reads, D details, S not today | `ScreenInput` actions on `InputScope.Home`, remappable | |
| S17 | Motion: comics drop into the box on first show, spring when one is chosen, tab positions glide | Motion roles per the design language; Reduced fades only | |
| S18 | Picks are the same all day, no auto-rotation | Seed = local date; replaces the 7-second timer (R1, Q3) | |
| S19 | Pick order and sources: Next up (top three of `UpNextResolver`), Just in (new arrivals, two), Try (one recommendation), Wildcard (one weighted unread) | New `TodaysPicksResolver` reusing `UpNextResolver`, `RecommendationResolver` and the weighting in `GetSpotlightPicks`; one pick per series | |
| S20 | Reason texts: "Almost done: 2 issues left", "Next in your list", "Stalled 46 days", "Arrived today", "Because you finished X", "Unread, your usual genres" | `UpNextReason.ReasonText` plus the new strings | |

### Sections

| ID | Mock element | In the app | Verified |
|---|---|---|---|
| A1 | **Just arrived**: header, sub line "19 comics and 2 books in the last 14 days", Open Library link | Merge of Recently added and New books (R3) | |
| A2 | Day groups with kraft day tabs (Today, Yesterday, weekday and date) | New grouping by `AddedTime` local date | |
| A3 | Tiles: NEW ribbon, "+3" count badge for several issues at once, book glyph, caption with series and "#1 to #3" | `PosterTile` (extended with the count badge and day grouping) | |
| A4 | Tile hover: lifts, shows Read and ⋯ over the real cover | `PosterTile` hover actions | |
| A5 | Right-edge fade and wheel-to-sideways on every shelf | Shared shelf behaviour, applied to all shelves | |
| A6 | Empty: "Nothing added yet." | Existing text | |
| B1 | **Pull list this week**: header, date range, Open Wanted link | See R2 (rename) | |
| B2 | Rows: cover thumbnail that magnifies on hover, "Series #n", "Wed 9 Dec · Publisher", state chip In library / Wanted / Not requested / Out Wed | `WeeklyDigest.PullList` with `IsFollowed`, `IsRequested`, library match | |
| B3 | Footer "4 books on your pull list", "about $17.96" | `WeeklyDigest.Cost`, hidden when no prices | |
| B4 | Row menu: Open in Wanted, Open series | Menu M5 | |
| B5 | Empty states: pull list not set up (button "Set up a pull list"); nothing ships this week with the next release date | New texts | |
| C1 | **Because you read**: header, segmented seed switcher (up to three), seed cover with ring and "you read", arrow, recommendation tiles with "N issues" | Replaces the stacked rows (R4) | |
| C2 | Dismiss: hover X on a tile and menu "Not interested"; toast with Undo | Existing `NotInterestedCommand` and `DismissedRecommendations` | |
| C3 | Empty text "No recommendations yet. Link related series on a series page to see them here." | Existing text | |
| D1 | **Collections**: header and View Library link | Existing | |
| D2 | Hero card: three covers that fan apart on hover, "Pick up where you left off", name, "Next: ...", Continue and Open buttons | Existing `CollectionHeroCard`, restyled | |
| D3 | Shelf of collections: stack of three covers, progress ring, "18 items · 62%" | Existing `HomeCollectionCard` with `ShowCollectionProgress` respected | |
| D4 | Hidden when there are no collections | Existing | |
| E1 | **Reading list**: header and All reading lists link | Existing | |
| E2 | Card: cover, name, synopsis, tags, spine strip (read, next, unread), "Continue the list" | `ReadingListSpotlightSample` plus read count and next position | |
| E3 | Empty text "No reading lists with anything left to read" | Existing | |
| F1 | **Book shelf**: header, Open Books link, tiles with book glyph, progress bar, "Resume" / "Open" | Merge of Next in your books and New books (R3) | |
| G1 | **Continue reading** (optional): tiles with progress bar, "#5 · 6 min left", Resume; empty "Nothing in progress yet" | Existing section, `TimeLeftFormatter` | |
| G2 | **Up next list** (optional): ranked rows with cover, reason, time left | Existing section | |
| G3 | **Needs attention** (optional): banner with cover, headline, reason, action "Resume #6", All in Insights link | Existing section | |
| G4 | Which of G1 to G3 are on by default | Decision Q4 | |
| X1 | All sections hidden: "All Home sections are hidden." with "Choose what to show" | Existing `AllSectionsHidden`; button opens Customise | |
| X2 | Loading skeleton | Shown while `LoadFromDatabaseAsync` runs | |
| X3 | Sections rise in with a short stagger | `ScrollReveal` / entrance animation, as today | |

### Customise panel

| ID | Mock element | In the app | Verified |
|---|---|---|---|
| P1 | Panel from the Customise button, closes with Esc or the ✕, focus returns to the button | `OverlayShell` / `Reveal` with `ReturnFocusTo` | |
| P2 | Title and hint "Drag to reorder. The map updates as you go." | | |
| P3 | Live page map: a block per visible section, sized by height, "first screen ends" marker | New `HomeMapView` | |
| P4 | Hovering a row highlights its block | | |
| P5 | One row per section: grip, name, one-line description, up and down buttons (disabled at the ends), switch | `HomePreferencesViewModel.Sections`, `HomeSectionRow` | |
| P6 | Drag to reorder, drop target outlined | Existing `HomeSectionRowDrag` | |
| P7 | Seasonal flourish switch | `HomeSeasonalFlourish` | |
| P8 | "Hidden recommendations (2)" expands the list with Show again, or "Nothing hidden" | `HiddenRecommendations`, `UnhideCommand` | |
| P9 | Reset to default | `ResetLayoutCommand` | |
| P10 | Changes apply to Home at once and persist | `HomeLayout` settings, as today | |
| P11 | C opens the panel | `InputActionIds` entry | |
| P12 | Preferences > Appearance > Home keeps the same list (Q8) | Same view model | |

### Menus, toasts, keys

| ID | Mock element | In the app | Verified |
|---|---|---|---|
| M1 | Pick menu: Read now, Open details, Show in Library, Not today, Not interested in this series | Shared MenuFlyout mechanism, header with mini cover, name and kind | |
| M2 | Tile menu (arrived, continue): Read, Open series, Show in Library | | |
| M3 | Recommendation menu: Open series, Show in Library, Not interested | | |
| M4 | Collection menu: Continue, Open in Library | | |
| M5 | Release menu: Open in Wanted, Open series | | |
| M6 | Book menu: Read, Open book, Open Books | | |
| M7 | Menus open from right-click, the ⋯ button and Shift+F10; arrows, Esc | | |
| T1 | Toasts: skip (Undo), hidden recommendation (Undo), refresh | Activity Center / toast host | |
| K1 | Shortcut list: search Ctrl+F, previous/next pick Ctrl+PageUp/PageDown, read Enter, not today S, Customise C, menu Shift+F10, sections Up/Down, refresh F5, help ?, command box Ctrl+K | All through `IInputService`, remappable | |
| V1 | Looks right in the default dark theme, Daylight (light) and any skin, on tokens only, at 1366×768 | Render checks | |
| V2 | Reduced motion: no drops or lifts, fades only | | |

## Part B: everything Home does today, and where it goes

Nothing below is dropped without being named here.

| Today | Result |
|---|---|
| Masthead cover-wall backdrop (`MastheadBackdrop`, `CoverWallRenderer`) | **Removed.** The stage carries the cover tint. User kept only the bold greeting and the search bubble (2026-12-12). `CoverWallRenderer` and its tests are deleted if nothing else uses them |
| "PAPERBUNKR" wordmark in the masthead | **Removed.** Rail logo, title bar and the longbox lip carry the name |
| Light-theme sky (`SkyTop/Bottom`, night text) | **Removed** with the masthead; the `PbSky*` tokens stay in the themes |
| Subtitle "Search for a specific series, or discover something new below." | Replaced by the counts line (H2) |
| Greeting by time of day, phase timer | Kept (H1) |
| Seasonal flourish tint and icon | Kept (H3, P7) |
| Search box and button, Ctrl+F | Kept (H6, H7) |
| "Refresh library" text link, F5 | Kept as an icon button with the same name and tooltip (H4) |
| Spotlight accordion (`AccordionPanel`, `SpotlightHoverPause`, 7-second rotation, hover and focus pause) | **Replaced** by the longbox (S4 to S18). Rotation and its pause logic are removed with it (Q3). `AccordionPanel` is deleted if nothing else uses it |
| Spotlight previous/next, Ctrl+Tab bindings | Kept (S3, S16) |
| Spotlight "Read now", click-to-open behaviour, accent tint | Kept (S10, S15, S1) |
| Needs attention | Kept, optional (G3) |
| Continue reading | Kept, optional (G1); the Library stage already resumes reading |
| Up next list | Kept, optional (G2); its top three also feed the box |
| Pull list this week | Kept (B1 to B5), see R2 |
| Recently added, Recently added books | Merged into Just arrived (A1) and Book shelf (F1), see R3 |
| Next in your books | Kept inside Book shelf (F1) |
| Collections hero and shelf | Kept (D1 to D4) |
| Because you read, stacked rows for three seeds | Becomes a switcher (C1), see R4 |
| Not interested X, context menu, Undo | Kept and extended (C2, M1 to M6) |
| Reading list spotlight | Kept (E1 to E3) |
| Section order, hide, reset in Preferences, deep link `appearance.home` | Kept (P12) |
| Empty-section texts | Kept (A6, C3, E3, G1) |
| "All Home sections are hidden" | Kept (X1) |
| Theme layouts for the Arcade and Newsprint skins (`HomeLayoutContract`: Masthead, Search, Greeting, Sections, Section) | Kept working: Masthead = header, Search = search bubble, Greeting = greeting, Sections and Section as today. The Newsprint "Reading" tab names `continueReading` and `upNext`, so it is updated if G4 turns them off |
| Keyboard focus reclaim, directional move, focus pause | Adapted to the longbox's roving tab stop |
| Automation ids (`HomeSearchBox`, `HomeSpotlightCard`, `HomeNeedsAttentionCard`, ...) | Kept where the element survives; tests updated |
| `HomeAtmosphereTests`, `CoverWallRendererTests` | Deleted with what they test; replaced by the new view tests |

## Renames and merges (each needs its own yes or no)

| # | Change | Recommendation |
|---|---|---|
| R1 | "Spotlight" becomes "Today's picks", and the accordion is replaced by the longbox | Yes |
| R2 | "Pull list this week" becomes "On sale this week" | **Decided 2026-12-12: keep "Pull list this week".** The mock uses that name |
| R3 | Recently added + Recently added books become "Just arrived"; Next in your books + New books become "Book shelf" | Yes |
| R4 | Because you read: stacked rows become a seed switcher | Yes |

## Open decisions this list depends on

Q1 longbox replaces the accordion (R1) · Q3 no rotation, same picks all day · Q4 which optional sections start on · Q6 Home keeps
Because you read although Insights has a similar shelf · Q8 Customise on Home and the list in Preferences.

## Needs checking at build time

- Whether the Library's command box can be hosted on Home as is (H9).
- Whether `AccordionPanel`, `CoverWallRenderer` and `HomeAtmosphere` have other users before deleting them.
- Skips until tomorrow (S12) are stored in a json file, not the database, so no migration is needed.

## Verification status (2026-12-13, headless, no cover art, never seen on the user's screen)

Evidence: `HomeLongboxTests`, `HomeScreenViewModelTests`, `HomeScreenPitchViewModelTests`, `HomePitchHelpersTests`, `ThemeLayoutHostTests`, the XAML and hard-coded
colour lint, `TodaysPicksResolverTests` and `RecentArrivalsResolverTests` (Data), and renders in `TestResults/verify/home/` (default, Daylight, Customise,
full page with every section).

**Verified by a test or a render:** H1, H2, H3 (view model), H5, H6 (render and search tests), S2 to S6, S8 (render and select command), S9, S10 (render;
Read and Not today by command), S12, S13, S15, S16 (Right and S by key), S18, S19, S20 (reasons), A1, A2, A6, B1 to B3 (render of a Following row, set-up and quiet
cards by test), B5, C1, C2, D1 to D4 (render), E1 to E3 (render), F1 (render), G1 to G3 (render, all sections switched on), P1 to P5, P6 (order moves; drag not
driven), P7 to P10 (view model), M1 to M6 (menu contents by test), T1 (toast on skip and not-interested), V1 (default and Daylight), X1, X2 (the skeleton shows until the first load lands: view model test; not rendered), X3, plus the old-feature rows
in Part B that are covered by the passing Home, skin-layout and lint tests.

**Not verified:** H4 and H7 to H10 on screen (refresh, Ctrl+F, the help dialog, Quick open from Home, header at widths under 1250 px); S1 (cover tint) and S7, S11 with
real art; S14 (empty-library state render); S17 and V2 (motion); A3 to A5 (hover actions, right-edge fade) beyond what the full-page render shows; M7 (opening
the flyout by right-click, the ⋯ button and Shift+F10); P11 and the Customise drag; K1 (the shortcut sheet against the real keymap).

Four `ThemeSkinTests` fail against the default theme colours changed by another session's brand-colour work; they are not caused by Home.
