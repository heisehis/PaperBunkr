# Android reader foundation: evidence log

Plan: [2026-11-17-android-reader-foundation-plan.md](../superpowers/specs/2026-11-17-android-reader-foundation-plan.md)
Design: [2026-11-17-android-reader-foundation-design.md](../superpowers/specs/2026-11-17-android-reader-foundation-design.md)

This log records what was run, what it returned (pass counts, measured numbers), each CE parity check, each deliberate
deviation, and what was **not** verified. Append to it at every step.

## Status

| Step | State (2026-11-17) |
|---|---|
| 1 Core project, comparator, page ordering | Done: 40/40 tests pass |
| 2 CBZ reader on streams | Done: 89/89 tests pass (its filter also matches the Step 1 class) |
| 3 Catalog, progress, direction, identity | Done: 45/45 tests pass |
| 4 Shell and Android head skeleton | **Built**: shell 0 warnings, tests 9/9; Android Debug build and Release publish succeed with 0 warnings; Release APK 20.3 MB / AAB 20.1 MB, arm64 only, no Windows binaries, no user-facing permissions. **Runs on a Galaxy S20 FE (Android 13)**: cold launch, no errors, safe-area padding and edge-to-edge confirmed by screenshot; rotation handled without recreating the activity; back at the root sends the app to the background (Android default). **Step 4 done.** |
| 5 Android storage | **Mostly done**: pick, read-only persisted grant, force-stop + relaunch, lost access, remove, both relink branches all checked on the phone; Core 46/46, shell 19/19. Reboot, provider revoke and a non-local provider still to check. |
| 6 Library screen | **Done**: cover grid (columns follow width, virtualised rows), thumbnails off the UI thread with a byte-budget LRU cache, empty and unreachable states, Remove behind "More"; shell 30/30, Core 140/140; checked on the phone in portrait (3 columns) and landscape (6-7 columns; see the Step 10 correction). |
| 7 Reader screen | **Done on the phone except rotation**: one page at a time, tap thirds / swipe (flipped for RTL), pinch, double-tap, pan, chrome with page n / N and a direction toggle, back; ≤3 decoded pages (+1 finishing); progress debounced 500 ms and flushed on background/leave. Shell 50/50, Core 140/140. Rotation mid-comic not yet checked on the device. |
| 8 Lifecycle and process death | **Done** (reboot and airplane mode not run): Home → saved + bitmaps freed; `am kill` of the backgrounded process → cold start into the library, Test #2 still "Page 5 of 6", the comic reopened at page 5. Shell 53/53. |
| 9 Large-comic and failure sweep | **Done**: broken files fail with clear messages and add nothing; 420-page / 121 MB comic paged end to end on the phone with memory flat (total PSS 220-274 MB, Debug); no temp copies; error pages can be turned past. Two real bugs found and fixed (tall pages decoded to screen width; taps ignored beside a narrow page or on an error page). Zero-byte file not reachable through the picker; tests cover it. |
| 10 Measurement | **Done on a physical device** (Galaxy S20 FE, Release): APK 21.1 MiB / AAB 21.0 MiB, installed 66.5 MiB (native libs extracted); cold start median 1,050 ms; first page 298-458 ms; page turns median 1.0 ms (prefetched); memory flat over 10 minutes (PSS 218-263 MB). Cache numbers set from these. |

Whole `Paperbunkr.Mobile.Core.Tests` project: **137/137 pass** (11 s).

## Environment

- Windows 11 host (10.0.26100), .NET SDK 10.0.400 (pinned by `global.json`), Debug builds.
- JDK: Eclipse Adoptium 17.0.19 on `PATH`, `JAVA_HOME` unset. No `android` workload, no Android SDK, no `adb`, no emulator.
- Work happened in the main checkout (no new worktree). Nothing committed. The unrelated working-tree changes
  (`Paperbunkr.App.csproj`, `PageCanvas.cs`, brag/social skills, the zip in the root) were not touched.
- No mobile project references `Paperbunkr.Data`; every test uses a fresh temp directory under `%TEMP%\pb-mobile-tests`.
  The desktop app and its database were never run or opened.
- One build/test at a time; `dotnet build-server shutdown` after the builds.
- Skills: Steps 1–3 are BCL-only libraries with no UI, so the Avalonia subskills and `paperbunkr-design-language` were not
  needed yet. They are required from Step 4 (see plan §0) and have not been loaded in this session.

## Step 1: Core project, comparator and page ordering

**Files (new):** `Paperbunkr.Mobile.sln`; `src/Paperbunkr.Mobile.Core/Paperbunkr.Mobile.Core.csproj`;
`src/Paperbunkr.Mobile.Core/Shared/StringUtilityShim.cs`; linked `Shared/ExtendedStringComparer.cs` and
`Shared/ExtendedStringComparison.cs` (compiled from `src/Paperbunkr.Common/Text/`); `src/Paperbunkr.Mobile.Core/Archive/PageList.cs`;
`src/Paperbunkr.Mobile.Core.Tests/` (`Archive/PageListTests.cs`, `Differential/PageListDifferentialTests.cs`).

**Project setup**
- `Paperbunkr.Mobile.Core`: `net10.0`, BCL only (no package references), `Nullable` enabled, `IsTrimmable` and
  `IsAotCompatible` on. Build: 0 warnings, 0 errors, including the trim/AOT analyzers.
- The linked CE comparer predates nullable annotations and raised 4 nullable warnings (CS8600, CS8769). They are silenced
  for **that file only** with a global analyzer config generated at build time (`obj/LinkedCeSource.globalconfig`, added to
  `EditorConfigFiles` inside the target, because a static `GlobalAnalyzerConfigFiles` item for a not-yet-written file is
  silently dropped on a clean build: verified by deleting the file and rebuilding with `--no-incremental`).
- `Paperbunkr.Mobile.Core.Tests`: xUnit 2.5.3, Microsoft.NET.Test.Sdk 17.14.1, Microsoft.Extensions.TimeProvider.Testing
  10.10.0 (same versions the repo already pins). It references `Paperbunkr.Common` and `Paperbunkr.Engine` with
  `Aliases="Desktop"` for the differential tests, and copies `src/Paperbunkr.App/x64/7z.dll` (tracked) to `bin/x64/` so the
  desktop's default 7-Zip engine runs. Differential classes are `[SupportedOSPlatform("windows")]`.
- `dotnet sln add` also put `Paperbunkr.Common` and `Paperbunkr.Engine` into `Paperbunkr.Mobile.sln`, because the test
  project references them. They are test-only; no shipping mobile project references them.

**Command:** `dotnet test src/Paperbunkr.Mobile.Core.Tests --filter "FullyQualifiedName~PageList"`
**Result:** Passed 40, Failed 0, Skipped 0 (418 ms).

Covered: numbered (`1, 2, 10`), zero-padded, mixed case (`Page2.JPG` vs `page10.jpg`), nested folders, `__MACOSX\` and
`.DS_Store\` entries (including that the check is case-sensitive like CE's), non-image entries (`ComicInfo.xml`, `.txt`,
no extension), every CE extension in mixed case, names that must be dropped, ordinal preservation, name normalisation.

**Differential results (all identical to the desktop):**
- `Linked_comparer_matches_desktop_comparer_on_every_pair`: 55 tricky names, every ordered pair, under `IgnoreCase`,
  `Default`, `ZeroesFirst|IgnoreCase` and `IgnoreArticles|IgnoreCase`; the sign of `Compare` matched
  `Desktop::cYo.Common.Text.ExtendedStringComparer` for every pair.
- `Sorted_order_matches_desktop_comparer`: 50 shuffles, `PageList.Build` order equals the desktop comparer's `List.Sort` order.
- `Supported_image_filter_matches_desktop_provider`: 46 names (control chars, wildcards, `:`, `|`, quotes, separators,
  dotted folders, `__MACOSX`/`.DS_Store` variants, full-width `ＪＰＧ`, trailing space/NBSP, empty) through the real
  desktop `ComicProvider.IsSupportedImage` (via a `CbzComicProvider` subclass): identical keep/drop decisions.
- `MakeValidFilename_port_gives_the_same_extension_as_desktop`: same 46 names, the port + Windows-semantics `GetExtension`
  give the same extension as desktop `FileUtility.MakeValidFilename` (real Win32 `PathGetCharType`) + `Path.GetExtension`.

**CE checks**
| Rule | CE source |
|---|---|
| Filter with `IsSupportedImage`, then `List.Sort` with `ExtendedStringComparer.Compare(a, b, IgnoreCase)` | `ComicRack.Engine/IO/Provider/Readers/Archive/ArchiveComicProvider.cs:58-64` |
| Supported extensions (17, same order) | `ComicRack.Engine/IO/Provider/Readers/ComicProvider.cs:11-29` |
| Extension taken from `Path.GetExtension(FileUtility.MakeValidFilename(name))`, compared OrdinalIgnoreCase | `ComicProvider.cs:106-113` |
| `.DS_Store\` / `__MACOSX\` skipped with an ordinal `Contains` | `ComicProvider.cs:115-119` |
| `MakeValidFilename` replaces `PathGetCharType` GCT_INVALID / GCT_WILD / GCT_SEPARATOR chars with `_` | `cYo.Common/IO/FileUtility.cs:129-152` |
| `IsFileTooSmall` is never called | `ComicProvider.cs:121` is its only occurrence in `_reference/ComicRackCE` (grep): not reproduced |

Why `MakeValidFilename` can't change a supported extension into another one: every replaced character becomes `_`, which
is neither `.` nor in any supported extension, so it can only turn a supported extension into an unsupported one (e.g. a
control character inside it). Proven by the differential test above rather than assumed.

`List<T>.Sort` (unstable) is used on purpose instead of `OrderBy`: CE uses `List.Sort` with this comparison, so names the
comparer treats as equal (differing only in case) come out in the same order on both, given the same input order.

**Deviations**
- `IgnoreArticles` uses the default article list (`the, der, die, das, le, la, les, l'`) copied from the desktop's
  `StringUtility` static constructor; the desktop lets the user change it. Page ordering never uses `IgnoreArticles`.

