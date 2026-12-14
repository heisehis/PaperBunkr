# Preferences Longbox: parity checklist

Every setting, button and viewer reached from Preferences, and where it lands. Tick a row only when it works in the built app and has been seen in a render or the real window. Rows marked **removed** are decisions the user approved on 2026-12-12; nothing else is dropped.

Generated from the approved mock's inventory (`preferences-mock-src/data.js`), then extended by hand for the panes that hold lists, dialogs and editors.

## Rail group: You

### General

#### Tab: General

**Startup**

- [ ] Reopen the screen I was on last time (switch)

**Reading**

- [ ] Resume issues where you left off (switch)
- [ ] Reading past the last page opens the next issue (switch)
- [ ] Ask me to rate a comic when I finish it (switch)

**Library**

- [ ] Allow importing files by dragging them into the window (switch)

**Window**

- [ ] Minimize to tray (switch)
- [ ] Taskbar badge (switch)
- [ ] Confirm before closing (switch)

### Appearance

#### Tab: Theme

**Theme** (custom pane `themeGallery`)

- [ ] Install a theme (button)
- [ ] Open the themes folder (button)

**Theme options**

- [ ] True black (switch) - Dark themes only
- [ ] Matrix rain (switch) - Matrix theme only

**Auto switch**

- [ ] Auto switch (dropdown)
- [ ] Switch to dark at (number box)
- [ ] Switch to light at (number box)
- [ ] Auto-enable true black at (text box)

#### Tab: Personalize

**Looks** (custom pane `looks`)

- [ ] Export my look (button)
- [ ] Import a look (button)
- [ ] Reset personalization (button)

**Colour and shape**

- [ ] Accent colour (swatches)
- [ ] Corners (slider)
- [ ] Text size (dropdown)
- [ ] Body font (dropdown)
- [ ] Heading font (dropdown)

**Depth and focus**

- [ ] Card depth (dropdown)
- [ ] Sidebar selection (dropdown) **removed**
- [ ] Focus ring (dropdown)
- [ ] Ring strength (dropdown)

**Customize this theme**

- [ ] Apply my changes to (dropdown)
- [ ] Colour overrides (colour rows)
- [ ] Boost contrast (switch)
- [ ] Effect quality (dropdown)
- [ ] Theme layouts (experimental) (switch)
- [ ] Reset layout (button)
- [ ] Export this theme (button)

#### Tab: Covers & Detail

**Cover cosmetics**

- [ ] Binding spine (switch)
- [ ] Read-progress bar (switch)
- [ ] Fade in covers (switch)
- [ ] Cover tooltips (switch)
- [ ] Selection checkbox on tiles (switch)
- [ ] Reading-list cover mosaic (switch)
- [ ] Collection progress ring (switch) - Now on collection chips and Home cards
- [ ] Collection row density (dropdown) **removed**
- [ ] Collection marker shape (dropdown)
- [ ] Splash ambient motion (switch)

**Detail screens**

- [ ] Hero backdrop (switch)
- [ ] Series accent color (switch)

#### Tab: Home & Interface

**Home** (custom pane `homeSections`)

- [ ] Seasonal flourish (switch)
- [ ] Hidden recommendations (chip list)

**Interface**

- [ ] Density (dropdown)
- [ ] Motion (dropdown)
- [ ] Smooth scrolling (switch)
- [ ] Expand nav rail on hover (switch)
- [ ] Open the internal component/style showcase (button)

### Reader

#### Tab: Pages

**Reading direction**

- [ ] Reverse left/right page-turn direction for right-to-left books (switch)

**Layout**

- [ ] Default fit mode (dropdown)
- [ ] Auto-rotate landscape pages by default (switch)
- [ ] Double-page spread (dropdown)
- [ ] Comic page frame (dropdown)

**Turning pages**

- [ ] Page transition (dropdown)
- [ ] Page transition speed (slider)
- [ ] Reset zoom when turning the page (switch)
- [ ] Skip pages tagged Deleted when turning the page (switch)
- [ ] Skip pages tagged Advertisement when turning the page (switch)
- [ ] Pre-open the next issue (switch)

**Books**

- [ ] Words per book page: at least (slider)
- [ ] Words per book page: at most (slider)

