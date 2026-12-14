# Keep visited screens attached (RouteHost) — design

Date: 2026-12-02. Status: agreed with the user (round 1, all five recommendations accepted). Part of the smoothness pass
(`docs/paperbunkr-todo.md`, 2026-12-02 section, item 6).

## Problem

`RouteHost` keeps one view per screen view model but removes the leaving layer from its `Children` after the exit
transition and adds it back on return. Detaching walks the whole screen re-resolving every `DynamicResource`
(`DynamicResourceExpression.ActualThemeVariantChanged` through dozens of inherited-value levels) and re-attaching re-styles
it. A real 12 s freeze in the user's session (2026-12-02 14:10, `freeze-stack-20261202-141014.txt`) was this detach inside
`RouteHost.FinishLeaving`; the same frame shows in a 2026-11-17 dump.

Measured with a prototype that hides instead of removing (headless screen-switch probe, Debug, user's data, alternating
runs): UI-thread work for the second round of 9 switches 18.9 / 20.9 s -> 10.2 / 10.2 s; Reading Lists return 4.9 s ->
0.5-0.9 s, Events 1.8-3.0 s -> 0.7-1.0 s, Preferences 0.9-1.1 s -> 0.3-0.6 s.

## Decisions

1. **Showing flag.** `RouteHost.IsScreenShowing` is an inherited attached `bool` (default true). A non-transient layer
   that leaves is hidden (`IsVisible = false`) and gets `IsScreenShowing = false` instead of being removed; it is shown
   again with `true`. Transient screens (readers, `ITransientScreen`) are still removed on leave.
2. **Memory unchanged.** What detach released, hide releases: `AsyncCoverImage` gives its grid-cache lease back and
   reloads on show; `AsyncEntityImage` clears and reloads; `EventMapCanvas` / `EventMatrixCanvas` drop their cover and
   render caches. Decoding is off the UI thread, so the return costs pop-in (as today), not a freeze.
3. **Shared-element flights** resolve only elements that are effectively visible.
4. **Per-frame work.** The only screen-hosted continuous work that detach stopped is Home's "on screen" state (it now
   follows the flag) and the Matrix-rain backplate exclusions (hidden backplates are skipped and the rain recomputes when
   a screen is hidden or shown). `AmbientBackdrop` is reader-only (transient) and `AmbientDotsOverlay` is splash-only.
5. **Focus.** Screens reclaim keyboard focus on attach, which a kept screen no longer gets on return. `FocusReclaimer`
   (used by all of them) reacts to its region being shown again with `ReclaimIfFocusLost`, so focus stays where the user
   left it when that element is still live and falls back to the screen's own target otherwise.
6. **Input.** Unchanged: `AttachedInputRegistration` already answers `InputContext.None` for a control that is not
   effectively visible, so a hidden screen declines every shortcut.
7. **How many stay attached (2026-12-03).** The user picked a cap: `RouteHost.KeptScreenLimit` (3) hidden layers stay
   attached, most recently left first; an older one is detached exactly as before this change and re-attached (not
   rebuilt) on return. Measured: the cap keeps most of the back-and-forth gain, loses the gain on a loop through every
   screen and saves little memory, because the screens kept are the heavy ones people return to. Numbers in
   `docs/paperbunkr-todo.md` (2026-12-02 smoothness pass, Fix 6); setting the limit high gives the keep-all behaviour.
   Keep-all was offered as the faster option; the user kept the cap.

## Verification

Routing, keyboard (`RealWindowKeyboardTests`), shared-element, focus and Reading Lists tests; lint. Re-run the A/B screen
probe (round-2 UI busy must drop again), check the app's private bytes after a round of switches against the current
code, and idle CPU with the app sitting on one screen. Then the user's on-screen check.
