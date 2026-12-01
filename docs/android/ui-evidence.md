# Android UI: evidence log

Plan: [2026-11-18-android-ui-plan.md](../superpowers/specs/2026-11-18-android-ui-plan.md) ·
Design: [2026-11-18-android-ui-design.md](../superpowers/specs/2026-11-18-android-ui-design.md) ·
Foundation log: [foundation-evidence.md](foundation-evidence.md)

What was run, what it returned (pass counts, measured numbers), each CE parity check, each deliberate deviation, and what was
**not** verified. Append per step.

## Slice 1 status

| Step | State |
|---|---|
| 1.1 SQLite store and schema | Done. Core tests pass (see Tests). Size measured (see Measurements). |
| 1.2 `LibraryService` on the store, `catalog.json` import | Done. Tested on a copy of the phone's catalog, then on the phone: PHONE_IMPORT |
| 1.3 Palettes, theme switching, icons | Done. Lint and renders in both palettes. Phone: PHONE_THEME |
| 1.4 Control families | Done. Tests and review checklist; phone look: PHONE_SHEET |
| 1.5 Tab shell and navigation | Done. Headless tests; phone back gesture: PHONE_BACK |
| 1.6 Settings | Done. Headless tests; phone pass: PHONE_SETTINGS; TalkBack: TALKBACK |

## How this slice was built (provenance)

Most of slice 1 was first drafted on 2026-11-18 between 14:00 and 15:21 by a **Codex** run in the same checkout (the user
confirmed it). Codex also started this file. This session reviewed that draft, kept what matched the plan and rewrote the rest;
Codex was stopped at the user's request before this session resumed. What happened to each part:

