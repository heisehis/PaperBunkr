# Books Longbox redesign

The approved interactive reference is https://claude.ai/artifact/LoiNAyZuYmHcTcFSH5V8pZ. Its local source lives in the shared session notes under `books-mock-src`. Match its screens, menus, interactions, animation and states one-to-one, using real library data. The parity checklist tracks implementation and verification; mock sample data and demonstration controls are not product features.

## Approved decisions

The Books screen has a visible shelf row and a View menu containing grouping, sorting, cover and bookshelf views, saved views and list layouts. The Books-facing name for workspaces is Saved views. A details panel is available with Ctrl+B. The book and series detail pages use the mock's presentation, including five status buttons, reading history chart and three-tab editor.

The EPUB reader reserves top and bottom strips even when controls hide. Contents, Notes, Search and Text settings share a right-hand panel; previous and next chapter actions, copying selected text, and a finished-book screen with rating and next book are included. Existing reading, annotation, accessibility and speech behavior must remain available.

The PDF reader remains a separate reader and gains comic-reader-style page navigation, a page strip, All pages and zoom. Preserve capture and existing PDF reader features.

## Constraints

The native EPUB WebView occupies its own native airspace. Do not place ordinary Avalonia overlays over it: reserve non-overlapping space for chrome and the panel or use the existing owned-window mechanism where appropriate. Verify selection, popups, focus, resize and dismissal in a real window. Respect reduced motion, theme tokens, accessibility and the app input service. Design at 1366×768 and adapt without clipping. Do not add navigation rail items.

Home, Preferences and shared dialogs retain their existing owners. All Books-specific dialogs and menus reached from these screens are included. Existing ComicRack parity behavior is preserved; the book-specific additions are deliberate departures. Audit the CE source for any changed behavior before implementing it.
