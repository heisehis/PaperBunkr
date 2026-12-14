# Preferences and shortcuts

## Sub-features

Section navigation, theme and appearance, library folders, keyboard shortcut remapping.

## How to get to it (user POV)

Preferences button on the left rail (`PreferencesRailButton`).

## Driving it with the harness

- Headless: `vm.GoPreferencesCommand.Execute(null)`.
- Classes: `PreferencesScreenViewModelTests` (slow), `PersonalizeRenderTests`, `RealWindowKeyboardTests`.
- Shortcuts need a real `InputService` set on `InputServiceLocator.Current` before the view model is created, as in the probe template. A remap is proven by the new key acting and `keymap.json` changing.

## Gotchas

- File associations and Explorer thumbnails change the real machine even from an isolated profile. Do not exercise them.