| Part | Codex draft | Outcome |
|---|---|---|
| `Data/Migrations.cs` v1 schema | 7 tables, WAL, forward-only runner, `user_version` in the migration's transaction | **Kept**, with fixes: `ReadingEvents.ItemType` INTEGER and `PagesRead`/`ActiveSeconds` nullable (the desktop's `int?`; `ReadingEventRecorder.UpdateSessionPages` finds the open session by that null); indexes `IX_Comics_SourceReference` and `IX_Comics_Fingerprint` for identity rules 1 and 2 at 5,000 comics |
| `Data/Database.cs` | open, WAL, preserve on failure | **Rewritten in part**: one lock (`SyncRoot`) around the single connection (the library, the reader's progress writes and Settings reach it from different threads); no shared cache; preserved file named `library.corrupt-<yyyyMMdd-HHmmss>.db` as the plan says (Codex: `library.db.corrupt-…db`); `PreservedPath` |
| `Data/ComicRepository.cs`, `SettingsRepository.cs` | parameterised SQL | **Kept**, locked; `SaveAll` (one transaction), typed `GetBool`/`GetEnum`; `FitOverride` is now the `FitMode` enum (CE numbering) instead of `int?` |
| `Data/CatalogJsonImporter.cs` | own JSON parse, transaction, rename | **Rewritten**: reads through `CatalogStore.Read()` (a non-destructive read added for it), never moves or renames a bad file, writes `HasEverAdded` in the import transaction, never overwrites an existing `catalog.v1.imported.json`, test seam for a crash mid-import |
| `LibraryService` | second constructor over SQLite, `catalog.json` constructor kept | **Rewritten**: one constructor over the database (the plan: "replace `CatalogStore`/`Catalog` with the repositories"); every public method and result type kept; `ImportResult` exposed so the app can log the count (Codex logged it from the constructor before `Log` could be set, so the line could never appear) |
| Package versions | `Microsoft.Data.Sqlite` 10.0.15 + `SQLitePCLRaw.bundle_e_sqlite3` **3.0.5** | **Changed** the bundle to **2.1.13** (see 1.1) |
| `MobileTokens.axaml` | Dark/Light dictionaries | **Kept** the structure and values except: light danger `#9D4E4E` (the desktop's own derivation, Codex had `#B3261E`), dark primary text `#241505` (the desktop's), `PbOnScrimText`, full motion and size tokens, type tokens rescalable |
| FluentIcons package + `fi:SymbolIcon` in views | added to the csproj | **Dropped** after measuring (see 1.3); copied paths instead |
| `MobileControls.axaml` families | 48 dp on the visible control | **Rewritten**: desktop-sized chrome inside a 48 dp hit area (the design's rule), Acknowledge/Reveal motion, reduced motion |
| `ModalContentControl`, `BottomSheet`, `ConfirmCard` | back via the navigation service, deferred close | **Kept** the idea; fixed: back registration dropped on detach, `:open` reveal, navigation found automatically |
| `NavigationService` tabs/overlay | per-tab stacks, overlay, re-tap | **Kept**; fixed: a replaced reader overlay is now left (`OnLeaving`); pages can claim back (`IBackHandler`); `PopToRoot`'s always-true condition |
| `ThemeService` | System/Light/Dark | **Kept**; uses `SettingKeys`, raises `Changed` |
| Welcome | single "Pick a comic" | **Kept** the behaviour, view rebuilt on the families |
| Settings | chips for every choice, About said "SQLitePCLRaw (MIT)" | **Rewritten**: rows + a bottom sheet per choice, confirm card for clearing thumbnails, licences checked per package (SQLitePCLRaw is Apache-2.0) |

Codex's own entries in this file (written before this session's work) said no tests were run, the phone wasn't reached and
`catalog.json` wasn't touched. They are replaced by this log.

## Step 1.1: SQLite store and schema

**Package survey (nuget.org, 2026-11-18):**

| Package | Latest stable | Chosen | Why |
|---|---|---|---|
| Microsoft.Data.Sqlite | 11.0.0 (published 2026-11-10), 10.0.15 (2026-11-10) | **10.0.15** | Newest servicing release of the .NET 10 line the app targets, same line as the desktop's EF Core 10.0.11. 11.0.0 requires `Microsoft.Data.Sqlite.Core` 11. |
| SQLitePCLRaw.bundle_e_sqlite3 | 3.0.5 (2026-07-27), 2.1.13 (2026-08-13) | **2.1.13** | The exact version Microsoft.Data.Sqlite 10.0.15's nuspec declares. 3.x is the major line Microsoft.Data.Sqlite 11 moved to; 10.0.15 wasn't built against it. |

**Schema v1** (`Data/Migrations.cs`): `Comics` (every foundation `CatalogEntry` field, plus SeriesId, FolderId, Volume, Year,
Publisher, Format, FitOverride, LastReadTimeUtc), `Series`, `Folders`, `Lists`, `ListItems`, `ReadingEvents` (the desktop
`ReadingEvent` shape), `Settings`. Foreign keys on, WAL, `busy_timeout` 5 s.

**CE / desktop checks:** `ReadingEvent` shape checked against `src/Paperbunkr.Data/Entities/ReadingEvent.cs` (ItemType enum,
`int?` PagesRead/ActiveSeconds, SeriesId, Publisher, PrimaryGenre, SeriesTitle, ItemLabel, HiddenFromHistory). `FitMode` uses
CE's `ImageFitMode` numbers (`ComicRack.Engine/Display/ImageFitMode.cs`: Original 0, Fit 1, FitWidth 2).
**Deviation:** `ReadingEvents.ItemId` is the mobile comic's GUID (the desktop's is an int key).

**Trim/AOT:** Mobile.Core stays `IsTrimmable` + `IsAotCompatible`; `dotnet build` reports 0 warnings with the trim analyzers on.
Release publish: TRIM_WARNINGS

## Step 1.2: `LibraryService` on the store; `catalog.json` import

First launch with `catalog.json` and an empty database: every entry and the last-used direction are written in one transaction,
with a marker in `Settings`; only after the commit is the file renamed `catalog.v1.imported.json`. Any failure before the commit
leaves the database empty and the file byte-for-byte as it was, and the next start retries. A crash between the commit and the
rename is finished on the next start (rename only, no duplicate rows). An existing `catalog.v1.imported.json` is never overwritten.
`LastUsedDirection` moved to `Settings`. `ReconcileGrantsAsync` runs off the database entries (unchanged method).

**Pulled-copy test:** PULLED_COPY

