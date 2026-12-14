# Dead-code survey: Engine and Common (2026-12-01)

Survey of the code ported from ComicRack CE (`src/Paperbunkr.Engine`, `src/Paperbunkr.Common`) to find what nothing in
Paperbunkr uses. The full per-file list of what was found (and then removed) is in
[2026-12-01-dead-code-files.md](2026-12-01-dead-code-files.md).

## Status: passes 1 and 2 done (2026-12-01)

- **Removed: 477 files, 30,587 lines.** That's the 26 never-compiled files, the 427 unreachable files, both projects'
  unused `Properties/Resources` (designer, `.resx` and 17 images), and Engine's `Global.cs`, whose
  `SystemColors`/`SystemBrushes`/`SystemPens` aliases were only used by deleted files. Also removed: both
  `<Compile Remove>` blocks, Common's `System.Resources.Extensions` package (only the image `.resx` needed it), and
  two `using` lines for namespaces that no longer exist.
- **Engine** went from 574 files / 38,851 lines to 308 / 30,397; **Common** from 320 / 35,322 to 159 / 18,172.
- **Checks:**
  - Both solutions build with 0 errors.
  - Rerunning the survey leaves only 16 unreachable types: the generated `MetronInfo.cs` wrappers (left alone on
    purpose) and `FunctionParametersEval`, a helper class inside a live file.
  - Tests that drive the engine at run time pass: Engine.Tests 4/4, Mobile.Core.Tests 175/175 (differential against
    Engine/Common), Plugins.Tests 271/271, 231 App tests on real files (archives, covers, DjVu, EPUB, FB2, MOBI, PDF,
    scanner, write-back, Explorer thumbnails, CE migration), and 394/395 Data CE-migration/import/reading-list tests.
- **Failures found during the run that this deletion did not cause** (the code involved uses nothing from Engine or
  Common). All were fixed the same day:
  - **Arc refresh self-heal.** The 2026-09-18 safety net that collapses pre-existing duplicate rows for one issue was
    lost when `ArcReadingListRefreshPlanner` was rewritten in v0.8.2. It is restored (`DuplicateRows` keeps the
    source-linked row, otherwise the earliest; the extra rows are removed without a membership announcement) and
    covered by a new test.
  - **Guided view / panel detection, failing since v0.8.2's detection queue.** Results reached the view model on a
    thread-pool thread whenever the caller had no UI synchronization context. The view's handler then threw
    "calling thread cannot access this object", and the async command swallowed the error. Now:
    - each caller switches back with `UiThread.Switch()` (`Services/UiThread.cs`) after detection;
    - the queue fills the cache through a completion callback before a request leaves its pending table, so duplicate
      requests always share one analysis, as the 2026-10-26 design requires.

    Tests written before the queue were updated to match that design: one detector at a time, so a late result is
    dropped and the next page waits; results arrive asynchronously, so smart double-click tests wait for the panels.
    The earlier guess that `3b72ce8` caused this was wrong.
- **Analyzer fix:** names used through a `using X = …` alias were invisible to the first version. The tool now binds
  them too.

## Status: pass 3 done (2026-12-01)