## Step 2: CBZ reader on streams

**Files (new):** `Archive/CbzArchive.cs`, `ArchiveError.cs`, `ComicInfoReader.cs`, `ZipCentralDirectory.cs`, `Crc32.cs`;
`Source/IComicSource.cs`, `Source/SeekableStreamAdapter.cs`; tests `Archive/CbzArchiveTests.cs`,
`ArchiveSeekableStreamTests.cs`, `ArchiveComicInfoReaderTests.cs`, `Fixtures.cs`, `Differential/ArchiveDifferentialTests.cs`.

**Command:** `dotnet test src/Paperbunkr.Mobile.Core.Tests --filter "FullyQualifiedName~Archive"`
**Result:** Passed 89, Failed 0, Skipped 0 (7 s). The filter also matches the Step 1 `PageListTests` class (it lives in
the `...Tests.Archive` namespace); 49 of the 89 are Step 2's own tests.

All fixtures are built in code in a temp directory (no binaries checked in): normal CBZ, truncated zip, zero-byte file,
renamed PNG, zip with no images, zip with no entries, a stored + a deflated entry, an entry whose method is patched by hand
to 14 (LZMA) in both local and central headers, a damaged entry, real BZip2 (12) and LZMA (14) entries written by
SharpCompress, and non-seekable wrapper streams (one that fails mid-stream). Every archive test that opens a file wraps it
in `SourceGuard`, which asserts the source file's SHA-256 and last-write time are unchanged afterwards.

**Typed failures:** `NotAnArchive` (zero bytes, renamed PNG: no `PK` signature), `Corrupt` (truncated: signature present,
directory unreadable), `Empty` (valid zip, no supported pages, including a zip with no entries), `UnsupportedCompression`
(per page, method read from the central directory), `EntryUnreadable` (per page: damaged data, checksum mismatch,
encrypted, over 256 MiB), `AccessLost` (raised by the platform source / library layer). Added one the plan didn't list:
`NotEnoughSpace`, for the temp-copy strategy. Failures on one page don't block the other pages.

**Separator question: settled.** The desktop's default engine (7z.dll, library mode, `kpidPath`) reports zip entry names
with **backslashes** and **without** a trailing separator on directory entries. Captured output for the forward-slash
fixture: `Chapter 10\001.jpg | Chapter 2\002.jpg | ... | Chapter 1 | ... | a\b\c | a\b | a | __MACOSX\Chapter 2\._001.jpg | ...`.
`ZipArchive` gives the raw stored name (forward slashes). `PageList.NormalizeEntryName` turns `/` into `\` and trims
trailing separators; differential results:
- `Entry_names_match_7zip_with_forward_slash_zip` (26 entries incl. directory entries, Unicode, `__MACOSX`, `.DS_Store`): identical.
- `Entry_names_match_7zip_with_backslash_zip` (zip written with `\` in names, as some Windows tools do): identical.
- `Page_list_matches_desktop_CbzComicProvider` (same fixture, through the desktop's full `CbzComicProvider` page list): identical.
  Desktop page order: `a\b\c\001.png | Chapter 1 extra.jpg | Chapter 1_a\001.jpg | Chapter 1-a\001.jpg | Chapter 1.5\001.jpg | Chapter 1\005.jpg | Chapter 2\001.jpg | Chapter 2\002.jpg | Chapter 10\001.jpg | cover.jpg | Cover.JPG | Ünïcødé 3\1.jpg | w.djvu | x.jxl | y.HEIC | z.webp | 日本語 2\01.png | 日本語 11\01.png`.
- `Page_list_matches_desktop_on_a_large_shuffled_fixture` (≈300 mixed names): identical.

**ComicInfo.xml (CE parity):**
- Located like CE's `SevenZipEngine.GetFileData(source, "ComicInfo.xml")` (`ComicRack.Engine/IO/Provider/Readers/Archive/SevenZipEngine.cs:140-158`):
  the **full entry path** must equal `ComicInfo.xml` ignoring case, so only the archive root counts (a `sub/ComicInfo.xml`
  is ignored; test `ComicInfo_in_a_subfolder_is_ignored_like_CE`). CE tries `ComicInfo.xml` (order 0) then `MetronInfo.xml`
  (order 1) (`XmlInfo/ComicInfoProvider.cs`, `MetronInfoProvider.cs`, `XmlInfoProviderFactory.DeserializeAll`).
- CE deserialises with `XmlSerializer` and returns null on **any** exception (`ComicRack.Engine/ComicInfo.cs`
  `Deserialize`; `SevenZipEngine.Read<T>`). So one bad typed field discards the whole ComicInfo, labels included. Mobile
  uses a trim-safe `XmlReader` that reproduces that accept/reject outcome: the root must be `<ComicInfo>` in no namespace;
  every `int` field (`Count, Volume, AlternateCount, Year, Month, Day, PageCount, PreferredFrontCover`) must pass
  `XmlConvert.ToInt32` (which trims), `CommunityRating` must pass `XmlConvert.ToSingle`, `Manga` and `BlackAndWhite` must be
  exactly an enum name; a known field with child elements is rejected; repeats after the first are ignored.
- **Differential:** `ComicInfo_outcome_matches_desktop_Deserialize`, 28 samples (each Manga value, lower-case `yes`, `2`,
  `" Yes "`, empty `<Manga>`, bad/empty/padded ints, bad and good `BlackAndWhite`/`CommunityRating`, markup inside
  `<Summary>`, duplicate `<Series>`, whitespace + CDATA, wrong-case root, foreign namespace, xsi/xsd attributes, CRLF inside a
  value, `<Pages>`, empty root, mixed text, non-XML, empty): accept/reject and `Manga`, `Series`, `Number`, `Title` are
  identical to desktop `ComicInfo.Deserialize` for all 28.

**Was SharpCompress needed? No.** Kept `System.IO.Compression.ZipArchive` (no added package).
- `ZipArchive` decodes Stored (0), Deflate (8) and Deflate64 (9). Zips with BZip2 (12) or LZMA (14) entries, written for
  the test by SharpCompress: `ZipArchive` → `UnsupportedCompression` on those pages; SharpCompress reads them; the desktop's
  7-Zip reads them (all three checked in `Zip_methods_ZipArchive_lacks_are_reported_while_SharpCompress_and_7zip_read_them`).
  Such CBZs are rare (most tools write Deflate), and they now fail with their own message per page instead of crashing.
  Revisit if real-device testing (Steps 9–10) turns up such files; switching would add SharpCompress to the APK, so record
  the size delta then.
- Timing, 200 pages × 300 KB (28.7 MB, deflate), open + list + read every page, median of 5, Windows host, Debug:
  **ZipArchive 547 ms** (min 280, max 615; includes mobile's CRC check) vs **SharpCompress 450 ms** (min 321, max 812).
  Same order of magnitude and noisy on this host; not a device measurement (Step 10 does that).
- `ZipArchiveEntry` has no public compression-method property in .NET 10 (checked the `System.IO.Compression` reference
  docs in `packs/Microsoft.NETCore.App.Ref/10.0.11`), and an unsupported method only surfaces as a generic
  `InvalidDataException`. `ZipCentralDirectory` reads each entry's method from the central directory (zip64 aware) so the
  error can be typed; if that parse fails, the page falls back to `EntryUnreadable`.

**Finding: `ZipArchive` does not verify CRCs.** A stored region of an entry was damaged on purpose; .NET 10's
`ZipArchive` returned the wrong bytes with no error. `CbzArchive.ReadEntry` now checks length and CRC-32 (in-box
slicing-by-8 implementation in `Crc32.cs`; tested against the standard check value and a bitwise reference over 1 MB) and
reports `EntryUnreadable`. The desktop's 7-Zip path, on the same file, **also returned the damaged 8000 bytes**
(`Damaged_stored_page_is_refused_like_7zip` output: "8000 bytes, equal to original: False"); the desktop only fails
later, when the image decoder chokes. Deviation (stricter, safe): mobile reports the page as damaged up front. Page
indexes are unaffected.

**Temp-copy strategy (non-seekable sources):** a seekable stream is used as-is; otherwise it's copied to
`cache/tmp/<guid>.cbz` after a free-space check (size + 64 MiB reserve, when the size is known), opened with
`DeleteOnClose`, and deleted again on lease dispose. Tests: copy used and removed afterwards; removed when the provider
throws mid-stream (source disposed too); removed when the copy isn't an archive; `NotEnoughSpace` before any copying;
startup sweep removes leftovers. `CbzArchive.Open` refuses a non-seekable stream outright.

**Deviations / gaps**
- Formats Android may not decode (HEIC, HEIF, AVIF on older devices, JXL, DjVu, TIFF, JP2) stay in the page list so page
  indexes match the desktop; Step 7 shows a per-page "not supported on this device" state for them.
- `MetronInfo.xml` is not read: CE maps no `Manga` value from it (`MetronInfoProvider.ToXml`), so direction is unaffected;
  only the Series/Number/Title labels could differ for a book that has MetronInfo and no ComicInfo.
- The `<Pages>` array's typed attributes are not validated, so a ComicInfo whose only defect is a malformed `<Page>`
  attribute is read by mobile but discarded by the desktop.

**Not verified**
- Zips with non-UTF-8 names and no UTF-8 flag: 7-Zip decodes those with the OEM code page, `ZipArchive` doesn't; names
  (and so the order) could differ. Not tested.
- A directory entry whose name looks like an image (`x.jpg/`): by the code both engines would list it as a page (which
  then fails to read); not covered by a test.
- Encrypted entries and entries over 256 MiB are handled in code (`EntryUnreadable`) but have no fixture.

## Step 3: Catalog, progress, direction, identity

**Files (new):** `Library/CatalogEntry.cs`, `Catalog.cs`, `CatalogStore.cs`, `CatalogJsonContext.cs`, `Fingerprint.cs`,
`ReadingProgress.cs`, `ReadingDirection.cs`, `DirectionResolver.cs`, `IAccessGrants.cs`, `LibraryService.cs`; tests
`Library/FakePlatform.cs`, `ProgressAndDirectionTests.cs`, `CatalogStoreTests.cs`, `LibraryServiceTests.cs`.

**Command:** `dotnet test src/Paperbunkr.Mobile.Core.Tests --filter "FullyQualifiedName~Library|FullyQualifiedName~Progress|FullyQualifiedName~Direction"`
**Result:** Passed 45, Failed 0, Skipped 0 (1 s).

Covered: `LastPageRead` never decreases; floor at 0 and clamp to the last page; `ClampedTo` per CE `SetInfo`; each `Manga`
value; override beats metadata and last-used; Unknown falls back to last-used; nothing known → LTR; reopening a previously
read comic after a simulated restart restores page and direction; save/load round-trip across a new `CatalogStore`;
atomic write leaves the old file when the write throws (and no `.tmp` left); a leftover `.tmp` is ignored; corrupt files
(bad JSON, `null`, missing required members, null entry) are preserved as `catalog.corrupt-<timestamp>.json` and reported,
a second one in the same second gets `-1`; a newer schema version is preserved, not downgraded; identity rules 1–5
including both duplicate branches and both relink branches; relinking to a file that is another entry is refused without
releasing that entry's grant; grants released on remove and on duplicate; a refused grant (the Android cap) adds nothing;
an invalid file (zero bytes, PNG, no images) adds nothing and releases its grant; a revoked grant is access-lost; a damaged
archive is `Unreadable`, not access-lost; a file replaced behind the same reference clamps progress on open; a non-seekable
provider works end to end and leaves no temp files; startup sweep of `cache/tmp`; fingerprint stable across copy/rename,
sensitive to head and tail changes, restores stream position, deterministic for small files.

**Measured:** `catalog.json` with 500 realistic entries (long `content://` URIs, display names, labels, progress, some
overrides and access problems): **328,088 bytes (320.4 KiB)**; save 210 ms, load 67 ms (Windows host, Debug, first call
includes JIT). Comfortably small for a JSON file rewritten on each change, which supports JSON over SQLite and its native
libraries for this milestone. Device timings come in Step 10.

