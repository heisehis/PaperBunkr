# Comic reader

## Sub-features

Page turning, reading direction, zoom and pan, continuous scroll, chrome, settings sheet, saved progress.

## How to get to it (user POV)

Open an issue from the Library or a series page.

## Driving it with the harness

- Classes: `ReaderScreenKeyTests`, `ReaderScreenViewModelTests`, `ReaderInputTests`; `ReaderScreenTestHost` hosts the screen with pages.
- Prove progress by reading the issue's row after closing the reader.
- Isolated launch: every seeded issue has three pages, marked with one, two and three white bars.

## Gotchas

- Headless cannot show page rendering on the GPU or transition smoothness. Those need level 2.
- Seeded pages are tiny. Do not judge decode performance from them.
