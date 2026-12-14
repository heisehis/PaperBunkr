# Activity Center and toasts

## Background

Part of the app-wide redesign. Audit 5/10. Design reference: `side-session-notes/.../activity-mock.html` (also published privately). Where the mock and this
document differ, this document wins. Builds on `2026-09-03-activity-center-design.md` and `2026-09-06-feedback-notification-system-design.md`.

Facts from the code (2026-12-13): `StatusBar.axaml` chip (dot, count text, chevron, red alert badge) with a 320 px `activityPeekPopover`; `ActivityDrawerView` slides up with
Active / History / Scheduled tabs and local text styles; `ToastPresenter` caps three visible, 300 px `PbToastView` with a severity stripe; `ToastRequest(Title, Message, Severity,
Actions)` with `Expires`; `IActivityService` is the registry every job reports through.

## Decisions (user, 2026-12-13, all as recommended)

1. Toasts: hovering pauses auto-dismiss; more than three waiting show "+N more" that opens the peek; frame follows the theme dialog preset.
2. Chip: one running job shows a progress ring with percent; several show a count; alerts a red count (works alongside the Shell status-bar progress line).
3. Job rows about a series or comic show its real cover thumbnail, enlarged on hover; rows with no item keep their icon.
4. Quiet mode in readers: toasts are held while a reader is open and flushed on leaving; errors still show immediately; the chip shows a small dot. This changes behaviour, not just looks.

## Design

- `ActivityJob` gains optional `CoverKey`; `ActivityJobRowTemplate` shows `AsyncCoverImage` (24×36) and a hover popup (`PopupFit`) with the larger cover.
- `StatusBarViewModel` exposes `SingleJobProgress` for the ring (`ProgressArcRing`) and `IsQuiet`.
- `ToastPresenter`: pause on `PointerEntered`, restart a 2 s timer on exit; overflow line bound to `HiddenToastCount`; severity shown as an icon tile in `PbToastView`.
- Quiet mode: `ToastQuietGate` consulted by `MainViewModel.ShowToast`/`CompletionToastRequested`; active while the route is an `ITransientScreen` reader; held toasts flush
  on leaving; `ToastSeverity.Error` bypasses. Setting `HoldToastsWhileReading` (default on) under Preferences > General.
- Drawer/peek use the shared tab and card families and the theme dialog preset; local text styles (`activitySectionHeader`, `activityLink`, `activityIconBtn`) are folded into shared families.

## Files

`Views/StatusBar.axaml`, `Views/ActivityDrawerView.axaml`, `Views/ActivityTemplates.axaml`, `Views/PbToastView.axaml`, `Controls/ToastPresenter.cs`, `Models/ToastRequest.cs`,
`Services/ActivityService*.cs`, `ViewModels/StatusBarViewModel.cs`, `ViewModels/ActivityCenterViewModel.cs`, `MainViewModel` toast entry points, Preferences General.
Collision: `ToastRequest.cs` and `MainWindow.axaml` are modified by other sessions today.

## Testing

View model tests for ring state, quiet gate (error bypass, flush order), overflow count; headless render of chip/peek/drawer/toasts in default and a tier-A theme and Reduced;
timer pause tested with a fake clock; lint set.

## Parity checklist (all not built)

| # | Mock element | App implementation | Status |
|---|---|---|---|
| 1 | Chip ring / count / alert / quiet dot | `StatusBar` chip | not built |
| 2 | Peek with cover thumbs, hover enlarge | job row template + popup | not built |
| 3 | Drawer tabs on shared families, theme frame | `ActivityDrawerView` | not built |
| 4 | Toast stack, +N more, hover pause | `ToastPresenter` | not built |
| 5 | Severity icon tile | `PbToastView` | not built |
| 6 | Reading quiet mode, errors exempt, flush | `ToastQuietGate` + setting | not built |

Differences from the mock: data is invented and timer-driven; the reader is a toggle; hover enlargement is CSS (popup in the app); history and scheduled rows are static; checked only in headless Chrome.