**CE checks**
| Rule | CE source |
|---|---|
| `CurrentPage` floored at 0; raising it past `LastPageRead` raises that; going back never lowers it; `LastPageRead` floored at 0 | `ComicRack.Engine/ComicBook.cs:353-392` |
| Clamp on new page count: `LastPageRead = Min(PageCount-1, ...)` then `CurrentPage = Min(PageCount-1, ...)` | `ComicBook.cs:2662-2667` (`SetInfo`) |
| `Manga` → direction: `YesAndRightToLeft` → RTL; `Yes`, `No` → LTR; `Unknown` → unknown | `ComicBook.cs:2265-2278` (`CreateNavigator`); enum values `MangaYesNo.cs` |
| Unknown keeps the display's current direction; a known one sets it | `ComicRack.Engine.Display.Forms/ComicDisplayControl.cs:461-464`, `2608-2611` |
| The display direction persists per workspace; the toggle flips it globally | `ComicRack/MainForm.cs:1333, 2681, 2725` |
| Initial direction LTR: `ImageDisplayControl.rightToLeftReading` field starts `false`; `DisplayWorkspace.RightToLeftReading` is `[DefaultValue(false)]` | `ComicRack.Engine.Display.Forms/ImageDisplayControl.cs:783`; `ComicRack/Config/DisplayWorkspace.cs:229-235` |

Because a known direction sets CE's display and the display's direction is what persists, `LastUsedDirection` is updated
to the effective direction **whenever a comic is opened**, not only when the reader toggles. So after an RTL manga, a
comic with no `Manga` value opens RTL, as it would in CE (test
`Direction_follows_metadata_then_carries_over_to_a_comic_that_says_nothing`).

**Deviations**
- Per-comic direction override: CE's manual toggle changes the display (workspace-wide) and stores no per-book choice; the
  desktop Paperbunkr writes `Series.ReadingMode` (with a dormant `Issue.ReadingModeOverride`). Mobile has no series in this
  milestone, so a manual choice is stored per comic (`CatalogEntry.DirectionOverride`) **and** updates `LastUsedDirection`.
