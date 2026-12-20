# Quick reader: open a comic without loading the app

Date: 2026-12-20. Status: waiting for review.

## Problem

Paperbunkr is the default handler for comic archives. Double-clicking one runs the whole startup first: integrity check,
migrations, theme, the main view model and window, the splash, and only then the page. `startup.log` shows about 12 s,
and some launches reached 16 s. A file that is not in the library is also imported before it is shown.

A throwaway test (Debug build, warm disk, blank window) opened a window in about 2 s with the theme only and 2.4 s with
all of the app's styles.

## Goal

Double-click a comic and see its page, with no library, migration or splash in the way. The full library app stays one
click away.

Target: page on screen within 3.5 s on a warm launch of the installed app. Measure before and after.

## Scope

In: comic archives (the extensions in `FileAssociationService.ComicAssociationExtensions`, less PDF).

Out: EPUB, FB2, MOBI and PDF, which keep today's path. A separate reader executable. Faster startup of the full app.
Android.

## Decisions

| # | Decision |
|---|---|
| 1 | One program with a reader mode, using the normal app styles |
| 2 | A file not in the library is read, not added. An "Add to library" button adds it (ComicRack CE's default) |
| 3 | A library file still saves progress. Reader mode never creates or migrates the database |
| 4 | Reader mode has page turning, zoom and fit, double page, right to left, and next and previous file |
| 5 | A second launch hands its file to the running app |
| 6 | Comic archives first, books later |
| 7 | One reader screen and view model. Its data access goes behind a "reader store" |
| 8 | A second double-click reuses the open quick reader |
| 9 | A running full app shows the file in its own reader and comes to the front |
| 10 | "Open in library" keeps the window's place and loads the full app without a restart |
| 11 | The last page of files outside the library is remembered in a small recent-files list |
| 12 | Back or Esc closes the program. In full screen, Esc leaves full screen first |
| 13 | A library file's saved page is looked up before the first page shows |

Decision 2 replaces the "always import, then open" rule in
[2026-09-13-open-file-on-launch-design.md](2026-09-13-open-file-on-launch-design.md) for comic archives.

## Design

### Reader store

`ReaderScreenViewModel` and its partial files open the database in about 50 places. Those calls move behind
`IReaderStore`. The views do not touch the database and do not change for this.

The store covers: loading a book and its series, saving position and page count, display settings and reader profiles,
bookmarks, notes, clips, page overrides, the context strip and info panel, and finding the previous and next book.

- **Library store:** today's behaviour, moved without changes.
- **File store:** builds an in-memory book and series from the file, and never opens a database for writing. It reports
  which features it does not support, and the screen hides them and declines their input actions.

Hidden in the file store: bookmarks, notes, clips, profiles, reading lists, the context strip, page types, "use as
cover", the review prompt, "Details" and "Edit properties". Next and previous follow natural file-name order in the
same folder, among supported comic files.

### Recent files

`reader-recent.json` in the app data folder holds, per file: full path, size, last page, reading direction, fit mode,
page layout and time last read. It keeps the newest 100. A missing or unreadable file means an empty list.

### Startup

`Program.Main` handles the registration arguments, graphics setup and the bootstrap sentinel as today. Then:

1. **Running instance.** If one holds the instance lock, send it the arguments and exit.
2. **Mode.** A single comic-archive path means reader mode. Anything else starts the full app as today.
3. **Reader mode.** Apply styles, input service (keymap and gamepad) and theme, then open a small window that hosts
   `ReaderScreen`. No splash, integrity check, migration, plugins, scheduler, update check, freeze watchdog or
   `MainViewModel`.
4. **Library lookup.** Open the database read-only, if it exists. Find the file by path, using the same path matching as
   the rest of the app. Read the saved page, reading direction, and the appearance and reader settings.

| Lookup result | Store |
|---|---|
| File found, and the database's migrations match the app's | Library |
| File found, database older or newer than the app | File, starting at the library's saved page |
| File not found | File |
| No database, or it is locked, corrupt or unreadable | File, with default settings |

No lookup failure stops the comic from opening. Failures go to the log.

### Saving a library file's progress

The library store saves page, open count, last-opened time and reading status as it does now, and records reading
events. Two things the full app does through `MainViewModel` need an answer in the plan:

- **Writing metadata back into the file.** Reader mode does not do it. The plan must confirm that the next full start
  picks the change up, or record it as owed.
- **Tracker sync when a series is finished.** Use `TrackerAutoSyncService` if it can be built without the main view
  model. Otherwise record it for the next full start.

### One instance

A lock and a named pipe, both named from the current user and the database path, so a development build on another
database does not take an installed app's files. This is separate from the installer's `Paperbunkr_App_Running` mutex.

The running instance comes to the front and then:

| It is | It receives | It does |
|---|---|---|
| Quick reader | A comic archive | Opens it in the same window |
| Quick reader | Nothing, a book or `--open` | Becomes the full app, then handles it |
| Full app | A comic archive in the library | Opens it in its reader, as today |
| Full app | A comic archive not in the library | Reads it with the file store, without adding it |
| Full app | Anything else | Handles it as a launch would |

If the pipe does not answer within 2 s, the new process starts normally. Any path where the app restarts itself must
release the lock before launching the new process.

This changes one existing behaviour: launching Paperbunkr a second time no longer opens a second copy.

### Becoming the full app

"Open in library" (file in the library) or "Add to library" (file outside it) runs the normal startup sequence,
including the integrity check and migrations, with progress shown over the page. The main window then takes the quick
reader's size, position and full-screen state, the quick window closes, and the comic is open on the same page.

"Add to library" imports the file first, carries its page and direction into the new entry, and removes it from the
recent list.

If any step fails, the quick reader stays open and shows the error. Nothing is added.

## Build order

Each stage can ship by itself.

1. **Reader store.** Move database access behind the interface. No visible change.
2. **Reader mode.** File store, recent files, lookup, quick reader window.
3. **One instance.** Lock, pipe and the table above.
4. **Open and add to library.**

## Testing

- The existing reader tests pass unchanged after stage 1.
- File store: opens, turns pages, resumes, and moves between files with no database present.
- Reader mode never creates or migrates a database, including with none, an older one and a locked one.
- Lookup: each row of its table.
- Instance handoff: each row of its table, and the 2 s fallback.
- Reader mode in a real window: keyboard, gamepad, Esc in and out of full screen.
- Timing: log `[t+Nms]` milestones in reader mode and compare a real installed launch with today's.

## Risks

- The reader view model is large. Stage 1 is a wide, mechanical change and should be its own pull request.
- The 3.5 s target rests on a warm Debug test with a blank window. The first launch after a reboot or an update will be
  slower.
- Loading the full app in an already running process is a new path. Services that assume they start before any window
  need checking during stage 4.