#### Tab: Controls

**Tap zones** (custom pane `tapZones`)

- [ ] Paged reading: tap zone layout (dropdown)
- [ ] Paged reading: invert zones (dropdown)
- [ ] Continuous reading: tap zone layout (dropdown)
- [ ] Continuous reading: invert zones (dropdown)
- [ ] Use the tap zones for mouse clicks (switch)

**Mouse & controller**

- [ ] Mouse side buttons turn pages (switch)
- [ ] Use a game controller (switch)
- [ ] Mouse wheel scroll speed (slider)

**Panels & zoom**

- [ ] Start in guided view (switch)
- [ ] Smart double-click zoom (switch)

#### Tab: Image

**Page quality**

- [ ] High quality page display (switch)

**Image adjustment** (custom pane `imageAdjust`)

- [ ] Brightness (slider)
- [ ] Contrast (slider)
- [ ] Saturation (slider)
- [ ] Gamma (slider)
- [ ] Auto levels (switch)
- [ ] Sharpen (slider)

**Auto-crop**

- [ ] Trim scan borders (switch)

**Background & margin**

- [ ] Canvas background (dropdown)
- [ ] Background color (text box)
- [ ] Background texture (swatches)
- [ ] Add a margin around the page (switch)
- [ ] Margin width (slider)

#### Tab: Comfort

**Toolbar**

- [ ] Auto-hide toolbar when idle (switch)
- [ ] Ambient motion (switch)
- [ ] Book look for spreads (switch)
- [ ] Chrome reveal style (dropdown)

**Reading session**

- [ ] Show the reading stats chip (switch)
- [ ] Remind me to rest my eyes (switch)
- [ ] Reminder every (slider)

**Night tint**

- [ ] Warm tint at night (switch)
- [ ] Warm tint starts at (dropdown)
- [ ] Warm tint ends at (dropdown)
- [ ] Warm tint strength (slider)

**Info panel**

- [ ] Show the summary straight away (switch)

#### Tab: Profiles

**Reader profiles** (custom pane `profiles`)

- [ ] Default profile (dropdown)

### Keyboard shortcuts

#### Tab: Shortcuts

- [ ] Custom pane `keys`: see "Custom panes" below.

## Rail group: Library

### Library

#### Tab: Folders

**Comic folders** (custom pane `comicFolders`)


**Book folders** (custom pane `bookFolders`)


**Migrate from ComicRack CE**

- [ ] Import your existing library (button)

#### Tab: Health

**Verification**

- [ ] Confirm missing after this many checks (number box) - kept: it feeds LibraryHealthService.ConfirmedMissingThreshold

**Metadata proposals**

- [ ] Apply proposals automatically (switch)
- [ ] Only when confidence is at least (slider)

#### Tab: Scanning

**Related series**

- [ ] Find related series automatically (switch)

**Scanning**

- [ ] Automatically remove confirmed-missing files during Scan (switch) - Only Scan Now on this page honors it
- [ ] Don’t re-add files that were manually removed (switch)
- [ ] Forget removed files (button)

#### Tab: Virtual tags

- [ ] Custom pane `vtags`: see "Custom panes" below.

### Organize & scrape

#### Tab: Scrape

**Source**

- [ ] Scrape from (dropdown)
- [ ] ComicVine API key (button)

**Matching**

- [ ] Choose the best match automatically (switch)
- [ ] Confirm the issue too (switch)
- [ ] Results considered per comic (number box)
- [ ] Show the series art (switch)
- [ ] Show cover thumbnails (switch)
- [ ] How sure before applying (dropdown)
- [ ] Speed (dropdown)
- [ ] Try ComicVine when Metron finds nothing (switch)
- [ ] Show the changes before applying (switch)
- [ ] Fill blanks from ComicVine (switch)
- [ ] Delay between comics (number box)

**Automation**

- [ ] Scrape all unmatched comics (button)
- [ ] Scrape new comics automatically (switch)
- [ ] Unfinished scrape (button)
- [ ] Waiting for review (button)
- [ ] Undo the last scrape (button)
- [ ] Saved source answers (button)

**Writing**

