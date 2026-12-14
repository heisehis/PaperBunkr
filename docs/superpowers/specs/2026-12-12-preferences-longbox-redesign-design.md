# Preferences redesign "Longbox"

## Background

Part of the Longbox rollout ([Library spec](2026-12-10-library-longbox-redesign-design.md)). The user asked for every tab, tile, dialog, editor
and viewer reached from Preferences, and said the first mock only covered one page per section: scraping and Connections were barely touched.
Design reference, the approved interactive mock: https://claude.ai/artifact/Sp6V5LqNZ8RcJXQwo9n1RT (source and inventory in the session notes
folder, `preferences-mock-src/`). Where the mock and this document differ, this document wins. Parity: [2026-12-12-preferences-longbox-parity.md](2026-12-12-preferences-longbox-parity.md).

Audit score before: 6/10. Thirteen flat sections; the Library section is one 2,017-line scroll; three save models; group-level search only; no
previews for tap zones or image adjustment; Connections and Scrape never got the redesign treatment.

## Decisions (user, 2026-12-12)

| # | Decision |
|---|---|
| Q1 | Rail grouped You / Library / Connect / App, reordered; the thirteen sections are not renamed or merged. |
| Q2 | Section tabs move from inside the page into the header with the sliding underline. |
| Q3 | "Needs you" strip under the header: Library Health to review, a connection that is down or expired, a restart needed, an update. Derived; hidden when empty. |
| Q4 | Ctrl+F searches single settings; Ctrl+K also lists settings and actions. |
| Q5 | Library splits into tabs Folders / Health / Scanning / Virtual tags. Migrate from ComicRack CE moves into Folders. |
| Q6 | Acquisition, Organize profiles and Sharing share one sticky save bar ("N unsaved changes, Discard, Save"). Everything else stays instant. |
| Q7 | New previews: tap-zone picture, live image-adjustment preview, a Longbox miniature in the Theme tab. |
| Q8 | Label capitalisation: "Keyboard shortcuts", "Organize & scrape". |
| Q9 | Removed: Sidebar selection, Collection row density. **Correction 2026-12-12:** Confirm missing after N checks is NOT dead (it feeds `LibraryHealthService.ConfirmedMissingThreshold`, used by Remove All Confirmed Missing and the missing-file counts), so it stays. The earlier "dead" finding came from a search that missed the service. Kept as is: Automatically remove confirmed-missing during Scan (only Scan Now on this page honors it; reported, not changed). |
| Q10 | Scrape: "Fields to fill in" and "Which source wins" become one table, one row per field. |
| Q11 | Library Health: Overview, Review and Files tabs become one inbox list with the same content. |
| Q12 | Connections: inline pane becomes a drawer; services grouped by job (look things up, keep progress in sync, find and download). Nothing renamed or removed. |
| Q13 | The scrape dialogs (match, check, complete, queue, header, series panel, profile select, organize preview, file conflict) take the Longbox look; every feature stays. |
| Q14 | Seven dialogs the first pass missed are drawn and built: plugin settings schema, native plugin modal host, What's New, Write-all-metadata, confirm dialogs, theme/look import and export, Sharing add flow, reader profile rename. |

## Shell

- Header row (60 px): "Preferences" in the display face, section tabs with the sliding underline (`TabIndicator`), command box, overflow. Window minimum 1366x768; below 1100 px the rail shows icons only and the command box becomes an icon.
- Rail: four overline-labelled groups, `prefNavItem` rows with icon, a count badge for attention (Library Health pending, Connections needs attention, Plugins restart, About update).
- Needs-you strip: `Border` row of `statusBadge`-coloured chips that jump to the section and tab; collapses with `Reveal`.
- Search: one per-setting index replaces the group-level `PreferenceIndex`. Each row carries a stable anchor; a jump selects the section and tab, scrolls the row into view and pulses it (existing mechanic). Ctrl+F is `InputActionIds.FocusSearch` handled by the screen; Ctrl+K adds a Preferences group to the app command box. New actions go through `InputActions.Core`, not key handlers.
- Setting rows: `SettingsRow` stays the one row control. Cards use `Border.card` with the spine-motif heading. Short sections use two columns, tall ones one. No local restyling of shared families.
- Save bar: a shared control; shows when the screen's pending-change count is above zero; Save and Discard are existing commands.

## Per section

