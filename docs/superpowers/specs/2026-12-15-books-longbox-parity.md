# Books Longbox parity checklist

Reference: https://claude.ai/artifact/LoiNAyZuYmHcTcFSH5V8pZ. Checked items below have implementation and headless evidence. The native EPUB WebView and accessibility checks still need a real interactive review.

- [x] Books screen header, reading tabs, shelf row, stage, cards and Bookshelf layout: rendered at 1366×768 in Default, Daylight and Matrix themes; grid and Bookshelf states covered.
- [x] Narrow Books layout and View menu: rendered at 1000×768; menu fits the viewport and its controls remain visible.
- [x] Cover hover uses the actual cover image only: tilt is gated on a non-null cover image; missing-art cards do not tilt a blank fallback.
- [x] View menu, grouping, sorting, saved views, list layouts, shelf chips and add/context actions: implementation retains existing command paths; focused view-model/context tests pass.
- [x] Details panel and selection/filter/group/sort state: tested with Books view-model coverage and preview render.
- [x] Book and series detail pages, five status actions, tabs, reading chart and navigation: rendered in three themes and covered by detail/tab tests.
- [x] Book editor and match presentation: editor details/series/tags tabs rendered in three themes; the Daylight missing-cover fallback uses the theme surface token for legible text.
- [x] EPUB view-model behavior for chapter navigation, unified Contents/Notes/Search/Text panel, saved position, bookmarks, search, selected-text copy, finish/rating/next-book state and session lifecycle: focused tests pass.
- [x] EPUB Text settings panel at the 356px reader width: inline drawers bind to the right panel bounds instead of the full reader window; regression test asserts panel-root width and wrapped text width/height.
- [x] EPUB toolbar labels and controls use the selected book theme foreground, including Light pages in the dark app skin.
- [x] Grouped Bookshelf view switch: spine entrance fades are disabled so shelves remain visible while switching views; regression test checks realized spine visibility and width.
- [x] PDF page seek, previous/next, zoom, All pages selection and real thumbnail loading, captures and finish state: focused tests pass.
- [x] Debug app build and isolated fake-library launch: app started from a throwaway database at `%TEMP%\paperbunkr-verify\20261215-193347`; user's database was not used.
- [ ] Native EPUB WebView interaction: reserved-airspace resize, text selection, popup layering, focus and dismissal require manual review in the launched window; the headless renderer cannot exercise native WebView input.
- [ ] Full responsive/accessibility review: 640px width, screen reader, DPI/high contrast, keyboard-only traversal of every popup, and reduced-motion behavior remain to be checked interactively.

## Mock gaps closed 2026-12-19

- [x] Header search has a Ctrl K button that opens the command box. It is mouse-only; the Ctrl+K shortcut covers the keyboard.
- [x] Shelf chips show up to three covers and a count.
- [x] Stage is an open book: cover leaf, paper page with the last-read line, ribbon while reading (rendered at 1310 px; the page leaf hides on narrow widths).
- [x] Book page has a fore-edge beside the cover and a page-striped chapter timeline with highlight flags (flags covered by a test with a real EPUB; not seen in a render).
- [x] EPUB strips use icon buttons, a full-width chapter scrubber with a hover preview, and a running head with page label and progress line when controls hide (controls-visible state rendered; hover preview and hidden state not seen).
- [ ] Cover hover swings the cover to show a synopsis page: built, not seen (headless renders have no hover).
- [ ] The highlight popup is still an owned window (the spec allows it); the mock draws it inside the page.
- [x] Focus rings on the status tabs and shelf chips are no longer clipped (8 px clearance). Full Books, PDF, lint and input set: 746/746 passed, Debug, 2026-12-19.

Verification record: focused Books/detail/editor/reader/PDF suite passed 241/241 in Debug. Render captures are under `%TEMP%\paperbunkr-books-longbox-render-final`. The isolated launch log is `%TEMP%\paperbunkr-verify\20261215-193347\data\logs\startup.log`. This is headless plus startup verification; it does not establish native WebView parity or a completed accessibility review.
