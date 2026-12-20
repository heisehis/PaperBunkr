# Library browsing

## Sub-features

Series grid and view modes, search, sort and group, filters, preview panel, saved list layouts.

## How to get to it (user POV)

Library button on the left rail (`LibraryRailButton`).

## Driving it with the harness

- Headless: `vm.GoLibraryCommand.Execute(null)`, then `vm.Library.LoadFromDatabase()`.
- Classes: `LibraryScreenViewTests`, `LibraryLensTests`, `LibraryOpenKeysTests`, `LibraryListLayoutTests`.
- Isolated launch: expect Verify Alpha, Beta and Gamma with coloured covers. Change sort or view, close, reopen with `-Run`, and the choice persists.

## Gotchas

- Rows are virtualized: only on-screen tiles exist in the visual tree.
- Arrow keys on virtualized lists only misbehave in the real `MainWindow`.
