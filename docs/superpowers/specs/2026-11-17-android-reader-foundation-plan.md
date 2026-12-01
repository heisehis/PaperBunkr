# Android reader foundation — Implementation Plan
*Implements: docs/superpowers/specs/2026-11-17-android-reader-foundation-design.md (committed 60c3fa2)*

Intended implementer: Claude Fable 5.2. Read the design doc in full first; this plan does not repeat its
reasoning, only turns it into steps. Where this plan settles something the design left to "the plan"
(identity and reassociation, the direction fallback, storage format), the settled answer is under
**Decisions established here** and is binding unless the user changes it.

---

## 0. Before you start

### Project rules you must follow (from `CLAUDE.md` and memory)

- **CE parity rule.** Before adding any field, default or behavior, check it against `_reference/ComicRackCE`.
  Record each check and each deliberate deviation in the evidence log (§0.4). The checks this plan already
  did are under *Parity facts already verified*; re-verify only if your code depends on a detail not listed.
- **Avalonia skills.** Load the `avalonia` router skill, then `Read` the subskill files directly from
  `~/.claude/skills/avalonia/<path>/SKILL.md` (calling `Skill` with a subskill name fails; see `CLAUDE.md`).
  The ones this milestone needs:
  `avalonia-app-development` (single-view lifetime), `avalonia-deployment` (Android head),
  `avalonia-input-interaction` (gesture recognizers), `avalonia-mvvm`, `avalonia-xaml`,
  `avalonia-pro-max/layout-patterns` (its "Mobile-Specific" section: insets, touch targets),
  `avalonia-pro-max/accessibility`, `avalonia-testing`, and `avalonia-pro-max/review-checklist` before
  calling any UI step done. Use the `avalonia-docs` MCP server for API questions rather than guessing.
  **Do not** load `avalonia-layout-zafiro`.
- **Design language.** Load `.claude/skills/paperbunkr-design-language/SKILL.md` before the UI steps. Tokens only
  (no hex outside the token dictionary), DynamicResource radii, the 4 px spacing grid, `PbMotionEase` on
  transitions, squircle radii rather than oval pills. Deliberate mobile deviations, to be logged: the 1366×768
  minimum window does not apply; touch targets are at least 48 dp (Android's guideline); the shared
  `Styles/Controls.axaml` families cannot be referenced (they live in the desktop app), so the mobile shell
  defines its own small control styles from the same tokens.
- **Input rule.** The desktop `IInputService` lives in `Paperbunkr.App` and is not portable in this milestone.
  Keep its principle: no per-screen hotkey `KeyDown` handlers. Gesture mechanics (tap zones, swipe, pinch,
  pan) are the reading control's own handlers, which the rule explicitly allows. The Android back button
  is handled in exactly one place, the shell's navigation service (`TopLevel.BackRequested` or the Avalonia 12
  equivalent; verify with `avalonia-docs`). Log the deviation: hardware keyboard, gamepad and remapping on
  Android are a later milestone.
- **Never touch the desktop database.** No mobile project references `Paperbunkr.Data`. Every test uses a fresh
  temp directory. Worktrees share the dev DB, so do not run the desktop app to "check something".
- **Working tree.** The tree has unrelated uncommitted work (`Paperbunkr.App.csproj`, `PageCanvas.cs`,
  brag skills, a zip in the root). Do not stage, revert or delete anything you did not create. Do not
  create new git worktrees (disk space). Do not commit unless the user asks.
- **Builds and tests.** Never run two `dotnet build`/`dotnet test` at once. Run targeted tests only, not
  the full App suite. After building, shut down build servers:
  `dotnet build-server shutdown`. Do not build installers. Python is `py`.
- **The D: drive is failing.** Put the Android SDK, emulator images and any caches on C:.

### Toolchain found on this machine (2026-11-17)