- **Removed: 6,185 more lines.** That's 429 unused methods in live types, 19 files whose types were only used by
  those methods (among them CE's `ComicBookNavigator`, 632 lines, and `AutomaticProgressDialog`), two unused nested
  types, and the **DynamicExpresso** package, which only the deleted `FunctionParametersEval` used (also removed from
  `THIRD-PARTY-NOTICES.md`).
- **Engine** is now 300 files / 27,729 lines and **Common** 148 / 14,657, down from 74,173 lines in total at the start
  of the day.
- **How:** `dotnet run --project tools/DeadCodeSurvey -c Release -- <repo> <out> --members` runs a member-level
  reachability pass. Its candidates are only ordinary methods. It never considers properties, fields, constructors,
  overrides, virtual or abstract methods, interface implementations, attributed or extern methods, convention names
  (`Dispose`, `GetEnumerator`, `Add`, `ShouldSerialize*`, `Reset*`, LINQ query names…), the generated or linked files,
  or any method whose name appears in a string literal anywhere in `src/`, `tools/` or `sample-plugins/`. That rules
  out the engine's by-name reflection, which only ever targets properties. `tools/DeadCodeSurvey/delete_methods.py`
  removes the reported methods by line range. It skips any method that shares a line or contains a preprocessor
  directive (none did).
- **Fixpoint:** the type and member passes were alternated until neither found anything new (three rounds). What's
  left unreachable is the 15 generated `MetronInfo` wrapper types, plus test-only code that tests depend on:
  `ComicDatabase.SaveXml` (builds the CE migration fixture), `ComicPageInfoCollection.FindByImageIndex` and
  `BookEventArgs`.
- **Checks:** both solutions build with 0 errors. Engine.Tests 4/4, Mobile.Core.Tests 175/175, Plugins.Tests 271/271,
  Data CE-migration/import/reading-list/naming tests 504/504, and 690 App tests (engine-driven file tests, scanner,
  write-back, thumbnails, CE migration, organizer, virtual tags, reader and panel suites) all pass. Two load-timing
  flakes passed on rerun: `CommandStatsTests` and the large-import healing test.
- **Next:** the larger refactors (splitting the big view models, `PaperbunkrDbContext` configurations), each with its
  own design round.

## Status: MetronInfo regenerated (2026-12-02)

- **Removed: the 15 unused XSD wrapper types** (`IdsType`, `AlternativeNameType`, `StoryType`, `PricesType`,
  `GenresType`, `TagsType`, `ArcsType`, `CharactersType`, `TeamsType`, `UniversesType`, `LocationsType`,
  `ReprintsType`, `UrlsType`, `CreditsType`, `RolesType`). `MetronInfo.cs` went from 33 types / 1,575 lines to 18 / 990.
  They were removed by regenerating the file, not by hand-trimming it.
- **How the file is generated now:** run `tools/MetronInfoSchema/Regenerate-MetronInfo.ps1`. It writes
  `src/Paperbunkr.Engine/MetronInfo.cs`, and the script does the whole job:
  1. Downloads the Metron v1.0 `MetronInfo.xsd` pinned to upstream commit `bf34c4c` (Metron-Project/metroninfo, "v1.0
     (#61)", 2024-11-22, the last change to that file), and checks its SHA-256. The schema is MIT-licensed and isn't
     vendored into the repo.
  2. Strips the schema's two `xs:assert` elements ("at most one primary `URL`/`ID`"). They are XSD 1.1 and
     validation-only, and .NET's schema reader rejects them. CE must have done the same, since the generator fails
     with them present.
  3. Types `gtinType`'s `ISBN` and `UPC` as `xs:string`. The schema leaves them untyped, so the generator would emit
     `object`, which serializes with an `xsi:type` attribute and reads back as an `XmlNode[]`. Before, the 0.7.8 write-back
     fixed this with a hand edit to the generated file. That edit now happens in the generator's input.
  4. Runs `dotnet-xscgen` 2.1.1167 (XmlSchemaClassGenerator, the version CE used), installed into a temp tool path,
     with CE's command plus `--cc-`:
     `-n cYo.Projects.ComicRack.Engine -i i --tns T:MetroninfoType=MetronInfo --cc-`. `--cc-` turns off "complex
     types for collections", and those types are exactly the 15 wrappers. `MetronInfo` already used `XmlArray` /
     `XmlArrayItem` on its collection properties, so nothing ever referenced the wrapper classes.
  5. Runs `tools/CommentStrip` over the output, which leaves only the `// <auto-generated>` marker.
- **Paperbunkr's own additions are unaffected.** `AlternativeNumber`, `CommunityRating`, `ToArray` and `TryRead`
  are in the hand-written `MetronInfo.Paperbunkr.cs`, which the script never touches.
- **Checks:**
  - Without `--cc-`, the same command reproduces CE's `MetronInfo.cs` token for token. Only formatting differs, since
    CE's copy had been reformatted to tabs and `Namespace = ""`.
  - With `--cc-`, the 18 kept types are token-identical to the previous file, apart from the reordering. Element
    names, namespaces and attributes are unchanged. The diff is large only because of whitespace (4-space generator
    indent); with `git diff -w` it is +15/−600, and the +15 is `PublisherType` and `GtinType` moving position.
  - Round-tripped (read with `TryRead`, written with `ToArray`) Metron's official v1.0 `Sample.xml`, and the same sample
    with `AlternativeNumber` and `CommunityRating` added. The output before and after is byte-identical.
  - The solution builds with 0 errors, and the survey now reports no unreachable Engine or Common types. The only
    non-live type is the test-only `BookEventArgs`.
  - Tests pass: Engine.Tests 4/4, the Data MetronInfo mapper/snapshot tests 32/32, and 90 App tests
    (`EmbeddedSyncTests`, `LibraryFolderScannerTests`, `MetadataFileWriteBackServiceTests` and the Metron preference
    tests).

## Result

| | Engine | Common | Total |
|---|---:|---:|---:|
| Files / lines today | 574 / 38,851 | 320 / 35,322 | 894 / 74,173 |
| Types | 717 | 478 | 1,195 |
| Unreachable types | 307 | 282 | 589 |
| Files where every type is unreachable | 266 files, 8,491 lines | 161 files, 17,149 lines | **427 files, 25,640 lines** |
| Never compiled (`<Compile Remove>`) | 24 files, 4,421 lines | 2 files, 95 lines | **26 files, 4,516 lines** |

So about **30,000 lines (40% of the two projects)** can go without changing what the app does. None of the 589 types is
used by tests or dev tools either.

The biggest buckets:

| Folder | Dead files | Dead lines | What it is |
|---|---:|---:|---|
| `Common/Win32/PortableDevices` | 7 | 3,736 | Windows Portable Device sync (the Sync feature is out of scope) |
| `Common/Mathematics` | 10 | 2,515 | Vector/matrix maths for CE's 3D page effects |
| `Common/Win32` | 12 | 1,978 | Win32 interop CE's WinForms UI needed |
| `Engine/Metadata/ComicBook` | 133 | 1,760 | CE's per-field metadata matcher/grouper classes not used by Paperbunkr's own smart lists |
| `Common/Drawing` + `Drawing3D` | 23 | 2,152 | GDI+ and 3D drawing helpers |
| `Common/Threading` | 8 | 1,021 | CE's thread-pool and queue helpers |
| `Common/Net` (+ `News`, `Search`) | 21 | 1,504 | CE's news feed and web search |
| `Engine/IO/Cache` | 10 | 935 | CE's image/page cache (`ImagePool`, `CacheManager`) |
| `Engine/IO/Network` | 17 | 730 | CE's WCF remote library (Paperbunkr has its own `Paperbunkr.Sharing`) |
| `Engine/Backup` | 8 | 711 | CE's backup manager (Paperbunkr has its own `BackupService`) |
| `Engine/Display` | 15 | 599 | CE's WinForms display |
| `Engine/Metadata/ComicBookStats` | 28 | 343 | CE's statistics (Paperbunkr has `StatsResolver`) |
| `Engine/DatabaseManager.cs`, `CacheManager.cs`, `ComicScanner.cs`, `ComicBookFactory.cs` | 4 | 797 | CE's database/scanner orchestration (the app uses its own scanner and EF) |

## How it was measured

`tools/DeadCodeSurvey` (a Roslyn console tool; run it with
`dotnet run --project tools/DeadCodeSurvey -c Release -- <repo> <out-dir>` after a Debug build of the solution):

1. Every project in `src/` and `tools/` is compiled with its real references: its own `bin` plus a pool of every
   third-party DLL the solution builds, the SDK's implicit global usings, and the CommunityToolkit MVVM source
   generator. After that, Data, Engine and Common compile with 0-4 errors and App with 629, nearly all
   `InitializeComponent` from the XAML compiler, which never involves engine types. Only 2-12 uses of
   engine-type names were left unresolved, against about 20,000 before these fixes.
2. Every name that could refer to an Engine/Common type or extension method is bound with the semantic model, which
   gives the exact type, not a name guess. Uses inside Engine/Common become edges of a type graph; uses anywhere else
   are roots, classed as shipped, dev tool or test. XAML `using:cYo…` prefixes count as roots too.
3. Reachability is walked from the shipped roots. Nested types keep their container alive. Types the engine creates by
   reflection count as live whenever their family's base type is live: providers registered by `ProviderFactory`,
   `XmlInfoProvider`s, `IComicBookValueMatcher` implementations and virtual-tag matchers.
4. Spot checks: types already known to be dead (`DatabaseManager`, `CacheManager`, `PortableDeviceApi`, `CrashWatchDog`)
   come out dead, and known-live ones (`ComicBook`, `SevenZipEngine`, `MobiBookSource`, the linked
   `ExtendedStringComparer` and the MOBI readers that ShellThumbnails compiles in) come out live. Ten sampled dead
   types have zero references anywhere in the repo outside Engine/Common.

## What it doesn't catch (so the real number is higher)

- **It works at type level.** A live type's unused methods aren't counted. Known examples:
  `ComicDatabase.FinalizeLoading` (which keeps `AutomaticProgressDialog` "live"), `FileBasedAccessor`'s 7-Zip-exe path,
  and `VirtualTagsCollection.RegisterSettings`. A method-level pass would find more.
- **Generated code was left alone.** `MetronInfo.cs` has unused XSD wrapper types (`IdsType`, `StoryType`, `PricesType`…).
  Regenerating the file is cleaner than trimming it by hand. (Done 2026-12-02, see "MetronInfo regenerated" above.)

## Risks and how to handle them

- **CE parity.** Deleting the port's unused code doesn't lose the reference: the originals stay in `_reference/ComicRackCE`,
  which is what the standing rule says to check against.
- **Reflection.** Covered by the family rule above. Each deletion pass must still build the whole solution and run the
  provider, matcher and migration test classes, because reflection failures show up at runtime, not compile time.
- **Linked sources.** `Common/Text/ExtendedStringComparer.cs`, `ExtendedStringComparison.cs` and the two MOBI readers are
  compiled into ShellThumbnails and Mobile.Core too. They are live and must never be deleted.
- **Shared working tree.** Do each pass on its own branch and merge it promptly. (The pre-commit version bump only
  fires on `master`.)

## Proposed passes

1. **Never-compiled files** (26 files, 4.5k lines). These aren't built at all, so deleting them is zero-risk. Delete
   them and their `<Compile Remove>` lines.
2. **Unreachable files, one area at a time** (427 files, 25.6k lines). Go in the folder order above. After each area:
   rebuild the solution, rerun `tools/DeadCodeSurvey` (newly orphaned types appear as earlier ones go), and run the
   Engine/Data provider and migration test classes.
3. **Method-level pass.** Extend the tool to report unused members of live types, then delete the obvious ones
   (`FinalizeLoading` and what only it uses, the 7-Zip-exe update path, and so on).
4. **Then the larger refactors** (splitting the big view models, `PaperbunkrDbContext` configurations). Those are design
   work, each with its own design round.