- [ ] Overwrite existing values (switch)
- [ ] Never blank a field (switch)
- [ ] Resolve imprints to their parent publisher (switch)
- [ ] Fields to fill in (checkbox grid)

**Which source wins**

- [ ] Per-field source (source list)

#### Tab: Filters

**Ignore rules**

- [ ] Ignore volumes before year (number box)
- [ ] Ignore volumes after year (number box)
- [ ] Never ignore at this many issues (number box)
- [ ] Ignored publishers (chip list)
- [ ] Words to leave out of searches (chip list)

**Name mapping**

- [ ] Imprint to parent publisher (text box)
- [ ] Publisher aliases (text box)

**Scanner credits**

- [ ] More scanner names (chip list)
- [ ] More words that are never a scanner (chip list)

#### Tab: Organize

- [ ] Custom pane `organizeProfiles`: see "Custom panes" below.

### Automation

#### Tab: Scheduled tasks

- [ ] Custom pane `tasks`: see "Custom panes" below.

## Rail group: Connect

### Connections

#### Tab: Services

- [ ] Custom pane `connections`: see "Custom panes" below.

### Acquisition

#### Tab: Acquisition

**Automatic search**

- [ ] Look for comics automatically (switch)
- [ ] Prowlarr, qBittorrent and ComicVine (button)

**Searching**

- [ ] Check every (number box)
- [ ] Smallest release (number box)
- [ ] Largest single issue (number box)
- [ ] Prefer CBZ (switch)
- [ ] Preferred release groups (text box)
- [ ] Ignored words (text box)

**Import**

- [ ] Destination library folder (dropdown)
- [ ] Naming template (text box)
- [ ] Preview (preview)
- [ ] Write ComicInfo.xml (switch)
- [ ] Add details to downloads (switch)
- [ ] Remove the download after importing (switch)

**Automatic downloads**

- [ ] Download the best match automatically (switch)
- [ ] Minimum score (number box)

### Sharing

#### Tab: Sharing

- [ ] Custom pane `sharing`: see "Custom panes" below.

### Plugins

#### Tab: Plugins

- [ ] Custom pane `plugins`: see "Custom panes" below.

## Rail group: App

### Advanced

#### Tab: Advanced

**Rendering**

- [ ] Graphics backend (dropdown)
- [ ] Prefer native OpenGL over ANGLE (switch)

**File types** (custom pane `fileTypes`)


**Comic file metadata**

- [ ] Write metadata changes into comic files (switch)
- [ ] Write automatically after every edit (switch)
- [ ] Also write a paperbunkr.json sidecar (switch)
- [ ] Also write a MetronInfo.xml (switch)
- [ ] Write all library metadata to files now (button)

**Import & export**

- [ ] Exported reading lists contain filenames (switch)

**Backup** (custom pane `backup`)


### About

#### Tab: Overview

- [ ] Custom pane `aboutOverview`: see "Custom panes" below.

#### Tab: Changelog

- [ ] Custom pane `changelog`: see "Custom panes" below.

#### Tab: Legal

- [ ] Custom pane `legal`: see "Custom panes" below.


---

168 rows above come from the inventory.

## Custom panes (hand inventory)

### Appearance > Theme gallery

- [ ] Segments All / Dark / Light (and Installed)
- [ ] Install a theme (file picker), open themes folder
- [ ] Install error text and "Notes about the installed theme"
- [ ] Theme tiles with Installed badge and active ring
- [ ] Preview tabs Library / Reader / Bookshelf (Library preview becomes a Longbox miniature)
- [ ] Colour swatches Background, Chrome, Text, Accent, Badge, Success; contrast chips for Text and Accent
- [ ] Variants strip

### Appearance > Personalize

- [ ] Look presets (Calm, Balanced, Bold) and Undo
- [ ] Export my look, Import a look, Reset personalization, file message
- [ ] Accent swatches, custom hex popup (Apply, error), Theme's own, low-contrast warning
- [ ] Corners slider with value and reset
- [ ] Customize group: scope, Reset these, per-colour override rows (value, source, reset), notes, Export this theme, theme file message, Reset layout, layout summary
- [ ] Live PersonalizePreview

### Appearance > Home & Interface