- No series grouping; labels (Series/Number/Title) come from ComicInfo only.
- `OpenedCount`/`OpenedTime` are not stored (no UI uses them yet; YAGNI per plan). Mark read/unread is out of scope.
- `AddedTime` is stored (not in CE's progress model; used for library ordering later).
- Identity: GUID `Id`, persisted `Source` reference, and a fingerprint of size + SHA-256(first 1 MiB + last 64 KiB), as
  the plan settles. A rule-2 duplicate check probes the existing entry's reference (resolve + open) rather than trusting a
  stale flag. A grant is released only if no other entry still uses that reference.
- Android's persisted-grant cap (128 before Android 11, 512 from it) is documented on `IAccessGrants`; a refused grant
  maps to `AddOutcome.CouldNotKeepAccess` / `RelinkOutcome.CouldNotKeepAccess` (recoverable). The real cap behaviour is a
  Step 5 emulator check.

**Not verified**
- Everything platform-side: real `content://` grants, process death, reboot (Steps 5 and 8).
- Concurrent use from several threads beyond the service's internal `SemaphoreSlim` (no stress test).

## Prerequisites (plan §0)

| Prerequisite | State |
|---|---|
| 1. `android` workload | **Installed by the user** (2026-11-17): `dotnet workload list` shows `android 36.1.118/10.0.100`, workload version 10.0.404. |
| 2. Android SDK (accepts the SDK licences) | **Installed by the user** (2026-11-17) with `InstallAndroidDependencies`: platform android-36, build-tools 36.0.0, platform-tools, cmdline-tools in `%LOCALAPPDATA%\Android\Sdk`. |
| 3. x86_64 emulator image + Windows Hypervisor Platform | Not done, by the user's choice: testing on a physical phone instead. Windows Hypervisor Platform is off (Hyper-V and Virtual Machine Platform are on); the host is a 2-core Intel i3-1005G1. |
| 4. Physical device with USB debugging | **Connected** (2026-11-17): Samsung Galaxy S20 FE, model SM-G780G (`r8q`), Android 13 / API 33, ABI arm64-v8a, 1080×2400 px, density 420 (override; physical 480), about 411×914 dp. The USB connection dropped once during an install. |

## Step 4: Shell and Android head skeleton

**Skills loaded:** `avalonia` router; read from disk: `avalonia-app-development`, `avalonia-deployment`,
`avalonia-pro-max/layout-patterns` (Mobile-Specific section), `avalonia-pro-max/review-checklist`; project skill
`paperbunkr-design-language`. Avalonia 12 Android specifics came from the `avalonia-docs` MCP server, a scratch
`dotnet new avalonia.xplat` (Avalonia.Templates 12.1.1, generated in the session scratchpad, not the repo) and the
Avalonia 12.1.1 assemblies in the NuGet cache:
- Entry points: `[Application] AvaloniaAndroidApplication<App>` + `[Activity] AvaloniaMainActivity`; the shared `App`
  supplies the view via `IActivityApplicationLifetime.MainViewFactory` (Avalonia 12) or `ISingleViewApplicationLifetime`.
- Back button: `TopLevel.BackRequested` (`EventHandler<RoutedEventArgs>`, set `Handled` to consume it).
- Insets: `TopLevel.InsetsManager` (`IInsetsManager.DisplayEdgeToEdgePreference`, `SafeAreaPadding`, `SafeAreaChanged`) and
  the `TopLevel.AutoSafeAreaPadding` attached property.
- Not loaded yet (needed from Step 6/7): `avalonia-input-interaction`, `avalonia-mvvm`, `avalonia-xaml`,
  `avalonia-pro-max/accessibility`, `avalonia-testing`.

**Files (new):**
- `src/Paperbunkr.Mobile/` (`net10.0`; Avalonia 12.1.1, Avalonia.Themes.Fluent 12.1.1, CommunityToolkit.Mvvm 8.4.2, the same
  versions the desktop pins; references only Mobile.Core): `App.axaml(.cs)`, `Views/MainView.axaml(.cs)`,
  `ViewModels/MainViewModel.cs`, `Styles/MobileTokens.axaml`, `Styles/MobileControls.axaml`, `Services/INavigationService.cs`
  (interface + `NavigationService`), `Services/IPlatformStorage.cs`.
- `src/Paperbunkr.Mobile.Tests/` (xUnit 2.5.3, Avalonia.Headless 12.1.1): `HeadlessSession.cs`, `MobileTokenLintTests.cs`,
  `ShellTests.cs`.
- `src/Paperbunkr.Mobile.Android/` (`net10.0-android`, Avalonia.Android 12.1.1): `Paperbunkr.Mobile.Android.csproj`,
  `AndroidApp.cs`, `MainActivity.cs`, `Properties/AndroidManifest.xml`, `Resources/values/styles.xml`,
  `Resources/values/colors.xml`; launcher icon linked from `src/Paperbunkr.App/Assets/paperbunkr-logo-splash.png` (512 px).
- All three added to `Paperbunkr.Mobile.sln`. `Paperbunkr.sln` and `release.yml` untouched.

**What it does:** single-view lifetime with the view model kept across view recreation; one view (`MainView`) that asks
for edge-to-edge drawing and pads its content by `SafeAreaPadding` (tracking `SafeAreaChanged`); the Android back button
is handled in exactly one place, `NavigationService.AttachBackButton` (pop a page, or leave the request unhandled at the
root so Android leaves the app). The root page is a placeholder empty state until Step 6.

**Android head settings:** package id `com.paperbunkr.mobile` (**provisional**: confirm before any store upload, it can't
change afterwards), label and icon "Paperbunkr", min API 23 (template default). Manifest requests **no permissions**
(the template's `INTERNET` was removed; .NET Android Debug builds still add it for the debugger). Activity handles
orientation, screen size, screen layout, smallest screen size, UI mode and keyboard-hidden changes itself, so rotation
and split-screen resizing don't recreate it (template has the first three; the rest cover tablets and foldables). Debug:
ABIs `android-arm64;android-x64` (x86_64 for the emulator), APK. Release: `android-arm64` only, `AndroidPackageFormats`
`aab;apk`, `PublishTrimmed=true` (default trim mode; full vs partial to be measured in Step 10). Theme descends from
`Theme.AppCompat.NoActionBar` (AvaloniaMainActivity is AppCompat) with a `PbSurface1` window background to avoid a white
flash. Left out of the template: `Xamarin.AndroidX.Core.SplashScreen` (size; Android 12+ shows the icon splash anyway)
and `Avalonia.Fonts.Inter` (size; platform default font).

**Commands and results:**
- `dotnet build src/Paperbunkr.Mobile` → 0 warnings, 0 errors.
- `dotnet test src/Paperbunkr.Mobile.Tests` → **Passed 9, Failed 0** (4 s): navigation stack; back button pops a page
  and is consumed, and is left unhandled at the root (raised through the real `TopLevel.BackRequestedEvent` on a headless
  window hosting `MainView`); the back handler detaches with the view; `MainView` loads with the real tokens and styles
  (background is the `PbSurface1Brush` token, title gets the 18 px class size, empty state shown) at 412×915; `PbTouchTarget`
  is 48 and an `iconButton` with a 16 px icon measures at least 48×48; lint: the lint finds the mobile views, no hex colours
  in any mobile `.axaml` except `MobileTokens.axaml`, the hex pattern catches colours, corner radii are DynamicResource tokens.
- Before the SDK: `dotnet build src/Paperbunkr.Mobile.Android -f net10.0-android` → restore succeeded; build failed as
  expected with `XA5300: The Android SDK directory could not be found`.
- After the SDK install, the first Debug build failed with `APT0003: Invalid file name` for the linked launcher icon: aapt
  checks the *source* file name (`paperbunkr-logo-splash.png` has hyphens), not the link name. Fixed by copying it to
  `Resources/drawable/icon.png` (byte-identical, checked with `cmp`; the csproj notes the source).
- `dotnet build src/Paperbunkr.Mobile.Android -f net10.0-android -p:AndroidSdkDirectory=... -p:JavaSdkDirectory=...` (Debug)
  → **0 warnings, 0 errors**, 4 min 54 s (first build). Debug APK 20,770,544 bytes, ABIs `arm64-v8a` + `x86_64`.
- `dotnet publish src/Paperbunkr.Mobile.Android -c Release -f net10.0-android ...` → succeeded, no warnings or errors.
  Outputs (signed with the default debug keystore, so for sideloading only): `com.paperbunkr.mobile-Signed.apk`
  **20,271,631 bytes**, `com.paperbunkr.mobile-Signed.aab` **20,137,526 bytes**. ABI `arm64-v8a` only. Release is
  AOT-compiled by default (a `libaot-<assembly>.dll.so` per assembly). These are first build numbers for an app that
  does nothing yet, not Step 10 measurements.
- **No Windows binaries** in either APK (checked every `lib/` entry and every name for `win-x64`, `win32`, `pdfium`, `7z`,
  `libheif`, `.exe`). Native libraries in the Release APK: SkiaSharp (9.0 MB uncompressed), HarfBuzzSharp (2.8 MB),
  the Mono runtime (`libmonosgen-2.0`, `libmonodroid`), .NET's `System.*.Native`, the assembly store and the AOT images.
- Manifest (`aapt2 dump permissions`): Release has **no user-facing permissions**. Its only entry is
  `com.paperbunkr.mobile.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION`, an app-private signature permission AndroidX Core
  declares for API 33+ dynamic receivers. Debug adds `android.permission.INTERNET` (the debugger), as expected.
  `aapt2 dump badging`: package `com.paperbunkr.mobile`, version 0.1 (1), compile/target SDK 36, label "Paperbunkr",
  icon `res/drawable/icon.png`.
- Size notes for Step 10 (not acted on yet): Release still ships `Avalonia.DesignerSupport` and `Avalonia.Remote.Protocol`
  (and with them `System.Net.Sockets`/`NameResolution`), which look like previewer support; `Paperbunkr.Mobile.Core`
  isn't in the Release APK at all yet, because nothing in the shell uses it before Step 6, so the trimmer removed it.

SDK install (prerequisite 2, run by the user): `InstallAndroidDependencies` put platform `android-36`, build-tools
`36.0.0`, platform-tools (adb 1.0.41 / 36.0.0) and `cmdline-tools/latest` in `%LOCALAPPDATA%\Android\Sdk`. It reported
2 warnings, both raised before the SDK existed: `XA5300` (SDK not found) and `XARAT7001` (a NullReferenceException in
`ResolveAndroidTooling`, which follows from the missing SDK). Neither appears in the later builds.

**Review checklist (`avalonia-pro-max/review-checklist`) on the shell:** tokens only (lint-enforced), type sizes from
tokens, spacing on the 4 px grid, `App.axaml` order Fluent theme → tokens (resources) → mobile styles, compiled bindings
on, no transitions yet, `x:Name` used, heading marked with `AutomationProperties.HeadingLevel`. Contrast on PbSurface1:
text 16.0:1, muted text 8.8:1, black-on-accent button 6.6:1 (8.9:1 pressed); computed with the WCAG formula. Deferred, not fixed: **light theme** (dark only this
milestone), **empty-state call to action** (the Add button needs storage, Step 6), and everything that needs a device
(insets, rotation, screen reader, DPI).

**Deviations (design language / input rule):**
- No 1366×768 minimum window; phone page padding 16 (`PbPagePadding`) instead of the desktop gutter 24, still on the 4 px grid.
- Touch targets at least 48 dp (`PbTouchTarget`) instead of the desktop's 28 px control height.
- The desktop's `Styles/Controls.axaml` families can't be referenced; `MobileControls.axaml` re-creates the few needed
  (`pbText*` type classes, `Button.primary/secondary/iconButton`, `Border.card`) from the same tokens.
- Tokens copied from the desktop's default dark theme only; no skins or light variants yet. `colors.xml` mirrors
  `PbSurface1Color` for the Android window background (Android resources can't read Avalonia tokens).
- Input: the back button is the only key the shell handles, in the navigation service. No `IInputService`, hardware
  keyboard, gamepad or remapping on Android this milestone.
- Headless tests use `Avalonia.Headless`'s `HeadlessUnitTestSession` directly: `Avalonia.Headless.XUnit` 12.1.1 needs
  xUnit v3, and the repo pins xUnit 2.5.3.

**On the phone (SM-G780G, Android 13), Debug build:**
- `adb install` of the Debug APK on its own **crashed at launch**: `monodroid: No assemblies found ... Assuming this is part
  of Fast Deployment. Exiting...`. Debug builds use Fast Deployment (assemblies are pushed by the build's `Install`
  target, not packed in the APK), so a bare `adb install` is the wrong way to install them. Not an app bug.
- `dotnet build ... -t:Install` then failed with `XAFD7000 ... device 'RF8T10SF01H' not found`: the phone dropped off USB
  mid-install. A launch in that state crashed the same way (the user saw it).
- `dotnet build src/Paperbunkr.Mobile.Android -t:Install -f net10.0-android -p:EmbedAssembliesIntoApk=true ...` (assemblies
  packed into the APK, so an interrupted install can't leave a half-deployed app) → succeeded, 8 min 42 s.
- `adb shell am start -W -n com.paperbunkr.mobile/crc645eeabb378818fa39.MainActivity` → `Status: ok`, `LaunchState: COLD`,
  `TotalTime: 4245` ms (Debug, embedded assemblies, not a performance figure; Step 10 measures Release). Process still alive
  after 5 s; `dumpsys` shows it as the top resumed activity. Logcat for the process: no errors; only routine warnings
  (`monodroid` override directory, `Shared library 'android' not loaded, p/invoke 'AChoreographer_getInstance' may fail`
  and similar, which the runtime resolves lazily).
- Screenshot (`adb exec-out screencap`, viewed, then deleted because it showed the user's notification icons): title
  "Paperbunkr" sits **below** the status bar and the background runs **under** the gesture bar to the bottom edge, so
  edge-to-edge plus `SafeAreaPadding` works with `TopLevel.SetAutoSafeAreaPadding(view, false)`. Tokens, type classes and the
  empty state render as in the headless test.

**Rotation and back, driven with adb at the user's request (2026-11-17):**
- Saved the phone's settings first: `accelerometer_rotation=0` (auto-rotate off), `user_rotation=0`. Rotated with
  `adb shell settings put system user_rotation 1`, then restored `user_rotation 0`; read back `0`/`0` and a portrait
  1080×2400 display afterwards.
- **Rotation is handled in place, not by recreating the activity:** same process (pid 23122), same activity record
  (`ActivityRecord{3dc7d08}`, `launchCount=1`), same window (`Window{f05d27f}`) relaid out at 2400×1080 and redrawn
  ("finishDrawing of orientation change ... 181ms"). Reported configuration: `w880dp h372dp land`, `ROTATION_90`.
- **Landscape layout:** the camera cutout moves to the left edge (88 px, `ITYPE_LEFT_DISPLAY_CUTOUT`), and the title is
  inset past it; the empty state is centred in the remaining space (screenshot viewed, then deleted).
- **Back at the root:** `adb shell input keyevent KEYCODE_BACK` → the navigation service left the request unhandled, and
  Android 13 applied its default for a root launcher activity, `ActivityTaskManager: moveTaskToBack` (the launcher became
  the top resumed activity; Paperbunkr's process stayed alive in the background). No crash in the main or crash log
  buffers. Back with a page on the stack is covered by the headless test only, because there is no second page yet.
- Observation, not acted on: between the two launches the process ID changed (18058 → 23122), so Android restarted the
  backgrounded process at some point. Restoring state after process death is Step 8.
- Observation for later: the system bar areas look slightly darker than `PbSurface1` in the screenshots; worth checking
  when the status/navigation bar colours are set (`TopLevel` `SystemBarColor`), not changed now.

## Step 5: Android storage implementation

**Spike: does Avalonia's Android `SaveBookmarkAsync` take a persistable grant?** Read from Avalonia 12.1.1's source
(`src/Android/Avalonia.Android/Platform/Storage/AndroidStorageProvider.cs` and `AndroidStorageItem.cs`, tag `12.1.1`):
- The picker is `ACTION_OPEN_DOCUMENT` + `CATEGORY_OPENABLE`; the file-type filter becomes `EXTRA_MIME_TYPES` (patterns are
  ignored on Android).
- `SaveBookmarkAsync` **does** call `TakePersistableUriPermission`, but with `GrantWriteUriPermission | GrantReadUriPermission`;
  `ReleaseBookmarkAsync` releases the same pair. The bookmark is the encoded URI.
- `OpenReadAsync` uses `ContentResolver.OpenInputStream`, which is never seekable.

**Decision:** keep Avalonia's picker; take and release the grant in the Android head with **read only**
(`FLAG_GRANT_READ_URI_PERMISSION`): the app never writes to a comic, and persisting write fails for documents a provider
only grants read on. Open documents with `ContentResolver.OpenFileDescriptor(uri, "r")` wrapped in a `FileStream` over the
detached descriptor, which is seekable for local documents (a pipe from a cloud provider stays non-seekable and goes through
the temp-copy path). The reference stored in the catalog is the URI string. A reference whose URI is no longer among
`ContentResolver.PersistedUriPermissions` is reported as lost access up front. Deviation from the plan's file list:
`src/Paperbunkr.Mobile/Services/AvaloniaPlatformStorage.cs` was **not** written. Its only job would have been bookmarks,
and those are exactly what Android can't use as-is. Android's `SecurityException`, `FileNotFoundException`,
`IllegalArgumentException`/`IllegalStateException` and I/O errors map to `ComicSourceAccessException` (→ `AccessLost`).

**Files (new):** `src/Paperbunkr.Mobile.Android/Storage/AndroidPlatformStorage.cs`, `Storage/ContentUriComicSource.cs`;
`src/Paperbunkr.Mobile/ViewModels/LibraryViewModel.cs` (a **temporary** list with Add / Open / Find file again / Remove so the
storage can be exercised; Step 6 replaces its UI with the cover grid), a library template in `MainView.axaml`,
`App.PlatformStorageFactory` (set by `AndroidApp`), `src/Paperbunkr.Mobile.Tests/LibraryViewModelTests.cs`.
**Changed:** `IAccessGrants` gained `ListHeldAsync`; `LibraryService` gained `ReconcileGrantsAsync`.

**Picker filter:** MIME types `application/vnd.comicbook+zip`, `application/x-cbz`, `application/zip`,
`application/x-zip-compressed`, `application/octet-stream` (many providers report a CBZ as octet-stream); whatever is picked is
validated by content.

**Found and fixed while testing:**
- *Thread bug (caught by a headless test):* `LibraryService` continues on the thread pool (`ConfigureAwait(false)`), so the
  relink "different file?" callback set the bound `Question` property off the UI thread. Now posted to the UI thread.
- *Grant hygiene:* `LibraryService.ReconcileGrantsAsync` runs at every start, under the library lock, and releases persisted
  grants no entry uses (a grant can leak if the process dies between taking it and saving the catalog). Tests: Core
  `Reconcile_releases_grants_no_entry_uses_and_keeps_the_rest`, shell `Startup_gives_back_grants_no_entry_uses`.
  Note: an apparent leak seen on the phone turned out to be my own read of `catalog.json` landing between `TakeAsync` and
  the catalog save (grant and entry both stamped 16:16:39); there was no leak.
- *Unanswered question:* starting any other action now answers an open "different file?" question with "no", so a pending
  relink can't keep the library locked. Test: `Starting_another_action_declines_an_open_question`.
- Status messages are also written to stdout (`[Paperbunkr] ...`, logcat tag `DOTNET`), so device checks are read from the
  PC instead of screenshots.

**Tests:** `dotnet test src/Paperbunkr.Mobile.Core.Tests --filter "...Library|...Progress|...Direction"` → **46/46**;
`dotnet test src/Paperbunkr.Mobile.Tests` → **19/19** (navigation, back button, tokens/lint, library add/duplicate/cancel,
lost access + find again, both relink answers, remove with deferred row removal, startup reconcile, question auto-decline,
and a rendered check that an unreachable row shows "Find file again" in place of "Open").

**On the phone (Galaxy S20 FE, Android 13), Debug build with assemblies embedded (`-p:EmbedAssembliesIntoApk=true`, so a
USB drop can't leave a half-deployed app; the cable dropped three times during the session).** Test comics generated in the
session scratchpad (`paperbunkr-test-1/2/3.cbz`, 12/6/8 pages of numbered JPEGs) and pushed to `/sdcard/Download`; only those
were ever deleted. The user also added two of their own comics (a 78-page 8.2 MB and a 36-page CBZ from a comic app's local
downloads folder); they were only read.
- **Pick:** both of the user's comics and the test comics added; the catalog has page count and ComicInfo labels. Grant per
  `dumpsys activity permissions`: `persistable=0x3` offered, **`persisted=0x1` (read only) kept**.
- **Read:** "Opened ...: 36 pages, left to right, page 1 is 1408 KB" for a real comic; test comics likewise.
- **Force-stop + relaunch:** `am force-stop`, process gone, grant still `persisted=0x1`; relaunched as a new process and
  both real comics opened again.
- **Lost access (rule 4):** test file deleted with `adb shell rm` → Open → "Paperbunkr can't reach “Paperbunkr Test #2” any
  more. Use “Find file again” to point it at the file. Your place is kept."
- **Remove (rule 5):** "Removed ... The file itself wasn't touched." The persisted grant went to `persisted=0x0`.
- **Relink, different file declined (rule 3b, no):** Find file again → a different comic → question → "Keep the old link" →
  "Nothing changed."; the picked file's grant `persisted=0x0`.
- **Relink, same file (rule 3a):** Find file again → a byte-identical copy under a new name → "Found “Paperbunkr Test #2”
  again."; same entry ID (`bd2dbe13`), source now the copy, old grant `persisted=0x0`, new `persisted=0x1`.
- **Re-adding a file that is already an entry under the same reference (rule 1):** covered by tests; on the phone the same
  document returned two different URIs via different picker routes (`raw:/storage/...` from the Downloads shortcut,
  `msf:<id>` from the media-store view). Different references for one file are why the fingerprint check (rule 2) matters.
- **Startup reconcile:** "startup: 4 entries, released 0 unused file grants" (nothing in use released).
- No entries in the crash buffer at any point.

**Design note for Step 6 (user feedback, not a bug):** with a row's file unreachable, the user saw "Find file again" but
tapped Remove and re-added the file, twice. The rendered row was correct (test above). The cover grid should make finding the
file again the obvious action (explain the state on the card; keep Remove out of the main path).

**Not verified yet:** survival across a **reboot**; revoking a grant by clearing the providing app's data (not done: it would
wipe another app's data on the user's phone); a **non-local provider** such as Google Drive (the non-seekable temp-copy
path); whether local documents actually take the seekable path (no temp copy) is inferred from the API, not observed; the
Android grant cap (`TakePersistableUriPermission` failing) can't be triggered without 512 grants.

## Step 6: Library screen

**Skills read for this step:** `avalonia-mvvm`, `avalonia-xaml`, `avalonia-data-templates`, `avalonia-pro-max/accessibility`
(plus `layout-patterns` and `review-checklist` from Step 4) and `paperbunkr-design-language`.

**Files:** new `src/Paperbunkr.Mobile/Views/LibraryView.axaml(.cs)`, `ViewModels/ComicTileViewModel.cs`, `Services/ThumbnailCache.cs`,
`Controls/CoverImage.cs`, `Controls/AspectRatioBox.cs`; rewritten `ViewModels/LibraryViewModel.cs` (the Step 5 list is gone);
`MainView.axaml` now hosts `LibraryView`; `MobileControls.axaml` gained `Button.coverTile` and `Border.coverScrim`; `MobileTokens.axaml`
gained `PbCoverScrimColor/Brush` and `PbIconMoreGeometry`. Core: `LibraryService.ReadCoverAsync` (first page in CE order, no change to
last-used direction or progress, still records lost access). Tests: `src/Paperbunkr.Mobile.Tests/FakePlatformStorage.cs` (split out),
`LibraryViewModelTests.cs` rewritten; Core gained two cover tests.

**What it does:**
- **Grid:** a virtualised list of rows (`ScrollViewer` > `ItemsControl` with `VirtualizingStackPanel`), each row a one-row `UniformGrid`
  padded with filler cells so every cover keeps one width. Columns = max(2, floor((width + 12) / (112 + 12))): 3 in phone portrait,
  6-7 in landscape, 9 on a 1200 dp tablet. Covers are 2:3 (`AspectRatioBox`). Built-in controls only, so no new package
  (`ItemsRepeater` is a separate package in Avalonia 12).
- **Thumbnails:** first page in CE order via `ReadCoverAsync`, decoded straight to 360 px wide with `Bitmap.DecodeToWidth` and saved as
  JPEG (quality 85, `JpegBitmapEncoderOptions`) to `cache/thumbs/<id>.jpg`, one at a time on a background queue. The folder is kept
  under a byte budget by deleting the least recently used files (write time bumped on use, since Android mounts data without access
  times). Both numbers are `// provisional, replace with measured value (evidence log Step 10)`: **32 MiB** and **360 px**.
  Decoded bitmaps belong to each `CoverImage` on screen (decoded off the UI thread, disposed when the control leaves the tree), so
  with virtualisation only the visible covers hold bitmaps.
- **Tile states:** loading and failed show the title on a `PbSurface3` placeholder; ready shows the cover; unreachable dims the cover
  with a scrim **and** says "Can't reach this file" on it (not colour alone), with a primary "Find file again" under it. Remove and a
  second "Find file again" live in each tile's "More" (⋯) menu, following the Step 5 feedback that Remove was the tempting tap.
- **Empty state:** headline, description ("They stay where they are."), and an Add button; the header Add hides while empty.
- **Removal** defers the collection change one dispatcher tick (CLAUDE.md detach rule). A relink to a different file invalidates
  and regenerates the thumbnail.

**Commands and results:**
- `dotnet test src/Paperbunkr.Mobile.Tests` → **30/30** (headless now renders with real Skia: `UseSkia()` +
  `UseHeadlessDrawing = false`, `Avalonia.Skia` 12.1.1 added to the test project only). New: thumbnail ready/failed, columns at 300 /
  379 / 760 / 1200 dp, last-row padding, rendered unreachable tile (buttons and on-cover text), every visible button ≥ 48 dp, only
  on-screen rows realised (60 comics → 20 rows, 3-30 covers realised at 412×915), a cover image releases its bitmap when detached,
  real JPEG encode (1200×1800 PNG → 360×540 JPEG, `FF D8` header; garbage bytes fail cleanly), LRU eviction under a budget.
- `dotnet test src/Paperbunkr.Mobile.Core.Tests` → **140/140**.
- Build of `src/Paperbunkr.Mobile` 0 warnings; Android Debug install succeeded.

**On the phone (Galaxy S20 FE, Android 13):** launched with `am start`, then screenshots taken only after a check that Paperbunkr
had window focus (`shoot.sh` in the session scratchpad), cropped below the status bar, viewed and deleted.
- Startup log: "startup: 4 entries, released 0 unused file grants"; no crash. `cache/thumbs/` held 4 JPEGs of 7-47 KB, made on
  first launch.
- **Portrait:** 3 columns, real covers for the user's two comics and the test comics, page counts, ⋯ menus.
  First look found titles squeezed to ~70 dp beside the 48 dp ⋯ button; fixed by giving the title the full tile width and putting ⋯
  on the page-count line. After the fix: full titles ("… #59", "… (2025-) #11"), the single cover in the last row keeps its width.
- **Landscape:** all four covers in one row (recorded at the time as "7 columns"; corrected in Step 10: the grid formula gives 6 for ~826 dp, 7 only if the cutout inset is smaller than assumed; not measured), content inset past the 88 px left camera cutout, long titles trimmed with an
  ellipsis.
- Rotation for the landscape check used `settings put system user_rotation 1` and was restored to the user's `0`/`0`.
- Incident, recorded for honesty: one attempt ran while the phone had silently disconnected. The settings read came back empty, the
  restore failed and left the phone locked in landscape, and the screenshots caught another app. The phone was restored to `0`/`0` by
  hand and those screenshots were deleted unopened. The guarded script exists because of this.

**Review checklist (`avalonia-pro-max/review-checklist`):** tokens only (lint: no hex outside `MobileTokens.axaml`, radii via
DynamicResource); the one transition (cover press opacity) uses `PbMotionAcknowledge` + `PbMotionEase`; type classes only; spacing
on the 4 px grid (gutters 16, tile gap 12, card padding 16); cover buttons named for screen readers ("<title>, <meta>"), icon button
named ("More actions for <title>"), cover image and placeholder text marked decorative; status line is a polite live region; titles
trimmed to 2 lines with a tooltip; unreachable state uses text, not only the dim; all visible buttons ≥ 48 dp (tested); long lists
virtualised. Deferred: light theme; TalkBack pass; large font scaling; a real tablet.

**Deviations:** the mobile shell carries one `StreamGeometry` (the ⋯ icon) instead of the desktop's FluentIcons package (size; the
design language's "FluentIcons only" rule is a desktop rule); `PbCoverScrimColor` is a new mobile token, dark on every theme because it
sits on cover art (like the desktop's `PbCoverShadeColor`); tapping a cover still shows the Step 5 "Opened ..." summary until the reader
exists (Step 7).

**Not verified:** a library big enough to need scrolling on the device (virtualisation is covered headless only); the LRU budget on
the device; thumbnail of an Android-undecodable format (JXL, DjVu) on the device; memory use (Step 10).

## Step 7: Reader screen

**Skill read:** `avalonia-input-interaction` (gesture recognizers). API checked in the Avalonia 12.1.1 assemblies: `PinchGestureRecognizer`
with `InputElement.PinchEvent` / `PinchEndedEvent` (`PinchEventArgs.Scale`, `ScaleOrigin`); `Tapped`, `DoubleTapped`. In Avalonia 12 the
`Gestures` class is internal (first build failed on it); the routed events are on `InputElement`.

**Files:** new `src/Paperbunkr.Mobile/Views/ReaderView.axaml(.cs)`, `Controls/PageView.cs`, `Controls/PageGestureModel.cs`,
`ViewModels/ReaderViewModel.cs`, `Services/PageImageCache.cs`; `INavigationService` gained `INavigationLeaving` (a popped page cleans up);
`MainViewModel.ShowAppHeader` (the title bar hides while reading); `LibraryViewModel` opens the reader through navigation; `App` routes
`IActivatableLifetime.Deactivated/Activated` (background) to the reader; `MobileTokens.axaml` gained `PbIconBackGeometry`; diagnostics
(`LibraryService.Log`, reader console lines, tag DOTNET, no titles or file names). Tests: `src/Paperbunkr.Mobile.Tests/ReaderTests.cs`
(`Microsoft.Extensions.TimeProvider.Testing` 10.10.0 added, same version as the repo).

**Behaviour:**
- One page at a time, fitted to the screen (`PageGestureModel`: fit, zoom 1x-5x around a point, pan clamped to the page, edges).
- Tap zones: outer thirds turn, centre toggles the chrome; a single tap waits 250 ms so it doesn't also fire on the first tap of a double
  tap. Swipe: ≥ 48 dp, mostly horizontal; finger right-to-left asks for the page on the right. `Turn(side)` maps right = next for
  left-to-right and right = previous for right-to-left; page order never changes.
- Zoom: pinch around the fingers, double tap fit ↔ 2x. While zoomed, edge taps don't turn and a swipe only turns if that edge of the page
  was showing when the drag began; otherwise the drag pans. Zooming past 1:1 requests a sharper decode (up to 2.5x screen size).
- Chrome: back, title, page "n / N", a "Left to right" / "Right to left" button that stores the per-comic choice and makes it the
  last-used direction (Step 3 rules).
- Per-page errors: "This page's image format isn't supported on this device." / "This page couldn't be read. The file may be damaged.",
  with turning still possible.
- Bitmaps: the current page and one either side, decoded off the UI thread to screen size (fit by width on a portrait screen, by height
  on a landscape one); pages leaving the window are disposed. Found by the tests: during fast turns a page could leave the window while
  its decode was running, so a 4th bitmap briefly existed. Fixed so queued decodes of departed pages are skipped, a finished one is
  disposed on the worker thread at once, and decodes run one at a time (current page first). Ceiling: 3 held, plus at most 1 finishing.
- Progress: saved 500 ms after the last page change (`TimeProvider` timer), and at once on backgrounding and when the reader closes.
  Backgrounding also frees every bitmap; returning decodes the window again.

**Tests:** `dotnet test src/Paperbunkr.Mobile.Tests` → **50/50**, three runs in a row; `Paperbunkr.Mobile.Core.Tests` → **140/140**.
Covered: geometry (fit, zoom around a point, clamping, pan leftovers, double tap, tap thirds, swipe rules incl. zoomed edges); left-to-right
and right-to-left mapping and the first/last page stops; direction toggle persisted across a restart and made last-used; progress written
only after 500 ms of fake time and never lowering LastPageRead; backgrounding saves at once and frees every bitmap, foregrounding
re-decodes; held bitmaps ≤ 3 on every page of a 12-page comic, peak live ≤ 4 under fast turns; an undecodable page shows its message and
turning continues; back saves, closes the comic and reopening resumes the page; opening a cover from the library pushes the reader, hides
the app header, and back refreshes the cover to "Page 3 of 6"; the page control's tap and swipe decisions.

**On the phone (Galaxy S20 FE, Android 13), Debug build:** the user tried turning (taps and swipes), the chrome, double tap, pinch, pan
and back: "All worked". From the PC afterwards:
- Progress: the user's 36-page comic saved `currentPage 5, lastPageRead 5` (page 6), catalog written at 03:15.
- Direction toggle: after the user tapped the chrome button, the catalog (written 03:22) held `directionOverride: RightToLeft` for that
  comic and `lastUsedDirection: RightToLeft`. (A first check at 03:20 ran before the tap had happened and briefly looked like a failed
  save; it wasn't.)
- No crash in the crash buffer, no ANR, the process stayed up throughout (pid 8576 since the 23:23 launch).

**Deviations / notes:** the decode heuristic sizes by the screen's shorter side because a page's aspect isn't known before decoding,
so very tall webtoon pages decode taller than the screen (Step 9 checks large pages); system bars stay visible while reading (no
immersive mode yet); reader timing on the device is a Debug build and not a measurement (Step 10).

**Not verified yet:** rotation mid-comic (no test covers it yet; the activity handles orientation changes in place, so the page should stay), right-to-left
reading of a comic whose ComicInfo says so on the device, TalkBack.

## Step 8: Lifecycle and process death

**Files:** new `src/Paperbunkr.Mobile/Services/AppLifecycle.cs` (one handler for background, foreground and memory warnings; every call
idempotent); `MainActivity.cs` overrides `OnStop` → background, `OnStart` → foreground, `OnTrimMemory` → memory warning;
`App.axaml.cs` feeds the same handler from Avalonia's `IActivatableLifetime` (`Deactivated` / `Activated` with
`ActivationKind.Background`) and sets `AppLifecycle.Current`. A memory warning while visible only acts when critical (free, then decode
the window again); when hidden it frees everything. Cold start after process death opens the library (no "resume into the last comic",
which the plan doesn't require). The library itself needs nothing: every change is already written to `catalog.json` as it happens.

**Tests:** `dotnet test src/Paperbunkr.Mobile.Tests` → **53/53**. New: background (twice, as Avalonia and the activity both report it)
saves at once without waiting for the debounce and frees every bitmap, foreground decodes again, foreground when not backgrounded does
nothing; memory warnings keep the page while visible unless critical, critical frees then re-decodes the window, hidden stays freed;
lifecycle calls with the library showing are harmless.

**On the phone (Galaxy S20 FE, Android 13), Debug build, read from logcat and `catalog.json` (no screenshots):**
- Under normal use the phone sends frequent `TRIM_MEMORY_RUNNING_CRITICAL` while Paperbunkr is visible ("trim memory (hidden=False,
  critical=True)" roughly every 2-5 minutes); the app logged them and kept running.
- Home (sent with `adb shell input keyevent KEYCODE_HOME` at the user's request): "trim memory (hidden=True, ...)", then "lifecycle:
  background" twice within 0.06 s (activity + Avalonia; idempotent); the launcher became the top activity; `catalog.json` had Test #2 at
  `currentPage 4` (page 5 of 6).
- Process death: the script refused to kill if Paperbunkr was in front; `adb shell am kill com.paperbunkr.mobile` → pid 19865 gone.
  `am start -W` → `LaunchState: COLD`, `TotalTime: 2297` ms (Debug, not a measurement), new pid 9914, "startup: 4 entries, released 0
  unused file grants"; Test #2 still `currentPage 4` → the tile shows "Page 5 of 6".
- Reopening: the user tapped the Test #2 cover → "library: open bd2dbe13: 6 pages" and "reader: opened at page 5 of 6".
- Crash buffer empty for Paperbunkr after the relaunch (04:18); the check after the reopen (04:46) was cut off by a USB drop, but the
  log showed the reader opening normally, twice.

**Not run:** `adb reboot` (it restarts the user's own phone; skipped by choice). Grants survive a reboot by Android's design, but that is
not verified here. Airplane mode: the Release manifest requests no network permission at all (`aapt2 dump permissions`, Step 4), so the
app can't use the network; the Debug build used for these checks does carry `INTERNET` for the debugger.

## Step 9: Large-comic and failure sweep

**Fixtures** (generated by `make_sweep.py` in the session scratchpad, never in the repo; pushed to `/sdcard/Download` and checked byte
for byte on the phone): `paperbunkr-sweep-large.cbz` 121,557,468 bytes, 420 stored JPEG pages, mostly 2000×3000, with 800×12000 strips
(pages 50, 200, 350), 4000×3000 spreads (100, 250, 400) and 6000×9000 pages (150, 300); `-truncated` (60 % of a 20-page CBZ), `-zero`
(0 bytes), `-noimages` (ComicInfo + readme), `-renamed-png`, `-method` (pages 2-3 patched to zip method 14), `-badimages` (pages 2 and
4 random bytes).

**Fixed before the device run (found by analysis, confirmed by tests):** pages were decoded to the screen's width without knowing their
shape, so an 800×12000 strip would have become about 1080×16200 (≈70 MB). New `Paperbunkr.Mobile.Core/Imaging/ImageHeader.cs` reads the
pixel size from PNG, JPEG (SOF0-15), GIF, BMP and WebP (VP8/VP8L/VP8X) headers; `AvaloniaPageDecoder.FitSize` decodes just large enough
to fit the screen, never enlarging and rounding down (a test caught a 5 px overshoot, 147×2205 for a 2200 px screen). Thumbnails are
bounded the same way (1:3 box). The unreadable-page message now gives the archive's reason. Tests: Core 148/148 (header parsing incl.
truncated and garbage input), shell 59/59 (real PNG/JPEG headers, fit sizes, a real 400×6000 page decoding to fit).

**Broken files on the phone (user picked each; read from the log):**
- `-noimages` → "That archive has no pages Paperbunkr can show." Not added.
- `-truncated` → "That archive is damaged or incomplete." Not added.
- `-renamed-png` → "That file isn't a CBZ comic." Not added.
- `-zero` → not exercised on the device: the one remaining pick returned an existing comic ("already in your library"); Samsung's picker
  probably doesn't list a 0-byte file. Covered by Core tests (`NotAnArchive`).
- `-method` and `-badimages` → added (5 pages each). Opening `-method`: "reader: page 2 Unreadable: This page is compressed in a way
  Paperbunkr can't open yet (zip method 14)." (and page 3), shown on the page with "Tap the sides or swipe to keep reading."
- `-large` → added as "Paperbunkr Sweep #Large", 420 pages, in under 8 s (fingerprinting reads 1 MiB + 64 KiB of the 121 MB file).
- Every add round-tripped through the system picker (logged as background/foreground pairs); `cache/tmp` stayed empty; no crash.
- The large comic first opened **right to left**: the user's last manual choice carried over to a comic whose ComicInfo says nothing
  (Step 3 rule working as designed).

**Bug found on the device: the reader ignored taps beside a narrow page or on an error page.** The automated run (adb taps on the right
third, at the user's request, with a focus check before every batch) turned pages 6 → 51 and then stopped: page 51 is a fitted
800×12000 strip, drawn ~146 px wide in the middle. `PageView` drew only the page, and Avalonia hit-tests only what a control draws, so
taps beside it reached nothing. The same bug trapped the user on the `-method` comic's page 2: an undecodable page has no image, so
the whole screen ignored taps and swipes, contradicting its own message. Fix: `PageView.Render` first fills its whole bounds with a
transparent brush. Test `The_whole_page_view_takes_taps_even_beside_a_narrow_page` hit-tests the empty sides beside a strip and on a page
with no image; verified to **fail without the fix and pass with it**. Shell tests 60/60.

**Memory while paging (before the bug stopped the run; Debug build, `dumpsys meminfo`):** start (page 6) total PSS 260,596 KB, native
heap 74,912 KB, graphics 51,956 KB; after 50 taps (page 51) 256,625 / 80,764 / 51,956 KB; the following batches (no page change)
252,558 → 229,489 KB with the native heap dropping to 7,508 KB after a collection. No growth while the run lasted. The full 420-page
series is still to do.

**Device note:** the phone's USB connection dropped repeatedly (an install failed with `XA0010` after a 15-minute build); once the
user re-authorised USB debugging, the already-built APK went on with a plain `adb install -r` in seconds.

**After the tap fix (installed 10:49), the full run** (`page_sweep.sh` in the session scratchpad: launches Paperbunkr, taps the large
comic's cover, checks the log says the 420-page comic opened, then 50 taps on the right third per batch about one per second, with a
focus check before every batch; taps were slowed from 0.45 s to ~1 s so two could not count as a double tap, which zooms and then
correctly blocks side taps; the first run's 45 turns from 50 taps were probably that):

| Page | Total PSS | Native heap | Graphics |
|---|---|---|---|
| 51 (start) | 231,028 KB | 59,448 KB | 62,232 KB |
| 101 | 256,101 KB | 70,908 KB | 62,232 KB |
| 151 | 220,248 KB | 53,752 KB | 62,232 KB |
| 201 | 240,997 KB | 54,968 KB | 62,232 KB |
| 251 | 273,871 KB | 83,116 KB | 62,232 KB |
| 301 | 244,616 KB | 60,348 KB | 62,232 KB |
| 351 | 262,973 KB | 61,532 KB | 62,232 KB |
| 401 | 252,987 KB | 77,092 KB | 62,232 KB |
| 420 (end) | 251,734 KB | 25,256 KB | 62,232 KB |

- Every batch turned exactly 50 pages, across the 800×12000 strips (200, 350), the 4000×3000 spreads and the 6000×9000 pages (150,
  300): the tap fix holds on the device, and the huge pages decode without trouble.
- Memory is bounded: total PSS stays between 220 and 274 MB with no upward trend; the native heap rises and falls with collections;
  graphics is flat. These are Debug-build figures (embedded assemblies, JIT), not measurements; Step 10 measures Release.
- `cache/tmp` was never created during the whole session: the user's local files are read through the seekable
  `OpenFileDescriptor` path with no temp copy (confirms on the device what Step 5 inferred from the API).
- During the run the phone sent 5 `TRIM_MEMORY_RUNNING_CRITICAL` and 5 moderate warnings; the app kept going.
- No crash.

**Turning past error pages (`error_pages.sh`, same guards; back key, open the comic, four taps right, read the log):**
- `-badimages`: "page 2 Unsupported: This page's image format isn't supported on this device.", "page 4 Unsupported: ...", progress
  saved through **page 5 of 5**.
- `-method`: opened at page 2 (where the user had been stuck), "page 2 Unreadable: This page is compressed in a way Paperbunkr can't
  open yet (zip method 14).", same for page 3, progress saved through **page 5 of 5**.
- No crash.

**Not verified:** the zero-byte file through the picker (see above); webtoon-style continuous reading is out of scope (a strip is fitted
whole, so it's tiny on screen; zooming works).

## Step 10: Measurement

**Device:** Samsung Galaxy S20 FE, model SM-G780G (`r8q`, Snapdragon), Android 13 / API 33, arm64-v8a, 1080×2400 px at density 420
(about 411×914 dp). The phone was in everyday use (other apps installed and running); it sends `TRIM_MEMORY_RUNNING_CRITICAL` to
foreground apps every few minutes, so memory figures are from a busy device, not a clean one.

**Build:** `dotnet publish src/Paperbunkr.Mobile.Android -c Release -f net10.0-android` (no warnings or errors). Release settings:
`RuntimeIdentifiers=android-arm64`, `PublishTrimmed=true` (default trim mode), AOT on (the .NET Android Release default; one
`libaot-<assembly>.dll.so` per assembly), `AndroidPackageFormats=aab;apk`, signed with the default debug keystore (sideload only), not
debuggable (`run-as` refused; `flags=[ HAS_CODE ALLOW_CLEAR_USER_DATA ]`). Installed over the Debug build with `adb install -r`; the
library, its 7 entries and their file grants carried over ("startup: 7 entries, released 0 unused file grants"). The build includes
the two timing log lines added for this step (`[Paperbunkr] timing: ...`): time from the open request (tap on a cover) until the first
page's bitmap is decoded and ready, and for each page turn the wait until the new page's bitmap is ready (0 when prefetched).

**Fixtures:** the user's own 36-page CBZ (real scanned pages, first page 1.4 MB JPEG) and the generated 420-page / 121.6 MB comic
(2000×3000 JPEGs, plus strips, spreads and 6000×9000 pages) from Step 9.

**Method:** `measure.sh` in the session scratchpad: launches with `am start -W` after `am force-stop`, taps inside Paperbunkr only with
a focus check before every tap, reads timings from logcat and memory from `dumpsys meminfo`.

| Measure | Result |
|---|---|
| APK size (compressed, arm64) | **22,131,606 B (21.1 MiB)**; 55.9 MB uncompressed; 435 entries |
| AAB size | **21,982,623 B (21.0 MiB)** (unsigned 21,941,829 B) |
| APK by part (compressed) | AOT images 7.21 MB · assembly store 3.89 MB · SkiaSharp 3.74 MB · classes.dex 2.57 MB · Mono runtime 1.29 MB · HarfBuzz 0.89 MB · .NET natives 0.46 MB · monodroid 0.44 MB · resources 0.45 MB |
| Installed code size | **68,115 KB (66.5 MiB)** in the app's `/data/app/.../` folder: `base.apk` 21.1 MiB + `lib/` **46,472 KB** (native libraries extracted out of the APK, so stored twice). The `oat/` folder isn't readable without root; `dumpsys diskstats` hadn't counted the app yet. App data (catalog.json ~2.5 KB) and cache (thumbnails, 7-47 KB each) not measurable on a non-debuggable build. |
| Cold start to library (`am start -W` TotalTime, force-stop first) | 1,771 · 1,095 · 1,050 · 990 · 988 ms → **median 1,050 ms**, worst 1,771 (first run); first start right after install 2,252 ms |
| Time to first page, user's 36-page comic | 457 · 298 · 317 ms → **median 317 ms** |
| Time to first page, large comic (2000×3000) | 289 · 402 · 458 ms → **median 402 ms** |
| Page turns at reading pace (~1 s), 50 turns | wait until ready: **median 1.0 ms**, p90 1.2 ms, **worst 4.8 ms**; all 50 already decoded (prefetched) |
| Fast page turns (~0.35 s), 20 turns | 0.3-1.3 ms each: prefetch kept up even at about three turns a second |
| Memory, library after a cold start | total PSS 186,885 KB, native heap 45,168 KB, graphics 62,232 KB |
| Memory while reading the 36-page comic | total PSS 216,727 KB, native heap 72,360 KB, graphics 41,680 KB |
| Memory over 10 minutes of reading (a turn every 6 s, large comic) | total PSS by minute: 263,029 · 253,037 · 253,985 · 218,199 · 226,907 · 222,067 · 224,959 · 230,087 · 221,750 · 230,545 · 231,750 KB; native heap 107 MB → 33-42 MB after a collection at minute 3; graphics flat at 51,956 KB. **No growth.** |

**Cache numbers set from these measurements (were provisional):**
- `ThumbnailCache.BudgetBytes` = **32 MiB** (unchanged value, now justified): real thumbnails at 360 px measured 7-47 KB on the phone, so
  32 MiB holds about 700 covers at the largest measured size and over 1,500 at the average, against the 500-entry library used in Step 3,
  for a negligible share of storage.
- `ThumbnailCache.ThumbnailWidth` = **360 px** (unchanged value, now justified): portrait tiles are about 118 dp = 310 px on this phone,
  landscape tiles 106-126 dp = 280-330 px, so 360 px is sharp in both with at least ~9 % headroom.
- Decode limits: pages decode to fit the screen (Step 9) and the reader keeps 3 decoded pages; first pages appear in 0.3-0.46 s and
  turns never waited more than 5 ms, even at three turns a second, so the window of 3 is enough and isn't enlarged. The zoom "detail"
  decode cap (2.5× screen size) was **not** exercised by these runs and is left as is.
- Renamed `ProvisionalBudgetBytes`/`ProvisionalThumbnailWidth` to `BudgetBytes`/`ThumbnailWidth`; tests 60/60 and 148/148 after the change.

**Findings and follow-ups (not acted on):**
- **Installed size:** Android extracted the native libraries (46.5 MB) out of the APK, so they sit on the device twice. Storing them
  uncompressed in the APK and not extracting them (`extractNativeLibs=false`, supported since Android 6) would roughly drop the `lib/`
  copy, at the cost of a larger download. Worth measuring next.
- **Release still ships previewer support:** `Avalonia.DesignerSupport`, `Avalonia.Remote.Protocol` and with them `System.Net.Sockets` /
  `NameResolution` (Step 4 note) are AOT-compiled into the APK; removing them is a size candidate.
- **PSS is dominated by the runtime, Skia and GPU surfaces** (~187 MB at the library before any comic is open; graphics 42-62 MB), not by
  page bitmaps; the 3-page window adds tens of MB at most.
- **Not measured:** render time per frame (turn timings stop when the bitmap is ready, not when the frame is on screen); input latency
  from the touch to the command; the detail decode while zoomed; a TalkBack pass; a second device; trim mode `full`.

**Limits:** one phone, one session; the phone was in normal use and under memory pressure; timings are wall-clock from app logs; the
debug-keystore Release build is representative of a store build's code but was not signed or optimised for the store.