| Item | State | Needed |
|---|---|---|
| .NET SDK | 10.0.400 (pinned by `global.json`) | OK |
| `android` workload | **not installed** | `dotnet workload install android` |
| JDK | Eclipse Adoptium 17.0.19 on `PATH`, `JAVA_HOME` unset | OK for .NET 10 Android; pass `-p:JavaSdkDirectory` or set `JAVA_HOME` |
| Android SDK | **none** (`%LOCALAPPDATA%\Android\Sdk` absent, no `adb`) | install via `InstallAndroidDependencies` |
| Emulator | none | system image + Windows Hypervisor Platform |
| Physical device | unknown | ask the user |
| Free space on C: | 44 GB | SDK + one emulator image is roughly 6–10 GB |

### Prerequisites that need the user (ask, don't do)

These install software, accept licences or change system settings, so each needs the user's explicit yes:

1. `dotnet workload install android` (the dotnet install is under Program Files, so it may need an elevated shell).
2. Installing the Android SDK, which **accepts the Android SDK licences**:
   ```bash
   dotnet build src/Paperbunkr.Mobile.Android -t:InstallAndroidDependencies -f net10.0-android -p:AndroidSdkDirectory="$LOCALAPPDATA/Android/Sdk" -p:JavaSdkDirectory="C:/Program Files/Eclipse Adoptium/jdk-17.0.19.10-hotspot" -p:AcceptAndroidSDKLicenses=true
   ```
   The user accepts the licences; you may prepare the command. (It needs the Android project from Step 4 to exist.)
3. Emulator: an x86_64 system image for the API level the head targets, and Windows Hypervisor Platform
   enabled (a Windows feature, so the user turns it on).
4. A physical device with USB debugging on, for Step 10. If none is available, say so in the evidence log;
   that is a reported limitation, not a failed step.

Steps 1–3 below need none of this and should be done first.

### 0.4 Evidence log

Create `docs/android/foundation-evidence.md` in Step 1 and append to it at every step: the commands run,
their result (pass counts, not "it worked"), CE checks, deviations, measurements, and anything not verified.
"Expected evidence" in each step says what must land there.

---

## Decisions established here

### Project layout

All mobile projects go in a **separate** `Paperbunkr.Mobile.sln`, not `Paperbunkr.sln`, so the desktop build
and `release.yml` keep working on machines without the Android workload.

| Project | TFM | Depends on | Purpose |
|---|---|---|---|
| `src/Paperbunkr.Mobile.Core` | `net10.0` | BCL only | Archive reading, page ordering, ComicInfo `Manga` read, catalog + progress model and store, direction resolver, file fingerprint, `IComicSource` |
| `src/Paperbunkr.Mobile.Core.Tests` | `net10.0` | Core; `Paperbunkr.Common` + `Paperbunkr.Engine` under `extern alias Desktop` (differential tests only, Windows host) | xUnit 2.5.3, matching the repo |
| `src/Paperbunkr.Mobile` | `net10.0` | Core, Avalonia 12.1.1, Avalonia.Themes.Fluent 12.1.1, CommunityToolkit.Mvvm 8.4.2 | Shared mobile shell: App, views, view models, `IPlatformStorage` abstraction |
| `src/Paperbunkr.Mobile.Tests` | `net10.0` | Mobile, Avalonia.Headless 12.1.1 | Headless view-model/view tests and a token lint |
| `src/Paperbunkr.Mobile.Android` | `net10.0-android` | Mobile, Avalonia.Android 12.1.1 | Activity, manifest, lifecycle, Android storage implementation |

Versions match what the desktop app already pins (Avalonia 12.1.1, CommunityToolkit.Mvvm 8.4.2, xunit 2.5.3);
do not introduce new versions of shared packages.

### Archive engine

