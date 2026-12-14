# Theme personality: parity checklist

Mock: https://claude.ai/artifact/GweqBrvn6fwkZXhm5mgHsz (v2). Status values: not built / built, not seen / seen on screen. Everything is **not built** on 2026-12-13.

## Per theme (mock element, then app implementation)

| # | Theme | Mock element | App implementation | Status |
|---|---|---|---|---|
| 1 | All | Entrance per theme (rise, fade, power-on, draw, stepped, slam) | `personality.motion.character` picks keyframe; Reduced = fade/none | not built |
| 2 | All | Hover per theme (lift, hard shift, glow ring, corner marks, outline, tilt) | cover card style classes per `cover` preset | not built |
| 3 | Default | Cover-tinted glow on stage | existing stage, unchanged | not built (no change) |
| 4 | Newsprint | Top section strip with labels | `chrome.rail = top` | not built |
| 5 | Newsprint | Masthead with dateline, double rule | `header = masthead` | not built |
| 6 | Newsprint | Mounted-print cover mat + ink frame, greyscale art | `cover = mat`, `artFilter = grayscale` | not built |
| 7 | Newsprint | 6-column airy grid | `grid.columns = 6` | not built |
| 8 | Newsprint | Halftone paper grain | ambient `halftone` static | not built |
| 9 | Newsprint | Hard offset shadow dialog with double rule | `dialog = sheet` | not built |
| 10 | Arcade | HUD header, cyan underline | `header = hud` | not built |
| 11 | Arcade | Cabinet stage with grid floor | `stage = cabinet` | not built |
| 12 | Arcade | Neon cover edge, segmented hi-score bar, glow on hover | `cover = neon`, segmented progress | not built |
| 13 | Arcade | Scanlines | ambient `scanlines` static | not built |
| 14 | Arcade | Neon dialog, pop 3 % | `dialog = neon`, damped settle | not built |
| 15 | Blueprint | Top strip, drawing-sheet stage with title block | `rail = top`, `stage = drawing` | not built |
| 16 | Blueprint | Dashed frame, yellow crop marks, cooled art, 10 columns | `cover = dashed-marks`, `grid.columns = 10` | not built |
| 17 | Blueprint | Graph-paper grid, linear draw-in | ambient `grid`, motion `draw` | not built |
| 18 | Blueprint | Dialog with drawing number block | `dialog = titleblock` | not built |
| 19 | Matrix | Top strip, terminal-window stage with prompt and cursor | `rail = top`, `stage = terminal` | not built |
| 20 | Matrix | Green-phosphor art, outline on hover, stepped wipe | `artFilter = tint`, motion `stepped` | not built |
| 21 | Matrix | Static code columns + scanlines | ambient `rain-columns` static (rain overlay stays opt-in) | not built |
| 22 | Matrix | Prompt marks `>` and `$` | `chrome.header = terminal`, `dialog = terminal` | not built |
| 23 | Screentone | Thick rail, inverted active item | `rail = left`, thick border preset | not built |
| 24 | Screentone | Comic-panel stage, dots + speed lines, kicker tag | `stage = panel` | not built |
| 25 | Screentone | Black-and-white art, 2 px outline, hard shadow, round red count | `cover = outline-shadow`, `artFilter = grayscale` | not built |
| 26 | Screentone | Skewed condensed italic titles, red headline shadow | typography caps/skew in `header` preset | not built |
| 27 | Screentone | Speech-tail dialog, 3-frame slam | `dialog = speech`, motion `slam` | not built |
| 28 | Tiers B and C | Not in mock | roster step (slice 5) | not designed on screen |

## Differences between the mock and the plan (listed, not hidden)

1. Mock fonts are web stand-ins; Newsprint uses Georgia, Blueprint Bahnschrift in the app.
2. Blueprint palette and Newsprint accent are proposals.
3. The mock's skewed Screentone title needs a transform in the app (not a font feature): inside the lint's motion/transform rules, to be checked.
4. Matrix's blinking cursor is a running animation in the mock; in the app it is static unless motion is Full.
5. Tier B and C themes, Kraft, and Daylight/Windows 11 are not mocked.
6. The mock never shows the status bar, toasts, menus or Activity Center under a theme (later slices).

## Not verified

No item is built or seen on screen. The mock itself was syntax-checked only.
