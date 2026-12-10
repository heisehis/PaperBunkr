using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels.LibraryActions;
using Paperbunkr.Data;
using Paperbunkr.Data.Collections;

namespace Paperbunkr.App.ViewModels;

public partial class LibraryScreenViewModel
{
    private CollectionRemovalFlow? _removalFlow;
    private int? _memberSelectionCollectionId;

    public TileSelectionController<LibraryTile> MemberSelection { get; } = new();

    [ObservableProperty]
    private int _memberSelectionCount;

    public bool HasMemberSelection => MemberSelectionCount > 0;

    partial void OnMemberSelectionCountChanged(int value)
    {
        OnPropertyChanged(nameof(HasMemberSelection));
        OnPropertyChanged(nameof(HasAnySelection));
        RaiseBarItems();
    }

    internal Action<ToastRequest>? ShowToastRequest { get; set; }

    private CollectionRemovalFlow RemovalFlow => _removalFlow ??= new CollectionRemovalFlow(
        () => Dialogs,
        request =>
        {
            if (ShowToastRequest is { } show)
            {
                show(request);
            }
            else
            {
                _showToast(request.Title, request.Message ?? string.Empty);
            }
        },
        LoadFromDatabase);

    internal string? ActiveCollectionName =>
        _activeCollectionId is int id ? _allCollections.FirstOrDefault(c => c.Id == id)?.Name : null;

    internal bool HasManualSeriesMember(IReadOnlyList<int> seriesIds) =>
        _activeCollectionMembers.Any(m => m.Kind == CollectionMemberKind.Series && m.CollectionItemId is not null && seriesIds.Contains(m.TargetId));

    internal IReadOnlyList<LibraryTile> SelectedMembers => CollectionTiles.Where(t => MemberSelection.IsSelected(t.Id)).ToList();

    internal IReadOnlyList<LibraryTile> MembersForAction(LibraryTile anchor)
    {
        var ids = MemberSelection.UnionForAction(anchor.Id).ToHashSet();
        return CollectionTiles.Where(t => ids.Contains(t.Id)).ToList();
    }

    internal IReadOnlySet<int> CollectionsHolding(LibraryTarget target)
    {
        if (Collections.Count == 0)
        {
            return new HashSet<int>();
        }

        using var context = PaperbunkrDb.CreateContext();
        return target.IsSeries
            ? CollectionService.HoldingAll(context, seriesIds: target.Ids)
            : CollectionService.HoldingAll(context, issueIds: target.Ids);
    }

    public void ToggleMemberSelection(LibraryTile tile, bool isShiftHeld)
    {
        _memberSelectionCollectionId = _activeCollectionId;
        MemberSelection.Toggle(CollectionTiles, tile, isShiftHeld);
        MemberSelectionCount = MemberSelection.Count;
        RaiseBarItems();
    }

    [RelayCommand]
    private void ToggleMemberSelectionCheckbox(LibraryTile tile) => ToggleMemberSelection(tile, isShiftHeld: false);

    private void ClearMemberSelection()
    {
        MemberSelection.Clear(CollectionTiles);
        MemberSelectionCount = 0;
    }

    private void SyncMemberSelection()
    {
        if (IsCollectionView)
        {
            if (Selection.Count > 0)
            {
                ClearSelection();
            }

            if (SeriesSelection.Count > 0)
            {
                ClearSeriesSelection();
            }
        }

        if (!IsCollectionView || _memberSelectionCollectionId != _activeCollectionId)
        {
            _memberSelectionCollectionId = _activeCollectionId;
            ClearMemberSelection();
            return;
        }

        if (MemberSelection.Count == 0)
        {
            return;
        }

        MemberSelection.PruneTo(CollectionTiles.Select(t => t.Id).ToHashSet());
        foreach (var tile in CollectionTiles)
        {
            tile.IsSelected = MemberSelection.IsSelected(tile.Id);
        }

        MemberSelectionCount = MemberSelection.Count;
        RaiseBarItems();
    }

    [RelayCommand]
    private Task RemoveTargetFromActiveCollection(LibraryTarget target)
    {
        if (_activeCollectionId is not int collectionId || target.Count == 0)
        {
            return Task.CompletedTask;
        }

        if (target.IsSeries)
        {
            return RemovalFlow.RemoveAsync(new CollectionRemovalRequest(collectionId, SeriesIds: target.Ids), ClearAnySelection);
        }

        List<int> seriesIds;
        using (var context = PaperbunkrDb.CreateContext())
        {
            var issueIds = target.Ids.ToList();
            seriesIds = context.Issues.Where(i => issueIds.Contains(i.Id)).Select(i => i.SeriesId).Distinct().ToList();
        }

        return RemovalFlow.RemoveAsync(new CollectionRemovalRequest(collectionId, SeriesIds: seriesIds, ThroughIssues: true), ClearAnySelection);
    }

    [RelayCommand]
    private Task RemoveTargetFromCollection((LibraryTarget Target, int CollectionId) args) =>
        RemovalFlow.RemoveAsync(
            args.Target.IsSeries
                ? new CollectionRemovalRequest(args.CollectionId, SeriesIds: args.Target.Ids)
                : new CollectionRemovalRequest(args.CollectionId, IssueIds: args.Target.Ids),
            ClearAnySelection);

    [RelayCommand]
    private Task RemoveMembersFromActiveCollection(LibraryTile anchor) => RemoveTilesAsync(MembersForAction(anchor));

    [RelayCommand]
    private Task RemoveMemberSelection() => RemoveTilesAsync(SelectedMembers);

    private Task RemoveTilesAsync(IReadOnlyList<LibraryTile> tiles)
    {
        if (_activeCollectionId is not int collectionId || tiles.Count == 0)
        {
            return Task.CompletedTask;
        }

        List<int> Ids(LibraryTileKind kind) => tiles.Where(t => t.Kind == kind).Select(t => t.TargetId).ToList();
        return RemovalFlow.RemoveAsync(
            new CollectionRemovalRequest(collectionId, Ids(LibraryTileKind.Series), Ids(LibraryTileKind.Issue), Ids(LibraryTileKind.Book)),
            ClearAnySelection);
    }

    private Task RemoveSelectionFromActiveCollectionAsync()
    {
        if (IsCollectionView)
        {
            return RemoveTilesAsync(SelectedMembers);
        }

        var target = IsSeriesGranularity
            ? LibraryTarget.Series(SeriesSelection.SelectedIds.ToList())
            : LibraryTarget.Issues(Selection.SelectedIds.ToList());
        return RemoveTargetFromActiveCollection(target);
    }
}