- [ ] Home sections: reorder (drag and up/down), show/hide, Reset to default
- [ ] Hidden recommendations list with Unhide, "Nothing hidden"
- [ ] Density samples, Design Showcase button (debug builds only)

### Reader > Controls

- [ ] Tap zone layouts with the new tap-zone picture
- [ ] Reader > Image: live preview beside the sliders; background colour presets + text; texture swatches (TextureChoices)

### Reader > Profiles

- [ ] Default profile; list with Built-in tag; move up, move down, rename, delete for user profiles

### Keyboard Shortcuts

- [ ] Search, device filter, Customised only, Import layout, Export layout, Reset to defaults
- [ ] Grouped action list with changed and conflict markers
- [ ] Editor: chips with remove, Add shortcut (capture), Not set, Reset to default, DEFAULT, conflict note with "Show that action"
- [ ] Analogue-axis chips locked, no remove button

### Library > Folders

- [ ] Comic folders: Folders/Maintenance, watch toggle, open, remove, Add folder, Scan Now, Generate Covers, Sync Metadata, Classify Library, Re-check publisher guesses, Repair Missing Covers, Verify & Repair Covers, Clear cover cache (confirm), busy indicator
- [ ] Book folders: Folders/Maintenance, open, remove, Add folder, Scan Now, Clear book cover cache (confirm), busy indicator
- [ ] Migrate from ComicRack CE (wizard: Locate, Preview, Duplicates, Start, Results; Review in Library Health, Migrate Again, Generate Covers with progress)

### Library > Health (one inbox)

- [ ] Overview: stats, Verify Now (busy), Remove All Confirmed Missing (confirm), Needs attention list, Needs review badge
- [ ] Duplicate Files: Dismiss All, Keep Largest in All, Merge entries that share one file, status message; group rows with Compare, Dismiss, Remove extras keep files, Resolve (delete extra files), candidate radios with Recommended
- [ ] Series Conflicts: Keep All Separate, Merge All Above 90%, rows Merge / Keep Separate / resolution label
- [ ] Content Type: Accept all high confidence (confirm), Re-check publisher guesses, summary, rows Accept / Keep / Not a comic / Change to Comic Manga Manhwa Manhua / Open series, evidence chips, conflict note
- [ ] Recently auto-classified: Undo
- [ ] Metadata Proposals: apply automatically, confidence threshold, Accept above threshold, Accept all, Reject all (confirm), pending groups with Accept/Reject, applied automatically group with Accept All / Reject All, rows Accept / Reject
- [ ] Advertisement Pages: Accept all, Reject all, groups with Review pages one by one
- [ ] Reported pages: Open in reader, Tag as Deleted, Dismiss
- [ ] Find Similar Series: Scan, rows Merge / Keep Separate
- [ ] Publisher logos: Scan, publishers without logo, issues without publisher with Fill from siblings, series list, your own logos folder with Open folder / Reload icons
- [ ] Reading list repairs: Check, Apply, relinks list, notes, split series list
- [ ] Collection gaps: Rescan, Request, Open series, Not a gap, Dismissed with Restore
- [ ] Duplicate books: Rescan, Reveal, Delete with inline confirm
- [ ] Chapter alignment: Check now, Cancel, Open series, Not a problem, Dismissed with Restore
- [ ] Metadata consistency: Rescan, Open series, This is intended, outliers open issue, Dismissed with Restore
- [ ] Files: Missing Files (Relink exact matches, Dismiss All, Relink All from Folder, rows Relink to this / Relink / Dismiss / Delete, severity, Dismissed with Restore All), Empty Rows (series and issue rows, Dismissed), Recently Removed (Restore), Leftover files (Clean up leftovers, Restore, Delete)
- [ ] Compare screen: Keep A / Keep B / Not a duplicate, side by side and flicker, offset, reset view, next copy, facts and badges

### Library > Virtual tags

- [ ] List, Add virtual tag, name, caption format, enabled, preview, delete

### Organize & Scrape > Scrape