`Paperbunkr.Engine` cannot be referenced: it and `Paperbunkr.Common` pull in `bblanchon.PDFium.Win32`,
`LibHeif.Native.win-x64`, `System.Management`, `System.Drawing.Common`, `MySqlConnector`, `System.Data.SqlClient`
and WCF exclusions, and `CbzComicProvider` defaults to `SevenZipEngine` (Windows 7z). Mobile.Core reads CBZ with
**`System.IO.Compression.ZipArchive` over a `Stream`** (no added package). Step 2 measures it against
SharpCompress (already a desktop dependency, managed, also stream-capable) on the fixtures, including
zip entries using compression methods `ZipArchive` doesn't support; if SharpCompress is needed for real
files, switch and log why and the APK size delta from Step 10.

### Page list (CE parity)

Reproduce `ArchiveComicProvider.OnParse` exactly:
1. All entries, then filter with `ComicProvider.IsSupportedImage`: skip names containing `.DS_Store\` or `__MACOSX\`;
   keep extensions (case-insensitive) in CE's list — jpg, jpeg, jif, jiff, gif, png, tif, tiff, bmp, djvu, webp,
   heic, heif, avif, jp2, j2k, jxl — after `FileUtility.MakeValidFilename` (port that function's behavior for
   the extension check, or prove it can't change the extension).
2. Sort with `ExtendedStringComparer.Compare(a, b, ExtendedStringComparison.IgnoreCase)`.

**Separator detail:** the ignore check uses backslashes, and the desktop's default engine (7-Zip) lists
entry names with backslashes, while `ZipArchive` gives forward slashes. Separators also take part in the
sort. Normalise names to whatever the desktop's default engine produces before filtering and sorting, and
prove it with the differential test in Step 2 rather than assuming.

The page list deliberately keeps formats Android can't decode (e.g. HEIC on older devices, JXL, DJVU-in-zip,
TIFF), so page indexes match the desktop and later progress sync stays meaningful. Such a page shows a per-page
"this image format isn't supported on this device" message instead of an image. Log this as a deviation.

**Comparator reuse:** compile `src/Paperbunkr.Common/Text/ExtendedStringComparer.cs` and
`ExtendedStringComparison.cs` into Mobile.Core as linked files (`<Compile Include="..\Paperbunkr.Common\Text\ExtendedStringComparer.cs" Link="Shared\..." />`).
Its only outside dependency is `StringUtility.IndexAfterArticle` (used only with `IgnoreArticles`); add a small
internal `cYo.Common.Text` shim in Mobile.Core that copies `IndexAfterArticle` and its `articlesWithSpaces`
array verbatim, with a comment pointing at the source. Because both assemblies then define
`cYo.Common.Text.ExtendedStringComparer`, the test project references the desktop assemblies under
`extern alias Desktop`.

### Reading direction (CE parity)

CE facts (verified, see below): `Manga = YesAndRightToLeft` → right-to-left; `Yes` and `No` → left-to-right;
`Unknown` → the book says nothing, and CE's display keeps its current, workspace-persisted direction.

```
effective = comic.DirectionOverride            // reader's manual choice for this comic
         ?? DirectionFromMetadata(comicInfo)   // RTL / LTR / null for Unknown or no ComicInfo
         ?? settings.LastUsedDirection         // CE: the display's current setting persists
         ?? LeftToRight                        // initial value; verify CE ComicDisplay's default