**On the phone:** PHONE_IMPORT_DETAIL

## Step 1.3: palettes, theme switching, icons

**Palettes.** Dark = the desktop's default tokens (`AppTokens.axaml`); Light = Daylight (`Assets/Skins/daylight/theme.json`):
bg/surface1 `#F7F3EC`, chrome/surface2 `#FDFBF8`, surface0 `#EDE7DA`, surface3 `#FFFFFF`, border `#E2DBCB`, text `#2A2620`,
muted `#6B6357`, faint `#948C7C`, accent `#985A27`, accentText `#8A5322`, accentSoft `#29985A27`, badge `#D19A3D`, badgeText
`#241505`, success `#3E7A56`.
- **Danger, light:** Daylight authors none. The desktop derives it (`ThemeVocabulary.DeriveDanger`: `#D96C6C` darkened by
  `ThemeColorMath.AdjustForContrast` to 4.5:1 on the canvas); recomputed with the same algorithm: **`#9D4E4E`**, 5.23:1 on
  `#F7F3EC`. Soft = alpha `0x2E`.
- **Cover scrim, light:** the desktop keeps scrims over cover art dark on every theme (`PbCoverShadeColor` is one value), so the
  mobile `PbCoverScrimColor` stays `#D90A0B0D` in both; new `PbOnScrimText` (`#ECE7DB` in both) for text on it (the library's
  "Can't reach this file" would otherwise be dark-on-dark in the light theme).
- **Text on accent:** dark = the desktop's `PbButtonPrimaryForeground` (badge text `#241505`, 5.61:1). **Deviation (light):** the
  desktop uses Daylight's `#241505` on `#985A27`, which is 3.23:1 (below AA); mobile uses white, 5.49:1 on the accent, 5.78:1 on
  danger.
- **Contrast (WCAG formula):** light text 13.6:1, muted 5.35:1 (5.92 on white, 4.8 on surface0), accent text 5.68:1, success
  4.6:1; faint 3.01:1 so it is used only for chevrons and dividers. Dark unchanged from the foundation (text 16.0, muted 8.8).
- Fluent's own controls (the check box) take the accent from Fluent's palettes: `App.ApplyAccentToFluent` sets each palette's
  accent from `PbAccentColor`, so no second colour source exists.
- The reader's chrome now sits on `PbSurface2` with a border (the desktop reader's chrome is themed the same way), not on the
  scrim, so it reads in both palettes.

**Theme switching.** `ThemeService` (System / Light / Dark in `Settings`) sets `Application.RequestedThemeVariant`; System =
`ThemeVariant.Default`, which follows the platform. The shell sets the system-bar colour from `PbSurface1` on every theme change
(Avalonia picks light or dark bar icons from it). The Android window background before the first frame is `values` /
`values-night` `pb_surface1` with a DayNight parent theme.

**Font size.** Avalonia.Android 12.1.1 has no reference to `FontScale` or `ScaledDensity` (searched the assembly), so it doesn't
apply Android's font size. The head passes `Configuration.FontScale` at start, on resume and on every configuration change;
`FontScale.Apply` sets the `PbFontSize*` tokens to the desktop scale × that factor (the type classes read them with
DynamicResource). At 1.0 they are exactly 10/11/12/13/15/18/22. Phone: PHONE_FONT

**Icons.** 21 roles (25 paths: home, library, list and insights also filled for the selected tab) copied from
`@fluentui/svg-icons` 1.1.346 (Microsoft, MIT) into `Styles/MobileIcons.axaml`, choosing the symbol the desktop uses for the same
job (`ThemeIconRegistry`: Home, Library, DataHistogram; reader fit icons from `ReaderScreen.axaml`; `ArrowFit` stands in for the
desktop reader's `AutoFit`, which has no SVG of that name). Drawn by `Controls/PbIcon` in the 24×24 design box (a `PathIcon`
would stretch each glyph to its own bounds). **FluentIcons package cost:** FLUENTICONS

## Step 1.4: control families