- [ ] Pipeline: Source provider cards, Matching with strictness illustration, Writing with the fields matrix (fill + source), Automation cards
- [ ] Preview the flow: match screen, Check the changes, Scrape complete, Waiting for review, run header (Pause, Cancel, counts, time left)
- [ ] Match screen: provider, search, Fix (number, year, Re-score), Filters with facets and chips, Group Kind/Likely/None, list/grid, Columns picker, reasons, issue pane with cover carousel, OK/Skip
- [ ] Check the changes: Keep all/none, Drop series-only, per-book and per-field ticks, Apply nothing, Apply
- [ ] Scrape complete: counts, Needs you, Skipped, Applied, Undo this run, Done
- [ ] Waiting for review: multi-select, Skip, Never, Review, Review all
- [ ] Series scraper panel (Comic details), Issue review dialog (read-only peek, Go Back), batch header

### Organize & Scrape > Filters

- [ ] Ignore rules, name mapping, scanner credits (chip inputs for the one-per-line lists; pair lists stay text)

### Organize & Scrape > Organize

- [ ] Profiles list, New, Import .lop, Undo last organize, import notes with Dismiss
- [ ] Editor: name, base folder, templates, token buttons, preview and Refresh, mode, collision policy, remove empty folders, scheduled-run flag, empty-value rules, fail tokens, month names with Reset, exclude rule builder (groups, conditions, Not), exclude folders, Delete, Save
- [ ] Run flow: profile select, organize preview (counts, first files, cannot be organized), file conflict (Skip, Rename, Replace, apply to all)

### Automation

- [ ] Notify level, scheduled task rows (name, description, running/queued, schedule mode, hours, daily time, last, next, enabled, Run now), Run all now, Pause/Resume all

### Connections

- [ ] Hub of 14 services (ComicVine, Metron, GCD; AniList, MyAnimeList, Shikimori, Bangumi, MangaBaka, MangaUpdates, Kitsu, MangaDex, Behavior; Prowlarr, qBittorrent), attention strip, summary
- [ ] Drawer per kind: Token, OAuth (with secret for Shikimori), Credential, CredentialWithClient, Prowlarr, qBittorrent, Metron (Account/Sync/Activity), GCD, Behavior; Test connection only where real; Disconnect (confirm); connection-status.json unchanged

### Acquisition

- [ ] All rows above plus Save bar, status message, connections summary

### Sharing

- [ ] Host card (toggle, running pill, status, clients, connect address, network warning, name, port, password, scope, list choices, Apply changes, certificate, regenerate confirm); remote libraries (Add flow with discovery, fingerprint trust, rows with Sync now, Remove confirm, certificate changed, needs password, host changed Relink / Add as new)

### Plugins

- [ ] Filter, Install Package, New plugin dialog (Developer mode), Developer mode, list (Native, Restart to apply), detail (version, author, requires API, network, Native and full-access badges, Reload, Configure, Open log folder, Delete confirm, load error with Copy error, Enabled, commands with toggle, Run, Configure, performance text, log with Copy and Clear), settings schema dialog (Import, Export, Reset all, toggle/text/secret/number/choice rows, Locked with Unlock, Reset to default, errors), native plugin modal host

### Advanced

- [ ] File types table (Open with, Thumbnail, owner label), Write all metadata dialog, Backup list with Restore and restart note

### About

- [ ] Header (version line, Telegram, X, Discussions, Copy version info), Updates (What's new overlay, Check now, on startup), Project links, Logs and Data folders, Changelog rows, Legal list with viewer dialog (Copy text), Built with credits

## Shell

- [ ] Rail grouped You / Library / Connect / App; same 13 sections; attention badges
- [ ] Section tabs live in the header with the sliding underline (Reader, Appearance, Library, Organize & Scrape, About; Metron tabs move into its drawer)
- [ ] Needs-you strip (derived; hidden when empty)
- [ ] Ctrl+F searches single settings and jumps with a pulse; Ctrl+K lists settings and actions
- [ ] Per-setting search index replaces group-level PreferenceIndex
- [ ] Acquisition, Organize profiles and Sharing use the sticky save bar; everything else applies instantly
- [ ] Labels: "Keyboard shortcuts", "Organize & scrape" (approved capitalisation change)
- [ ] Rail collapses to icons below 1100 px; nothing clipped at 1366x768
- [ ] Removed: Sidebar selection, Collection row density (Confirm missing after N checks stays)
