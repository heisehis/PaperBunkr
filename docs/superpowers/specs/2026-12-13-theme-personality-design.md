# Theme personality

## Background

The user, after the Library "Longbox" redesign: themes "just feel like changing the colour, with less dynamic". Selecting a theme should change
the app's structure and feel. Audit rating 3/10 (`side-session-notes/.../app-wide-inventory.md`). Design reference, a private interactive mock
(six themes, Library plus Edit collection dialog, compare, reduced motion): https://claude.ai/artifact/GweqBrvn6fwkZXhm5mgHsz.
Where the mock and this document differ, this document wins. Mock fonts, palettes (Blueprint, Newsprint accent) and cover art are stand-ins.

Decisions (user, 2026-12-13, all as recommended unless noted): eight axes; three tiers; fixed presets, not free layouts; the user's
Personalize settings win over the theme; at most one static ambient layer per theme; additive schema; goldens unchanged by default; no theme
renamed, merged or removed; a theme may move the nav rail to a top strip (user: "Yes, allow it").

## Goals

1. A theme changes shape, density, type, motion, ambient, icon weight, cover framing and chrome, not only colour.
2. Every value is a `theme.json` field whose default equals today's look, so built-ins that set nothing do not change (goldens hold).
3. Third-party `.crpck` themes can use the same fields. Nothing in a package runs or fetches.
4. The 12 `XamlConsistencyLintTests` rules, the 1366×768 minimum, Reduced motion and the high-contrast themes keep working.

## The eight axes (`personality` block, per family or per variant)

| Axis | Field | Presets / values | Consumed by |
|---|---|---|---|
| Shape | `metrics.*` (exists) plus `personality.shape`: `border` (hairline, rule, double, dashed, thick), `shadow` (soft, hard, glow, none), `frame` for dialogs | enums | `PbBorderStyle*`, `PbShadow*` resources read by `Border.card`, `DialogCard`, covers |
| Density | `personality.grid`: `columns` (6, 8, 10), `rowGap` | enums | library grids, bounded by the user's Density setting |
| Type | `typography.*` (exists) plus `caps` (none, upper, lower), `tracking` | per role | `Typography.axaml` classes |
| Motion | `personality.motion.character`: spring, linear, stepped, slam, draw | picks token set | `MotionTokens` durations and curves; entrance keyframe |
| Ambient | `personality.ambient`: one of grain, halftone, scanlines, grid, dots, rain-columns, none, plus an image from the package | one static layer, opacity | `AmbientBackdrop`-style layer under screen content |
| Icon weight | `personality.iconWeight`: 1 to 2.6 | number | `ThemedIcon` stroke |
| Cover framing | `personality.cover`: `bare`, `mat` (paper mat + frame), `neon`, `dashed-marks`, `outline-shadow`; `artFilter`: none, grayscale, tint | enums | cover card template |
| Chrome | `personality.chrome`: `rail` (left, top), `header` (flat, ruled, masthead, hud, sheet), `stage` (flat, front-page, cabinet, drawing, terminal, panel), `dialog` (card, sheet, neon, titleblock, terminal, speech) | enums | `MainWindow` shell classes, `LibraryScreen` stage, `DialogCard` |

Fixed presets mean each value is built and tested once per screen, and a package cannot break layout.

## Tiers

- A (full): Newsprint, Arcade, Blueprint, Matrix, Screentone, Kraft.
- B (shape, type, motion, ambient): Golden Age, Crimson Ink, Risograph, Dune, Reading Room, Abyss, Tokyo Midnight, Sunset Boulevard, Canopy, Nordic Frost, Graphite.
- C (faithful, few axes): Default (the Longbox reference), Daylight, Windows 11, Color-Blind Safe, Maximum Contrast.

Matrix keeps its rain overlay as a running effect today; under this design its rain becomes the static ambient layer plus the existing
overlay stays opt-in via `Matrix rain` (unchanged).

## Precedence

Theme personality sets defaults. The user's Personalize choices (accent, corners, fonts, density) and the Motion setting override it. Reduced
motion zeroes the move tokens and stops entrance animations and any running ambient; High contrast and Maximum Contrast ignore ambient and
cover filters.

## Schema

`ThemeDocument.CurrentSchemaVersion` goes 2 to 3. A v2 document still loads (the parser accepts 2 and 3); `personality` is only valid in 3.
Unknown preset names produce a diagnostic and fall back to the default. Validation lives with `ThemeResolver`.

## Slices

1. Vocabulary and resolver: `personality` model, parser v3, defaults equal to today, diagnostics, tests (no visible change).
2. Chrome presets: rail left/top, header styles, stage styles in `MainWindow` and the Library screen (shared with the Shell slice; coordinate).
3. Cover framing, grid density, icon weight, caps/tracking.
4. Motion character and entrance, ambient layer, dialog presets.
5. Roster: write `personality` for the 22 families by tier; authoring docs in `docs/themes/`; gallery tile preview shows the preset.

## Files this will touch (collision list)

`Theming/ThemeDocument.cs`, `ThemeVocabulary.cs`, `ThemeResolver.cs`, `Theming/Runtime/ThemeSkinProjector.cs`, `ThemeRuntimeApplier.cs`,
`Styles/AppTokens.axaml`, `Styles/Controls.axaml`, `Styles/Typography.axaml`, `Views/MainWindow.axaml(.cs)`, `Controls/DialogCard.cs`,
`Controls/ThemedIcon.cs`, `Views/LibraryScreen.axaml`, every `Assets/Skins/*/theme.json`, `Preferences/AppearanceSection` and
`ThemeGalleryTile`, goldens. Several are modified by other sessions today; do not build until they finish and the user says go.

## Deviations from earlier decisions

Supersedes the "theme layouts are Home only" limit of theme system v2 for the preset axes (Home layouts stay). Arcade's existing `backOut`
keyframe is replaced by a damped settle (the lint forbids overshoot easings). Kraft, Matrix and Screentone personalities are not yet
mocked beyond the stand-ins in the mock.

## Testing

Resolver and parser tests for every axis (default equals today's look, bad preset falls back); golden resource snapshots unchanged for
built-ins until their `personality` is written, then regenerated one family at a time, filtered to the exact theory; a headless render of the
Library and one dialog at 1366×768 per tier-A theme and in Reduced; `XamlConsistencyLintTests`, `ThemeHardcodedColorLintTests`; contrast tests.