```

Deviation to log: CE's manual toggle changes the display (workspace-wide) and does not store a per-book
choice; the desktop Paperbunkr writes `Series.ReadingMode` (with a dormant `Issue.ReadingModeOverride`). Mobile
has no series in this milestone, so a manual choice is stored per comic **and** updates `LastUsedDirection`.
Direction never changes archive order, only which way taps and swipes move and the page-strip layout.

### Progress (CE parity)

Store `CurrentPage` and `LastPageRead` (0-based) per comic with CE's rule: setting `CurrentPage` above
`LastPageRead` raises `LastPageRead`; going back never lowers it. Clamp both to `PageCount - 1` when the page
count is known (CE `ComicBook.cs` clamps `LastPageRead` the same way). Also keep `OpenedCount` and `OpenedTime`
only if the UI uses them; otherwise leave them out (YAGNI). "Mark as read/unread" is out of scope.

### Catalog storage

One JSON file, `catalog.json`, in the app's private files directory, written atomically (write `catalog.json.tmp`,
flush, `File.Move(..., overwrite: true)`), serialised with a `System.Text.Json` source-generated context
(trim-safe). A corrupt file is renamed to `catalog.corrupt-<timestamp>.json` and reported, never silently
replaced. A schema `version` field is included from day one. Small library scope does not justify SQLite's
native libraries; log that decision with the measured file size at 500 entries (Step 3 test).

Thumbnails: JPEG files in the app **cache** directory, `thumbs/<entryId>.jpg`, decoded with
`Bitmap.DecodeToWidth`. The cache is bounded by a byte budget with least-recently-used eviction; the number
is set in Step 10 from measurement and recorded. Until then use a provisional constant clearly marked
`// provisional, replace with measured value (evidence log Step 10)`.

### Identity, duplicates and relinking

Each catalog entry has:
- `Id` — a GUID, the stable key for progress, thumbnails and overrides.
- `Source` — the persisted access reference (the Avalonia bookmark string, a `content://` URI on Android) plus
  display name, size, and last-modified when the provider reports them.
- `Fingerprint` — `size` + SHA-256 of the first 1 MiB and last 64 KiB of the file (the zip central directory is at
  the end). Cheap, read-only, and stable across moves and renames.

Rules:
1. **Add, same reference already in the catalog** → no new entry; refresh metadata; tell the user it's already there.
2. **Add, new reference, fingerprint matches an existing entry:**
   - existing entry is **inaccessible** → reassociate: replace its `Source`, keep `Id`, progress and override;
     release the old grant.
   - existing entry is **accessible** → no new entry; release the new grant; tell the user it's already in the library.
3. **Relink an inaccessible entry** (from its error card): user picks a file;
   - fingerprint matches → replace `Source`, keep everything else;
   - fingerprint differs → ask "This looks like a different file. Use it anyway?"; on yes, replace `Source`,
     keep progress but clamp it to the new page count, recompute the fingerprint; on no, change nothing.
