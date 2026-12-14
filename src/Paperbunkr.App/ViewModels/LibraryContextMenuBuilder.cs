using System.Collections.Generic;
using System.Linq;
using FluentIcons.Common;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;
using Paperbunkr.App.ViewModels.LibraryActions;

namespace Paperbunkr.App.ViewModels;

public sealed class LibraryContextMenuBuilder
{
    private readonly LibraryScreenViewModel _vm;

    public LibraryContextMenuBuilder(LibraryScreenViewModel vm) => _vm = vm;

    public IReadOnlyList<ContextMenuEntry>? Build(object? target)
    {
        if (target is null)
        {
            return BuildEmptyMenu();
        }

        if (target is LibraryTile tile)
        {
            return _vm.CollectionTiles.Contains(tile) ? BuildMemberMenu(tile) : null;
        }

        var catalog = new LibraryActionCatalog(_vm);
        return catalog.ForMenu(target) is { } context ? catalog.BuildMenu(context) : null;
    }

    private IReadOnlyList<ContextMenuEntry>? BuildEmptyMenu()
    {
        var entry = _vm.IsCollectionView
            ? ContextMenuEntry.Item("Select All", _vm.SelectAllVisibleCommand, icon: Symbol.SelectAllOn)
            : _vm.IsSeriesGranularity
            ? ContextMenuEntry.Item("Select All", _vm.SelectAllVisibleSeriesCommand, icon: Symbol.SelectAllOn)
            : ContextMenuEntry.Item("Select All", _vm.SelectAllVisibleIssuesCommand, icon: Symbol.SelectAllOn);
        return new[] { entry };
    }

    private IReadOnlyList<ContextMenuEntry> BuildMemberMenu(LibraryTile tile)
    {
        string name = _vm.ActiveCollectionName ?? "this collection";
        int removable = _vm.MembersForAction(tile).Count(t => !t.IsRuleMatched);
        var remove = removable == 0
            ? LibraryActionCatalog.RuleMatchedEntry()
            : ContextMenuEntry.Item(removable > 1 ? $"Remove {removable} from {name}" : $"Remove from {name}",
                _vm.RemoveMembersFromActiveCollectionCommand, tile, Symbol.SubtractCircle);
        return new[]
        {
            ContextMenuEntry.Item("Open", _vm.SelectCollectionMemberCommand, tile, Symbol.Open),
            ContextMenuEntry.Separator,
            remove,
            ContextMenuEntry.Separator,
            ContextMenuEntry.Item("Select All", _vm.SelectAllVisibleCommand, icon: Symbol.SelectAllOn),
            ContextMenuEntry.Item("Clear Selection", _vm.ClearAnySelectionCommand, icon: Symbol.SelectAllOff, isEnabled: _vm.HasAnySelection),
        };
    }

    public IReadOnlyList<ContextMenuEntry> BuildPreviewOverflow(object? target)
    {
        var entries = new List<ContextMenuEntry?>();
        switch (target)
        {
            case IssueListRow row:
                entries.Add(ContextMenuEntry.Item("Go to Series", _vm.GoToSeriesCommand, row.SeriesId, Symbol.ArrowForward));
                if (!row.IsRemote)
                {
                    entries.Add(ContextMenuEntry.SubMenu("Add to Collection", CollectionChildren(row), Symbol.CollectionsAdd));
                    if (row.HasFile)
                    {
                        entries.Add(ContextMenuEntry.Item("Reveal in Explorer", _vm.RevealIssueCommand, row.Id, Symbol.FolderOpen));
                    }
                }

                break;
            case SeriesCardSample card:
                entries.Add(ContextMenuEntry.Item("Open series page", _vm.GoToSeriesCommand, card.SeriesId, Symbol.ArrowForward));
                entries.Add(card.IsFinished
                    ? ContextMenuEntry.Item("Mark all unread", _vm.MarkPreviewSeriesUnreadCommand, icon: Symbol.Circle)
                    : ContextMenuEntry.Item("Mark all read", _vm.MarkPreviewSeriesReadCommand, icon: Symbol.CheckmarkCircle));
                if (!card.IsRemote)
                {
                    entries.Add(ContextMenuEntry.SubMenu("Add to Collection", CollectionChildren(card), Symbol.CollectionsAdd));
                    if (card.HasFile)
                    {
                        entries.Add(ContextMenuEntry.Item("Reveal in Explorer", _vm.RevealSeriesCommand, card, Symbol.FolderOpen));
                    }
                }

                break;
        }

        return ContextMenuEntry.Compact(entries);
    }

    public IReadOnlyList<ContextMenuEntry> BuildPreviewCollectionMenu(object? target) => target switch
    {
        IssueListRow row => ContextMenuEntry.Compact(CollectionChildren(row).ToList()),
        SeriesCardSample card => ContextMenuEntry.Compact(CollectionChildren(card).ToList()),
        _ => System.Array.Empty<ContextMenuEntry>(),
    };

    private IEnumerable<ContextMenuEntry?> CollectionChildren(IssueListRow row) =>
        LibraryActionCatalog.CollectionEntries(_vm, LibraryTarget.Issues(_vm.Selection.UnionForAction(row.Id)), row.Id);

    private IEnumerable<ContextMenuEntry?> CollectionChildren(SeriesCardSample card) =>
        LibraryActionCatalog.CollectionEntries(_vm, LibraryTarget.Series(_vm.SeriesSelection.UnionForAction(card.SeriesId)), card.SeriesId);
}
