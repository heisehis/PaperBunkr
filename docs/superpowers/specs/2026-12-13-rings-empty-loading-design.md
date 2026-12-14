# Rings, empty states, loading states

## Background

Part of the app-wide redesign. Design reference: `side-session-notes/.../rings-mock.html` (also published privately). Where the mock and this document differ, this document wins.

Facts from the code (2026-12-13): `FocusRingAdorner` (app-wide focus ring, see CLAUDE.md), a lasting selection ring on covers, `ProgressRing` and `ProgressArcRing`, glow rings with a user glow-tier setting;
`EmptyIllustration` has five line drawings (Stack, List, Timeline, Calendar, Bookmark) used on seven views while about 45 other places write their own empty text; about 70 `ProgressBar`/indicator uses with no common style.

## Decisions (user, 2026-12-13, all as recommended)

1. One shared empty/error state component: illustration, title, one line saying why, one action; illustrations grow from five to about ten (Search, Folder, Offline, Cover, Done, Warning); load failures (connectors, remote library) use it with Retry.
2. Loading: shape-matched skeleton placeholders with a shimmer (ambient role, static under Reduced motion), with the existing placeholder cover art on covers, instead of bare spinners.
3. Theme ring styles: a theme may change how focus, selection and progress rings look (glow, double offset, pixel, dashed with corner marks, outline, hard shadow); it cannot remove a ring or drop it below 3:1 contrast; high-contrast themes ignore ring styles.
4. One `PbProgress` token for every progress bar, ring and arc, defaulting to the Longbox gold, retunable by themes. **This changes the colour of any progress that uses the accent today.**

## Design

- `EmptyState` control (`Controls/EmptyState.cs`): `Kind`, `Title`, `Reason`, `ActionText`, `ActionCommand`, `IsError`. Replaces the ad-hoc texts view by view; `EmptyIllustration` gains the new kinds and takes its stroke weight from `personality.iconWeight`.
- `Skeleton` family (`Styles/Primitives.axaml`): `skeletonCover`, `skeletonLine`; shimmer is an Opacity-only layer (no BoxShadow animation), animated only when `MotionPolicy.AllowsContinuous()`.
- Rings: ring style is a resource set (`PbRingStyle*`) applied by `FocusRingAdorner`, the selected-cover ring and the arc controls; the 3:1 floor is checked in `ThemeBuiltInContrastTests` and clamped by the resolver for packages.
- Progress: `PbProgressBrush` / `PbProgressTrackBrush` tokens in `AppTokens.axaml` and `ThemeVocabulary` (`progress.fill`, derived from `badge.background` by default so existing themes inherit gold); bars use a `progressBar` family (segmented for Arcade and Matrix via the theme).
- The focus ring behaviour in CLAUDE.md (adorner, clip handling, `FocusAdorner` null rule) is unchanged.

## Files

`Controls/EmptyIllustration.cs`, new `Controls/EmptyState.cs`, `Controls/FocusRingAdorner.cs`, `Controls/ProgressRing.cs`, `Controls/ProgressArcRing.cs`, `Styles/AppTokens.axaml`, `Styles/Primitives.axaml`, `Styles/Controls.axaml`,
`Theming/ThemeVocabulary.cs`, every view with an ad-hoc empty message (about 45), every `ProgressBar` (about 70). Collision: most screens belong to other sessions; roll out per screen after their builds.

## Testing

Resolver tests for ring-style fallback and the 3:1 clamp; view model tests for empty-state wording per condition; headless renders of every ring state, empty kind and the skeleton in default, Daylight and a tier-A theme and Reduced; focus ring renders in `FocusRingRenderTests`; lint set (no BoxShadowsTransition, motion tokens).

## Parity checklist (all not built)

| # | Mock element | App implementation | Status |
|---|---|---|---|
| 1 | Focus ring per theme | `FocusRingAdorner` + ring style | not built (focus state not visible in the static render) |
| 2 | Selection ring per theme | selected-cover ring | not built |
| 3 | Progress bar, ring, arc in one colour, per-theme form | `PbProgress`, bar and arc controls | not built |
| 4 | Six empty kinds + error with Retry | `EmptyState` | not built |
| 5 | Skeleton grid with shimmer | `Skeleton` family | not built |

Differences from the mock: sample data; icons drawn for the mock (first five reuse the app's current geometry, the new five are placeholders to redraw); rings are CSS here; checked only in headless Chrome (Default, Arcade, Blueprint);
Newsprint, Matrix and Screentone were rendered but not looked at.
