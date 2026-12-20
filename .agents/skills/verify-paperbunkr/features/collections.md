# Collections

## Sub-features

Sidebar rows, banner and Read next, empty state, create and edit, add and remove members.

## How to get to it (user POV)

Library, then a collection in the sidebar.

## Driving it with the harness

- Headless: `vm.Library.SelectCollectionCommand.Execute(vm.Library.Collections.Single(c => c.Name == "..."))`.
- Classes: `CollectionBannerRenderTests`, `CollectionSidebarRenderTests`, `CollectionRemovalTests`.
- Isolated launch: "Verify shelf" holds Verify Alpha and Verify Beta. Removing one must leave the series in All series.

## Gotchas

- Removal and delete close popups or drop rows from inside a click handler. Drive the real control, not only the command, or the detach crash will not show.