- General, Advanced, About, Automation: restyle only; same rows, same behaviour.
- Appearance: Theme tab gets the live theme-apply preview and the Longbox miniature; Personalize and Customize keep every row, minus Sidebar selection; Covers & Detail minus Collection row density; Home & Interface unchanged. Tab names stay "Covers & Detail" and "Home & Interface".
- Reader: same five tabs. Controls gets the tap-zone picture next to the layout dropdowns; Image gets a live preview beside the sliders.
- Keyboard shortcuts: keeps the master-detail built 2026-10-04; restyled to the shared cards.
- Library: tabs Folders, Health, Scanning, Virtual tags. Health is the inbox: a list of every category with a count on the left, rows and bulk actions on the right, J/K to move, Enter for the primary action, Delete to dismiss. Compare opens as a full-screen viewer with Esc back. Migrate becomes a stepped wizard (same five stages).
- Organize & scrape: tabs Scrape, Filters, Organize. Scrape is a four-step pipeline (Source, Matching, Writing, Automation). The strictness illustration is a visual aid only and does not change the thresholds. Filters: the one-per-line publisher, term, scanner and ignored-word lists become chip inputs that still save the same text; the pair lists stay text. Organize: profile list plus editor, run flow dialogs restyled.
- Connections: hub of the 14 existing providers with status, what each powers, last check and rate-limit meter (only where the app already knows the limit), and a drawer with a stepper per `ConnectionDialogKind`. Test connection stays real only for Prowlarr, qBittorrent and Metron. `connection-status.json` is unchanged.
- Acquisition and Sharing: restyled; the shared save bar replaces the local Save buttons; Sharing keeps Apply changes semantics inside it.
- Plugins: master-detail kept; settings schema and new-plugin dialogs restyled; native modal host keeps its gotchas ([reference_native_plugin_dialog_gotchas]).

## Settings removed

Sidebar selection (`SidebarStyle`, the Personalize preset values for it stay inert) and Collection row density. Database columns are left in place (worktrees share the dev DB; no migration). The two controls, their view-model properties (density only) and their search entries go. `LookPresets` keeps its stored sidebar value so exported looks still import.

## Deviations from earlier decisions

- Replaces the single-pane section pages of the 2026-08-28 rework and the 2026-09-07 tile-hub follow-ups; the hard switch between sections stays.
- The scraper dialogs from 2026-12-03/04 had not been seen on screen; this restyles them without changing their behaviour or the match/score rules.
- CE parity: nothing here changes a CE behaviour; all Library Health, scrape and organize logic is untouched.

## Slices

1. Shell: header tabs, grouped rail, needs-you strip, per-setting search, save bar control, token additions.
2. Restyle the simple sections: General, Advanced, About, Automation, Acquisition, Appearance, Reader (+ previews), removals.
3. Connections hub and drawer.
4. Scrape pipeline, Filters chips, Organize editor, all scrape and organize dialogs.
5. Library: tabs, Folders, Scanning, Virtual tags, Health inbox, Compare, migration wizard.
6. Sharing, Plugins, Keyboard shortcuts restyle; the remaining dialogs.
7. Parity pass: tick every row of the parity file, lint, render in default and Daylight at 1366x768.

## Testing

View-model tests for the search index, the needs-you derivation and the save-bar counts; headless view tests for each section render and keyboard reach (`RealWindowKeyboardTests` for the rail and header tabs); the XAML lint set; a real-window render of every tab at 1366x768 in default and Daylight; Debug builds only with a scratch OutDir while the app is open; never migrate the user's database from a test.

## Risks

- Shared files other sessions are editing: `Styles/Controls.axaml`, `Models/PreferenceIndex.cs`, `Services/Input/*`, `Views/Preferences/AboutSection.axaml` show uncommitted changes from other sessions. Only one session writes them at a time; coordinate before slice 1.
- `PreferencesScreenViewModel.cs` is 4,204 lines; new code goes in partials like the Connections and Appearance ones.

## As built (2026-12-13)

Built: grouped rail with You/Library/Connect/App, header section tabs, needs-you strip, per-setting search (132 row entries) with a pulse on the target row, SettingsGroup cards, Library tabs and the Health inbox, Connections hub with a right-hand drawer, the four-step Scrape pipeline with the merged fields matrix, chip-list editors, live previews (covers, home, reader pages/controls/image/comfort), and the sticky save bar on Acquisition and Organize & scrape.

Verified headless at 1366x768 (default and daylight themes), with the lint tests and PreferenceIndexTests passing. Not seen on screen in the real app.

Deviations: Sharing keeps its own Apply changes button; no stepper or rate meters in the Connections drawer (static limit text instead); the scrape match/check/complete dialogs, Compare and the migration overlay keep their existing look; reader profile cards have no summary chips; the app-wide Ctrl+K settings entries are not added.
