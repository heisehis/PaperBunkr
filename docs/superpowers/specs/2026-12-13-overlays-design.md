# Overlay family: command box, menus, tooltips, shortcut sheet, dialogs

## Background

Part of the app-wide redesign (`2026-12-13-theme-personality-design.md`, `2026-12-13-shell-design.md`). Audit 6-7/10. Design reference:
`side-session-notes/.../overlays-mock.html` (also published privately). Where the mock and this document differ, this document wins.

Facts from the code (2026-12-13): Ctrl+K is a separate box per screen (`LibraryCommandBox`, `HomeCommandBox`, `InsightsCommandBox`, Continuity, Cast) and the
reader has `CommandPalette` on Ctrl+K; Ctrl+P is `OpenQuickOpen` (`QuickOpenOverlay`, navigation only). `Styles/Menu.axaml` hard-codes the danger
colours `#E06B57` / `#3A1D17`. Tooltips are plain text (`Styles/Overlays.axaml`). The only shortcut list is Preferences > Keyboard Shortcuts.

## Decisions (user, 2026-12-13, all as recommended)

1. **Merge** the per-screen Ctrl+K boxes into one shared command box; Ctrl+P stays as an alias. Each screen contributes its own commands; the reader
   keeps its own contents inside the same shell and look.
2. One menu family (context menu, dropdown, flyout): icon column, label, live shortcut hint from the keymap, count, check, section headers,
   divider, danger via theme token. Rows that stand for an item show its real cover thumbnail.
3. Tooltips show the name plus the shortcut keycap, after 600 ms, read live from the keymap.
4. A read-only `?` shortcut sheet for the current screen (new overlay); remapping stays in Preferences.
5. Dialogs keep `DialogCard` / `OverlayShell` and a plain dim scrim (no blur); the theme dialog preset gives each theme its frame.

## Design

- **Command box.** `CommandBoxOverlay` (new, replaces `QuickOpenOverlay` and the per-screen boxes) driven by `ICommandSource`s registered by screens (like
  `ScreenInput`). Groups: This screen, Series, Collections, Go to. Focused row drives a right-hand preview (cover). Arrow keys/Enter/Esc are the control's own;
  the open action is `InputActionIds.OpenCommandBox` (Ctrl+K, Ctrl+P) in `InputActions.Core`, scope Global, `FiresInTextInput`.
- **Menus.** `Styles/Menu.axaml` + `menuRow/menuHeader/menuCheck/menuIcon/menuDivider/menuCount` in `Controls.axaml` extended with a `menuKeys` hint slot filled from
  `IInputService.GetBindingText(actionId)`; `ContextMenuEntry` gains an optional `ActionId`. Danger colours become `PbDangerBrush`/`PbDangerSoftBrush`.
- **Tooltips.** One `ToolTip` template (name + keycap) with `ShowDelay=600`; `ToolTip.Tip` stays the name; a `controls:Hint.ActionId` attached property adds the keycap.
- **Shortcut sheet.** `ShortcutSheetOverlay` (`DialogCard`, Large) lists the actions registered for the focused scope, grouped; `?` opens it.
- **Themes.** Menu, command box, tooltip and dialog frames read the theme `dialog` preset (shadow, border, title treatment, speech tail only on Screentone dialogs).
- **Confirm.** `ConfirmDialog`: safe button focused by default, danger button uses the danger token. Delete safety logic is unchanged.

## Files

`Views/QuickOpenOverlay.axaml` (replaced), per-screen command box views and view models, `Services/Input/InputActions.cs`, `Styles/Menu.axaml`,
`Styles/Controls.axaml`, `Styles/Overlays.axaml`, `Controls/ContextMenuHost.cs`, `ContextMenus/*`, `Controls/DialogCard.cs`, `Views/ConfirmDialogView.axaml`,
new `Views/ShortcutSheetOverlay.axaml(.cs)` and `Views/CommandBoxOverlay.axaml(.cs)` (each with its code-behind in the same step), `MainWindow.axaml`. Collision: other screen sessions own their command boxes today; coordinate the merge with Library/Home/Insights/Continuity/Cast.

## Testing

View model tests for command sources and ranking; headless keyboard tests in the real `MainWindow` (Ctrl+K on every screen, Esc, arrows, Enter); menu hint text equals the
keymap after a remap; lint set; renders of every overlay in default, Daylight and a tier-A theme.

## Parity checklist (all not built)

| # | Mock element | App implementation | Status |
|---|---|---|---|
| 1 | One command box, groups, cover preview, key footer | `CommandBoxOverlay` + sources | not built |
| 2 | Per-theme frame on all overlays | `dialog` preset | not built |
| 3 | View dropdown: icons, checks, counts, saved-view thumb | menu family | not built |
| 4 | Context menu with shortcut hints, danger row, submenu | `ContextMenuHost` + `ActionId` | not built |
| 5 | Tooltip name + keycap, 600 ms | tooltip template + `Hint.ActionId` | not built |
| 6 | `?` shortcut sheet | `ShortcutSheetOverlay` | not built |
| 7 | Confirm with safe default and danger token | `ConfirmDialogView` | not built |
| 8 | Edit dialog frame per theme | `DialogCard` preset | not built |

Differences from the mock: hints and key list are examples; results static; cover art placeholder; tooltip custom in the mock; checked only in headless Chrome.
