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

        var catalog = new LibraryActionCatalog(_vm);
        return catalog.ForMenu(target) is { } context ? catalog.BuildMenu(context) : null;
    }

    private IReadOnlyList<ContextMenuEntry>? BuildEmptyMenu()
    {
        var entry = _vm.IsSeriesGranularity
            ? ContextMenuEntry.Item("Select All", _vm.SelectAllVisibleSeriesCommand, icon: Symbol.SelectAllOn)
            : ContextMenuEntry.Item("Select All", _vm.SelectAllVisibleIssuesCommand, icon: Symbol.SelectAllOn);
        return new[] { entry };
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
                    entries.Add(ContextMenuEntry.SubMenu("Add to Collection", CollectionChildren(row.Id, _vm.AddIssueToCollectionCommand, _vm.CreateCollectionAndAddIssueCommand), Symbol.CollectionsAdd));
                    if (row.HasFile)
                    {
                        entries.Add(ContextMenuEntry.Item("Reveal in Explorer", _vm.RevealIssueCommand, row.Id, Symbol.FolderOpen));
                    }
                }

                break;
            case SeriesCardSample card:
                entries.Add(ContextMenuEntry.Item("Open series page", _vm.GoToSeriesCommand, card.SeriesId, Symbol.ArrowForward));
                if (!card.IsRemote)
                {
                    entries.Add(ContextMenuEntry.SubMenu("Add to Collection", CollectionChildren(card.SeriesId, _vm.AddSeriesToCollectionCommand, _vm.CreateCollectionAndAddSeriesCommand), Symbol.CollectionsAdd));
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
        IssueListRow row => ContextMenuEntry.Compact(CollectionChildren(row.Id, _vm.AddIssueToCollectionCommand, _vm.CreateCollectionAndAddIssueCommand).ToList()),
        SeriesCardSample card => ContextMenuEntry.Compact(CollectionChildren(card.SeriesId, _vm.AddSeriesToCollectionCommand, _vm.CreateCollectionAndAddSeriesCommand).ToList()),
        _ => System.Array.Empty<ContextMenuEntry>(),
    };

    private IEnumerable<ContextMenuEntry?> CollectionChildren(int targetId, System.Windows.Input.ICommand addCommand, System.Windows.Input.ICommand createCommand)
    {
        foreach (var collection in _vm.Collections)
        {
            yield return ContextMenuEntry.Item(collection.Name, addCommand, (targetId, collection.Id));
        }

        if (_vm.Collections.Count > 0)
        {
            yield return ContextMenuEntry.Separator;
        }

        yield return ContextMenuEntry.Item("New collection…", createCommand, targetId);
    }
}
