# Insights redesign "Longbox"

## Background

Fourth Longbox screen after Library, Events and the detail pages. An audit scored the current Insights screen 5/10: three rows of chrome before
content, Trends as equal-weight boxes, six stat cards squeezed at 1366 px, three unrelated chart styles, a heatmap with no labels or hover, local
text styles, a Today banner that repeats the Library stage, and a Recap visible only 29–31 December.

Design reference, approved on 2026-12-11 with all six recommendations: https://claude.ai/artifact/MFFSeAdmasXod7ziA21ayu.
Mock source: `side-session-notes/.../insights-mock-src/`. Where the mock and this document differ, this document wins.
Brand tokens, fonts, scroll bars and the command box are the Library spec's (`2026-12-10-library-longbox-redesign-design.md`).

## Decisions

| # | Decision |
|---|---|
| Q1 | Today's hero is the **shelf of days**. Continue reading becomes the card below it. |
| Q2 | Clicking a day opens a **day drawer** listing what was read that day, with previous/next day. |
| Q3 | Collection health offers **Want** for the missing issues. Only a series already tracked in Wanted can request them directly, with following unchanged; any other series gets **Track…**, which opens its Missing issues tab where the provider match is chosen. Nothing is matched silently. |
| Q4 | Recap gets **Play my year**, a full-screen step-through. |
| Q5 | Recap is visible for **all of December**, labelled "so far". |
| Q6 | Activity / Composition / Top lists is a switch in the header; the range switch shows only on Activity. |

## Layout

One header row: title, tabs (Today · Trends · History · Recap), the tab's own controls, command box (Ctrl+K), keyboard help.

- **Today:** stage (month-to-date pages, change against the same days last month, today's total, day streak, finished and pages a day for the
  shown span, hero goal; one spine per day, 60 / 120 / 365, orange = finished something, gold = read) · Continue card with other in-progress
  series · Goals card (all active goals, delete, past goals, renew, add) · Almost done, Dive in, Because you finished, Drop-off watch as cover
  shelves · Collection health as slot strips · plugin widgets.
- **Trends · Activity:** one band of six figures · year heatmap with month and day labels, legend, hover, click for the drawer · rhythm with
  session lengths · pace · backlog burn-down · library growth · six records with covers · "How these are counted".
- **Trends · Composition:** reading state, media type, score distribution, content rating, publication year, where you stop, storage.
- **Trends · Top lists:** genres, tags, publishers (with marks), authors, artists, You love these, You vs community.
- **History:** search, type switch and clear in the header · day headers with a series count · timeline rows with a menu button · milestones in a
  right-hand column (below the list under 1000 px) · removing or clearing offers Undo.
- **Recap:** nine tiles, a live preview of the poster, export, Play my year.

## Charts

Own Avalonia controls (bar, line, scatter, heatmap, shelf) replace ScottPlot on this screen, so every chart shares tokens, mark shapes, hover and
reduced-motion behaviour. Series colours are theme tokens; the categorical set was checked with the dataviz validator and no violet is used.
Every mark with a value has a tooltip.

## Input

New actions through `IInputService`, remappable: tabs 1–4, previous/next Trends section `[` `]`, add goal `G`, search history `/`, remove the
focused history row `Del`. Arrow keys walk the shelf of days and the History list as control behaviour.

## Not changing

Reading data, goal rules, milestone rules, Recap figures, poster export size, plugin widgets, the Library filters the bars open.
No database migration.

## Testing

Resolver tests for the daily series and day detail, view-model tests for headline figures, drawer, Want/Track, undo and December visibility,
headless view tests for each tab filled and empty and for keyboard reach, the XAML lint set, and renders at 1366×768 in default and Daylight.