`Styles/MobileControls.axaml`: primary, secondary, ghost, danger, icon button, filter chip, list row, tab bar item, cover tile,
card, bottom sheet, confirm card. A family button is a transparent hit-tested panel of at least 48 dp around the visible chrome:
28 dp (secondary, ghost, chip; a 28 dp square for icon buttons), 40 dp for the primary and danger main actions. Radii from tokens.
Press = Acknowledge (colour 90 ms; `scale(0.97)` on buttons and chips, colour only on rows and tab items). Sheets and confirm
cards = Reveal (fade 180 ms + rise 20 / 4 dp on `PbMotionEase`; close is instant), focus moves in and cycles, back closes them
through the navigation service, closing from a button inside is deferred one tick. Android "Remove animations" →
`MotionPolicy.Reduced` → `.motionReduced` on the shell → no movement, fades only.

**Review checklist** (`avalonia-pro-max/review-checklist`), over MainView, Welcome, Settings, the sheet and the confirm card:
tokens only (lint); both palettes for every key (lint); contrast above; one accent; one theme (Fluent); shared families only; icon
buttons 48 dp with names (lint); destructive/expensive action confirmed (clear thumbnails); all transitions eased, press ≤ 150 ms,
no layout animation, reduced motion tested; headings on screen titles and sections; live regions on status text; one scroll per
view; one icon family, square, token-coloured; compiled bindings on. Found and fixed by the renders: a blue Fluent check box in
the light theme, a keyboard focus box drawn when a modal opened by a tap, section headings 4 px off the row text. Not met / not
checked: disabled state uses opacity 0.45 (the desktop uses the accent at alpha 0x66, a colour token); high contrast; DPI other
than the phone's.

**Phone look:** PHONE_SHEET_DETAIL

## Step 1.5: tab shell and navigation

`NavigationService`: per-tab stacks, `SelectTab` (re-tap: the page scrolls to its top if it can, else the tab pops to its main
screen), the modal layer (reader overlay; registered sheets/confirm cards), back order sheet → reader → the page's own claim
(search/selection, `IBackHandler`) → tab stack → unhandled (Android leaves the app). A reader opened over a reader leaves the first
(`OnLeaving`: progress flushed, archive and bitmaps released). `MainViewModel`: tab items (Library only in slice 1, so the bar is
hidden), header with the tab's title and the Settings gear, bar hidden in the reader and on Welcome. `App` picks Welcome when the
library is empty and nothing was ever added, else Library.

**Phone:** PHONE_BACK_DETAIL

## Step 1.6: Settings

Appearance (theme), Reader (default direction, default fit, page-turn animation, keep screen on), Storage (thumbnail size on disk
of the 32 MB budget; clear, behind a confirm card), About (installed version from the package; licences). Library folders arrive
in slice 2.

**Defaults (CE checks):** direction left to right (CE `DisplayWorkspace.RightToLeftReading` default false); fit width (CE
`BookPageLayout.cs:76` `PageDisplayMode = ImageFitMode.FitWidth`); page turn Slide (**deviation**: CE's default effect is Fade,
`DisplayWorkspace.cs:238`; the design picked Slide); keep screen on = on (design §5 Reader).

**Takes effect:** theme now (tested and on the phone); clear thumbnails now (deletes the files under the cache's lock, resets the
tiles, covers are made again). Direction, fit, page turn and keep-screen-on are stored now and read by the reader in slice 3
(steps 3.1/3.2 add fit modes, page-turn animation and the reader window); slice 1 does not change reading.

**Licences** (from each package's nuspec in the NuGet cache): Avalonia, Avalonia.Android, Avalonia.Themes.Fluent, Avalonia.Skia
MIT; SkiaSharp 3.119.x MIT; HarfBuzzSharp MIT; CommunityToolkit.Mvvm 8.4.2 MIT; Microsoft.Data.Sqlite 10.0.15 MIT;
SQLitePCLRaw 2.1.13 (bundle, core, lib, provider) **Apache-2.0**; SQLite public domain; Xamarin.AndroidX.* "MIT AND Apache-2.0";
Fluent UI System Icons MIT.

## Tests

TESTS

## Measurements

MEASUREMENTS

## TalkBack

TALKBACK_DETAIL

## Not verified

NOT_VERIFIED
