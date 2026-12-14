# Organizer windows (free redesign)

## Background

The user (2026-12-13): the scraper windows stay as the 2026-12-03 redesign built them ("I only wanted you to be sure about it"); the organizer windows may be redesigned freely ("freestyle"). Design reference: `side-session-notes/.../organizer-mock.html` (also published privately). Where the mock and this document differ, this document wins. Nothing is built.

Windows: `ProfileManagerView` (248 lines), `OrganizePreviewDialogView`, `FileConflictDialogView`, `ProfileSelectDialogView`, plus a result view after a Move run. Behaviour, settings and the template syntax stay exactly as they are: folder and file templates use the app's own syntax (`{<series>}{ Vol.<volume>}{ #<number2>}{ (of <count2>)}{ ({<month>, }<year>)}`, braces drop their text when a token inside is empty), modes Move / Copy / Simulate, automatic-collision policy Skip / Rename / Overwrite, exclude-rule groups, month names, Undo last organize (reverses the most recent Move batch), Library Organizer import.

CE parity: no organizer rule changes. Whether `<number2>` and `<count2>` pad to two digits is assumed in the mock; check against `_reference/ComicRackCE` and `FieldResolvers` before relying on the preview wording.

## Design

- **Profile manager (XLarge, three tabs).** Left: profile cards (name, mode chip), New profile, Undo last organize with its note. Right tabs: **Path** (name, base folder, folder template, file template, token buttons, the two Move/Rename toggles on the left; on the right a tall live tree of real library comics, before and after, updating as you type; Refresh), **Behavior** (Mode as three cards with a plain sentence each; collision policy segmented; remove-empty-folders; use for the scheduled task; missing-value rules; month names), **Rules** (exclude-rule group builder, never-organize folders). Import banner for Library Organizer import notes with Import and Dismiss. Footer: Delete (danger, left), Close, Save.
- **Organize preview (Large).** Counts (will move, already in place, cannot be organized); a tree grouped by destination folder with counts, expandable to before and after; the problems group with the reason and a Show in folder action; a Simulate banner when the profile mode is Simulate; Move mode notes that Undo stays available; the primary says what will happen ("Move 118 comics").
- **File conflict (Medium).** Two cards (incoming, already there) with cover, size, page count, modified date and format; a plain hint line (which is larger, which has more pages); do-for-all tick; Skip, Rename, Replace (danger).
- **Profile select (Medium).** Cards with a checkbox, name, mode chip and the path one sample comic would get.
- **Result (Small).** After a Move run: moved / already in place / skipped / failed, empty folders removed, Undo this run and Done.

Differences from today (listed, not hidden): the token insert buttons insert into the last-focused template field (today there are separate "to folder" and "to file" buttons per token); the mock shows token text-per-line and month names collapsed to one line; the preview in the real manager keeps its own sampling rules (a few comics, exclude rules not applied); the result window is new (today the organize flow ends without one in the views I read).

## Files

`Scraper/ProfileManagerView.axaml(.cs)` and its view model (preview rows, tabs), `OrganizePreviewDialogView`, `FileConflictDialogView`, `ProfileSelectDialogView` and their view models (`PlanPreviewRow` grouping, conflict facts: size, pages, date), a new result view, `OrganizeCoordinator.cs` (uncommitted one-line diff by another session: coordinate), `Data/Organizing` untouched except read-only conflict facts.

## Testing

View model tests: template preview via the real evaluator for the sample set, grouped plan tree, conflict hint text (larger / more pages / equal), profile sample path; headless render of each window in default, Daylight and a tier-A theme and Reduced; keyboard reach in the real `MainWindow`; lint set; CE parity check of `number2`/`count2`. The user has never seen the current organizer windows on screen either: ask for screenshots before building.

## Parity checklist (all not built)

| # | Mock element | App implementation | Status |
|---|---|---|---|
| 1 | Profile cards + Undo last organize | `ProfileManagerView` | not built |
| 2 | Path tab with live before/after tree | manager + preview rows | not built |
| 3 | Behavior tab (mode cards, collision, missing values, months) | manager | not built |
| 4 | Rules tab (group builder, never folders) | manager | not built |
| 5 | Import banner | manager | not built |
| 6 | Destination-folder tree preview | `OrganizePreviewDialogView` | not built |
| 7 | Conflict cards with facts and hint | `FileConflictDialogView` | not built |
| 8 | Profile cards with sample path | `ProfileSelectDialogView` | not built |
| 9 | Result + Undo this run | new view | not built |

Not checked in the mock: Newsprint, Matrix and Screentone on every window (looked at: Default profile manager, Newsprint preview, Arcade conflict, Blueprint profile select, Matrix and Screentone result not looked at).