4. **Access lost** (bookmark won't resolve, `SecurityException`, file missing) → the entry stays with its
   progress, is marked `Inaccessible` with a reason, and shows "Find file again". Progress is never discarded.
5. **Remove from library** releases the persisted grant (`ReleaseBookmarkAsync`) and deletes the entry and its
   thumbnail. It never touches the source file.

Android caps persisted URI grants per app (128 on older releases, 512 from Android 11). Releasing on remove and
on duplicate keeps us inside it; log the cap and handle `TakePersistableUriPermission` failure as a
recoverable "couldn't keep access to this file" error.

### Memory and streams

- `IComicSource.OpenReadAsync()` returns a `Stream`. If it isn't seekable (some cloud providers return pipes),
  copy it to `cache/tmp/<guid>.cbz` with a size check against free space, use that, and delete it in `finally`
  and on the next start (sweep `cache/tmp`). Never call `ZipArchive` on a non-seekable stream (it buffers the
  whole archive in memory).
- Keep at most: the current page decoded, plus one page ahead in the reading direction and one behind.
  Dispose bitmaps as soon as they leave that window. Decode to the screen's pixel size (not full resolution)
  for display; re-decode at higher size only while zoomed past 1:1.
- On backgrounding (Avalonia's activatable lifetime `Deactivated`, or the activity's `OnStop`), save progress
  and dispose every decoded bitmap; on `OnTrimMemory` also clear the thumbnail memory cache.
- Never write to the source file. Open with read access only.

---

## Parity facts already verified (2026-11-17)

| Fact | Source |
|---|---|
| Page order: filter `IsSupportedImage`, sort `ExtendedStringComparer.Compare(..., IgnoreCase)` | `_reference/ComicRackCE/ComicRack.Engine/IO/Provider/Readers/Archive/ArchiveComicProvider.cs:64`; identical in `src/Paperbunkr.Engine/.../ArchiveComicProvider.cs` |
| Supported extensions and `.DS_Store\` / `__MACOSX\` ignore | `ComicRack.Engine/IO/Provider/Readers/ComicProvider.cs:11-119` (Paperbunkr's copy matches) |
| `CurrentPage` raises `LastPageRead`, never lowers it; both floored at 0 | `ComicRack.Engine/ComicBook.cs:353-392` |
| `LastPageRead` clamped to `PageCount - 1` | `ComicBook.cs:2665` |
| `Manga` → navigator direction: Unknown→Unknown, No/Yes→No, YesAndRightToLeft→Yes | `ComicBook.cs:2265-2278` |
| Unknown leaves the display's current direction alone | `ComicRack.Engine.Display.Forms/ComicDisplayControl.cs:461-464, 2608-2611` |
| The display direction is saved per workspace, toggled globally | `ComicRack/MainForm.cs:1333, 2681, 2725` |
| Desktop Paperbunkr: effective mode `Issue.ReadingModeOverride ?? Series.ReadingMode`; toggle writes the series | `src/Paperbunkr.App/ViewModels/ReaderScreenViewModel.cs:1095, 1281-1312` |

Still to verify while implementing: CE `ComicDisplay`'s initial `RightToLeftReading` value and default workspace
setting; how CE finds `ComicInfo.xml` in a zip (exact name match, root only or any folder, case); what
`FileUtility.MakeValidFilename` does to an entry name; whether `IsFileTooSmall` is used anywhere.

---

## Step 1: Core project, comparator and page ordering
**Files:** `Paperbunkr.Mobile.sln` (new), `src/Paperbunkr.Mobile.Core/Paperbunkr.Mobile.Core.csproj` (new),
`src/Paperbunkr.Mobile.Core/Shared/StringUtilityShim.cs` (new), linked `ExtendedStringComparer.cs` + `ExtendedStringComparison.cs`,
`src/Paperbunkr.Mobile.Core/Archive/PageList.cs` (new), `src/Paperbunkr.Mobile.Core.Tests/...` (new),
`docs/android/foundation-evidence.md` (new).
**What:** `PageList.Build(IEnumerable<ArchiveEntryInfo>) → IReadOnlyList<PageEntry>` implementing the filter and
sort above. `Nullable` enabled in the new code; the linked files keep their own style (wrap them in
`#nullable disable` via the project if needed).
**Depends on:** none.
**Verify:**
```bash
dotnet test src/Paperbunkr.Mobile.Core.Tests --filter "FullyQualifiedName~PageList"
```
Tests: numbered (`1, 2, 10`), zero-padded, mixed case (`Page2.JPG` vs `page10.jpg`), nested folders, `__MACOSX\`
and `.DS_Store\` entries, non-image entries (`ComicInfo.xml`, `.txt`), uppercase extensions, and a
**differential test**: the same name lists sorted by `Desktop::cYo.Common.Text.ExtendedStringComparer` give
identical order.
**Expected evidence:** pass counts; the differential test result; CE file/line for each rule.

## Step 2: CBZ reader on streams
**Files:** `src/Paperbunkr.Mobile.Core/Archive/CbzArchive.cs`, `ArchiveError.cs`, `ComicInfoReader.cs`,
`Source/IComicSource.cs`, `Source/SeekableStreamAdapter.cs` (temp-copy strategy), tests.
**What:** open from a `Stream`; list entries (normalised names); read one entry's bytes by name; read
`ComicInfo.xml` and return only what this milestone uses (`Manga`, plus `Series`, `Number`, `Title` for labels).
Typed failures: `NotAnArchive`, `Empty` (no supported pages), `Corrupt`, `UnsupportedCompression`, `EntryUnreadable`,
`AccessLost`. Temp copies are cleaned on success, on failure and on start.
**Depends on:** Step 1.
**Verify:** `dotnet test src/Paperbunkr.Mobile.Core.Tests --filter "FullyQualifiedName~Archive"`. Fixtures are built in
code with `ZipArchive` in a temp dir (no binaries checked in), plus: a truncated zip, a zero-byte file, a renamed
PNG, a zip with no images, a zip with a stored and a deflated entry, a zip whose entry uses an unsupported method
(write the header bytes by hand), a non-seekable wrapper stream (assert the temp file is gone afterwards, also on
exception), and a differential test comparing `PageList` names against `Desktop::` `SevenZipEngine`/`CbzComicProvider`
on the same fixture, to settle the separator question. Assert the source file's bytes and timestamp are unchanged
after every test.
**Expected evidence:** pass counts; the separator result; whether SharpCompress was needed and why.

## Step 3: Catalog, progress, direction, identity
**Files:** `src/Paperbunkr.Mobile.Core/Library/CatalogEntry.cs`, `Catalog.cs`, `CatalogStore.cs`, `CatalogJsonContext.cs`,
`Fingerprint.cs`, `ReadingProgress.cs`, `ReadingDirection.cs`, `DirectionResolver.cs`, `LibraryService.cs`, tests.
**What:** everything in *Decisions established here* for progress, direction, storage and identity, as pure code
behind `IComicSource` and an `IAccessGrants` interface (take/release) so tests can fake the platform.
**Depends on:** Step 2.
**Verify:** `dotnet test src/Paperbunkr.Mobile.Core.Tests --filter "FullyQualifiedName~Library|FullyQualifiedName~Progress|FullyQualifiedName~Direction"`.
Tests: `LastPageRead` never decreases; clamping; each `Manga` value; override beats metadata; Unknown falls back to
last-used; reopening a previously read comic restores page and direction; save/load round-trip across a new
`CatalogStore` instance (simulated restart); atomic write leaves the old file when the write throws; corrupt file
is preserved and reported; each identity rule 1–5 including both duplicate branches and both relink branches;
grants released on remove and on duplicate; 500-entry file size recorded.
**Expected evidence:** pass counts, the size figure, the deviations (per-comic override, no series).

## Step 4: Shell and Android head skeleton
**Files:** `src/Paperbunkr.Mobile/` (`App.axaml(.cs)`, `Views/MainView.axaml(.cs)`, `Styles/MobileTokens.axaml`,
`Styles/MobileControls.axaml`, `Services/INavigationService.cs`, `Services/IPlatformStorage.cs`),
`src/Paperbunkr.Mobile.Android/` (`Paperbunkr.Mobile.Android.csproj`, `MainActivity.cs`, `AndroidManifest.xml`, icon),
`src/Paperbunkr.Mobile.Tests/` (new).
**What:** single-view lifetime; edge-to-edge with safe-area padding from `InsetsManager`; one back handler in the
navigation service. `MobileTokens.axaml` copies the needed colour/radius/spacing values from
`src/Paperbunkr.App/Styles/AppTokens.axaml` (it can't be merged directly: it references a desktop-only motion
namespace), with a comment naming the source. Package id, label and icon use the Paperbunkr name. The Android
manifest requests **no** permissions (the document picker needs none; no network). Activity config changes include
orientation and screen size so rotation doesn't recreate it; confirm against the Avalonia Android template.
Release settings: trimming on, `AndroidPackageFormat=aab` for distribution size plus `apk` for sideloading,
ABIs `arm64-v8a` (plus `x86_64` for the emulator only), no Windows native assets (check the output for
`win-x64`/`.dll` natives).
**Remember the build gotcha:** add each `.axaml` with its code-behind in the same step.
**Depends on:** Step 3 for references; needs prerequisites 1–2 for the Android head build.
**Verify:**
```bash
dotnet build src/Paperbunkr.Mobile
dotnet test src/Paperbunkr.Mobile.Tests
dotnet build src/Paperbunkr.Mobile.Android -c Release -f net10.0-android
```
Add a lint test in Mobile.Tests: no hex colour literals in `src/Paperbunkr.Mobile/**/*.axaml` outside `MobileTokens.axaml`.
**Expected evidence:** build outputs; the list of native libraries in the APK (`unzip -l`), showing no Windows binaries.

## Step 5: Android storage implementation
**Files:** `src/Paperbunkr.Mobile.Android/Storage/AndroidPlatformStorage.cs`, `src/Paperbunkr.Mobile/Services/AvaloniaPlatformStorage.cs`.
**What:** implement `IPlatformStorage`/`IAccessGrants` on Avalonia's `IStorageProvider`: `OpenFilePickerAsync`
(filter `.cbz`/`.zip`, but accept any file the user picks and validate by content, because many providers report CBZ as
`application/octet-stream`), `SaveBookmarkAsync`, `OpenFileBookmarkAsync`, `ReleaseBookmarkAsync`, `OpenReadAsync`.
**First, spike:** confirm on the emulator that Avalonia's Android `SaveBookmarkAsync` takes a *persistable* URI grant
(survives process death and reboot). If it doesn't, implement the picker in the Android head with
`ACTION_OPEN_DOCUMENT` + `TakePersistableUriPermission(FLAG_GRANT_READ_URI_PERMISSION)` behind the same interface.
Map `SecurityException`, `FileNotFoundException` and a null bookmark to `AccessLost`.
**Depends on:** Step 4, emulator (prerequisite 3).
**Verify:** emulator: pick a CBZ from Downloads, force-stop (`adb shell am force-stop <pkg>`), relaunch, open it; reboot
the emulator, open it again; delete the file with `adb shell rm`, confirm the inaccessible state and relink; revoke
by clearing the provider's data if possible. Also pick from one non-local provider if one is available (e.g. Drive)
to exercise the non-seekable path.
**Expected evidence:** which mechanism was used and why; each check's result; anything not testable on the emulator.

## Step 6: Library screen
**Files:** `src/Paperbunkr.Mobile/Views/LibraryView.axaml(.cs)`, `ViewModels/LibraryViewModel.cs`, `ViewModels/ComicTileViewModel.cs`,
`Services/ThumbnailCache.cs`, tests.
**What:** grid of covers (virtualised `ItemsRepeater` or `ListBox` with a wrap layout; column count from width so
phone portrait, landscape and tablet all work), an Add button (≥48 dp), empty state, per-tile states: ready,
loading thumbnail, failed thumbnail, inaccessible (with "Find file again" and "Remove"). Thumbnails generate off the
UI thread, one at a time, from the first page in `PageList` order. Removing a tile defers the collection change one
dispatcher tick (the `CLAUDE.md` detach-during-routed-event rule).
**Depends on:** Steps 3–5.
**Verify:** headless tests for the view model (add, duplicate message, inaccessible state, relink both branches,
remove releases grant) with a fake `IPlatformStorage`; `avalonia-pro-max/review-checklist` pass; emulator check in
portrait and landscape.
**Expected evidence:** pass counts; review-checklist findings and fixes; screenshots from the emulator (the user's
"no computer-use" rule doesn't cover `adb exec-out screencap`, but ask before driving the emulator UI with automation).

## Step 7: Reader screen
**Files:** `src/Paperbunkr.Mobile/Views/ReaderView.axaml(.cs)`, `Controls/PageView.cs` (or a `ScrollViewer`-based zoom
host; pick after reading `avalonia-input-interaction`), `ViewModels/ReaderViewModel.cs`, `Services/PageImageCache.cs`, tests.
**What:** one page at a time, fit-to-screen. Tap zones (edge thirds) and horizontal swipe turn pages; their meaning
flips with the effective direction. Pinch zoom and pan with `PinchGestureRecognizer`; double-tap toggles fit and 2×;
page turns are disabled while zoomed except at the pan edge. A minimal chrome toggled by a centre tap: title, page
`n / N`, a direction toggle (LTR/RTL, saving the override), back. Per-page error states for unsupported formats and
unreadable entries, with turning still possible. The bitmap window and release rules from *Memory and streams*.
Progress saves on each page change (debounced ~500 ms) and immediately on backgrounding.
**Depends on:** Step 6.
**Verify:** headless tests: next/previous in both directions map to the right indexes; direction toggle persists and
updates last-used; progress debounce and background flush (use a fake clock: the repo already uses
`Microsoft.Extensions.TimeProvider.Testing`); bitmap window never holds more than three decoded pages (count
disposals in a fake decoder); error page doesn't block navigation. Emulator: both directions, pinch, double-tap,
rotation mid-comic keeps the page, back returns to the library.
**Expected evidence:** pass counts, the review-checklist pass, emulator results.

## Step 8: Lifecycle and process death
**Files:** `src/Paperbunkr.Mobile.Android/MainActivity.cs`, `src/Paperbunkr.Mobile/Services/AppLifecycle.cs`.
**What:** wire backgrounding, trim-memory and resume to the services above; on cold start after process death, open
the library (reopening straight into the last comic is not required).
**Depends on:** Step 7.
**Verify:** emulator: read to page 12, press Home, `adb shell am kill <pkg>`, relaunch: library shows progress and the
comic reopens at page 12; same after `adb reboot`; airplane mode on for the whole session.
**Expected evidence:** each result; logcat excerpt showing no exceptions.

## Step 9: Large-comic and failure sweep
**Files:** tests and evidence only, plus fixes found.
**What:** a 400+ page CBZ with large pages (generate it with a script in the scratchpad, not in the repo), and the corrupt,
empty, renamed-PNG and unsupported-method fixtures, all on the emulator.
**Verify:** no crash, understandable message for each, memory stays bounded while paging through the large comic
(`adb shell dumpsys meminfo <pkg>` every 50 pages), no temp files left in `cache/tmp`.
**Expected evidence:** the meminfo series; each failure's message text.

## Step 10: Measurement
**Files:** `docs/android/foundation-evidence.md`; replace the provisional cache constants.
**What:** on a **physical device** with a Release build: device model, Android version, build settings (trimming, AOT
or not, ABIs), fixtures used. Record compressed size (AAB and the arm64 APK) and installed size
(`adb shell dumpsys package` / Settings storage) separately; cold start to library (`adb shell am start -W`); time to
first page (log timestamps from tap to first decoded frame); page-turn time over 50 turns (median and worst); memory
over 10 minutes of reading (`dumpsys meminfo`). Set the thumbnail cache budget and decode limits from these numbers.
No targets are promised; report what was observed and its limits. If no device is available, record emulator
numbers labelled as functional only and say the physical pass is outstanding.
**Depends on:** Steps 1–9.
**Expected evidence:** the table above; the chosen cache numbers and the reasoning.

---

## Done means

- Steps 1–9 verified with evidence; Step 10 done on a device, or explicitly reported as outstanding.
- Every deviation from CE and from the desktop design language/input rule is listed in the evidence log.
- `docs/paperbunkr-todo.md` gets a Beta-backlog entry for "Android reader foundation" with what was verified (by hand,
  per `CLAUDE.md`), but only after the user has seen the result.
- Nothing is committed unless the user asks; the unrelated working-tree changes are untouched.

## Not in this milestone

CBR, CB7, PDF, EPUB and other formats; desktop sync; series grouping; metadata editing or write-back; double-page
spreads; continuous/webtoon scroll; keyboard, gamepad and remapping on Android; iOS. Each needs its own scoping and design.
