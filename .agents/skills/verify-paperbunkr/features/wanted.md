# Wanted

## Sub-features

This week, Releases, Pull list, Queue tabs; search now.

## How to get to it (user POV)

Wanted button on the left rail (`WantedRailButton`), then the tabs (`WantedTabThisWeek`, `WantedTabReleases`, `WantedTabPullList`, `WantedTabQueue`).

## Driving it with the harness

- Headless: `vm.GoWantedCommand.Execute(null)`.
- Classes: `WantedInMainWindowTests`, `WantedArrowKeyTests`, `WantedRedesignRenderTests`.

## Gotchas

- Real release data needs provider accounts and the network. Seed rows in the probe instead; never put the user's keys in a test or an isolated profile.
- The seeded isolated library has no Wanted data, so level 2 only shows empty states.
