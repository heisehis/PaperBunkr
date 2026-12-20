using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentIcons.Common;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.ReadingLists;

namespace Paperbunkr.App.ViewModels;

public partial class ReadingListsScreenViewModel : ViewModelBase, IContextMenuProvider
{
    public ReadingListsScreenViewModel(
        IFilePickerService filePicker,
        Action<int, int> goReaderForIssueInReadingList,
        Action<int>? openProperties = null,
        IActivityService? activity = null,
        bool loadOnConstruction = true,
        ITrackerAutoSyncService? trackerAutoSync = null,
        IDialogService? dialogs = null)
    {
        var activityService = activity ?? new ActivityService();
        Gallery = new ReadingGalleryViewModel(filePicker, activityService, dialogs, id => LoadReadingList(id, triggerEntrance: true), ExportListAsync, goReaderForIssueInReadingList);
        List = new ReadingListPageViewModel(
            filePicker,
            goReaderForIssueInReadingList,
            openProperties,
            activityService,
            dialogs,
            trackerAutoSync ?? NoOpTrackerAutoSyncService.Instance,
            ShowGallery,
            id => LoadReadingList(id, triggerEntrance: true),
            FilterByTag);

        Review = new ReadingListReviewViewModel(dialogs, () => IsReviewMode = false, () =>
        {
            RefreshSidebar();
            if (List.ActiveListId is int id) List.LoadReadingList(id);
        });
        List.RequestReview = async itemId => await OpenReviewAsync(List.ActiveListId is int id ? new[] { id } : Array.Empty<int>(), itemId);
        List.RequestImportReview = async input => await OpenImportReviewAsync(input, List.FolderId);
        Gallery.RequestImportReview = async input => await OpenImportReviewAsync(input, Gallery.CurrentFolderId);
        Gallery.RequestReviewLists = () => OpenReviewAsync(Array.Empty<int>());
        Gallery.RequestReviewHistory = List.RequestReviewHistory = () => { IsReviewMode = true; return Review.ShowHistoryAsync(); };

        List.GetMoveTargets = () => Gallery.MoveTargets();
        List.MoveToFolder = Gallery.MoveListToFolder;

        if (loadOnConstruction)
        {
            Gallery.Refresh();
        }
    }

    public Action<Paperbunkr.App.Models.ToastRequest>? ShowToast
    {
        set
        {
            Gallery.ShowToast = value;
            List.ShowToast = value;
        }
    }

    public ReadingGalleryViewModel Gallery { get; }

    public ReadingListPageViewModel List { get; }

    public ReadingListReviewViewModel Review { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowGalleryView), nameof(ShowListView))]
    private bool _isReviewMode;
    public bool ShowGalleryView => !IsReviewMode && !IsListMode;
    public bool ShowListView => !IsReviewMode && IsListMode;

    partial void OnIsListModeChanged(bool value)
    { OnPropertyChanged(nameof(ShowGalleryView)); OnPropertyChanged(nameof(ShowListView)); }

    public async Task OpenReviewAsync(int[] listIds, int? itemId = null)
    {
        IsReviewMode = true;
        if (await Review.CanStartAsync()) await Review.StartReviewAsync(listIds, itemId);
    }
    public async Task OpenImportReviewAsync(PreparedImport input, int? parentFolder)
    {
        IsReviewMode = true;
        if (await Review.CanStartAsync()) await Review.StartImportAsync(input, parentFolder);
    }
    [RelayCommand] private Task ReviewLists() => OpenReviewAsync(Array.Empty<int>());
    [RelayCommand] private async Task ReviewHistory() { IsReviewMode = true; await Review.ShowHistoryAsync(); }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGalleryMode))]
    private bool _isListMode;

    public bool IsGalleryMode => !IsListMode;

    public static ArcSourceOption[] ArcSourceOptions => ReadingListPageViewModel.ArcSourceOptions;

    public Action<int>? OpenContinuity
    {
        get => List.OpenContinuity;
        set => List.OpenContinuity = value;
    }

    public void EnsureListLoaded()
    {
        if (IsReviewMode) return;
        if (IsListMode && List.ActiveListId is int id)
        {
            List.LoadReadingList(id, triggerEntrance: true);
        }
        else
        {
            Gallery.Refresh();
        }
    }

    public void RefreshForVisit()
    {
        RefreshSidebar();
        if (!IsReviewMode && IsListMode && List.ActiveListId is int id)
        {
            List.LoadReadingList(id, triggerEntrance: true);
        }
    }

    public void RefreshSidebar()
    {
        Gallery.Refresh();
        if (IsListMode && List.ActiveListId is not null)
        {
            using var context = PaperbunkrDb.CreateContext();
            List.RefreshRail(context);
        }
    }

    public void LoadReadingList(int readingListId, bool triggerEntrance = false)
    {
        IsReviewMode = false;
        IsListMode = true;
        List.LoadReadingList(readingListId, triggerEntrance);
        if (List.ActiveListId is null)
        {
            ShowGallery(null);
        }
    }

    public void ShowGallery(int? folderId)
    {
        List.EndEditCommand.Execute(null);
        IsListMode = false;
        Gallery.OpenFolder(folderId);
    }

    [RelayCommand]
    private void GoGalleryHome() => ShowGallery(null);

    private void FilterByTag(string tag)
    {
        List.EndEditCommand.Execute(null);
        IsListMode = false;
        Gallery.FilterByTag(tag);
    }

    public void PlaceCreatedList(int listId)
    {
        int? folder = IsListMode ? List.FolderId : Gallery.CurrentFolderId;
        using var context = PaperbunkrDb.CreateContext();
        if (context.ReadingLists.Find(listId) is { } list)
        {
            ReadingListFolders.PlaceNewList(context, list, folder);
            context.SaveChanges();
        }
    }

    public void InvalidateForecast() => List.InvalidateForecast();

    [RelayCommand]
    private void CreateNew(string? name = null)
    {
        int listId;
        using (var context = PaperbunkrDb.CreateContext())
        {
            var now = DateTime.UtcNow;
            var list = new ReadingList
            {
                Name = string.IsNullOrWhiteSpace(name) ? "New Reading List" : name.Trim(),
                Type = ReadingListType.User,
                CreatedAt = now,
                UpdatedAt = now,
            };
            context.ReadingLists.Add(list);
            ReadingListFolders.PlaceNewList(context, list, IsListMode ? List.FolderId : Gallery.CurrentFolderId);
            context.SaveChanges();
            listId = list.Id;
        }

        LoadReadingList(listId, triggerEntrance: true);
    }

    private async Task ExportListAsync(ReadingListExportRequest request)
    {
        LoadReadingList(request.ListId, triggerEntrance: true);
        await List.ExportAs(request.Format);
    }

    IReadOnlyList<ContextMenuEntry>? IContextMenuProvider.BuildContextMenu(object? target) => target switch
    {
        ReadingGalleryTile { IsFolder: true } folder => FolderMenu(folder),
        ReadingGalleryTile list => ListMenu(list.Id, list.ParentFolderId, Gallery.BeginRenameCommand, list),
        ReadingRailItem rail => new[]
        {
            ContextMenuEntry.Item("Open", List.OpenRailListCommand, rail),
            ContextMenuEntry.Item("Show in gallery", new RelayCommand(() => ShowGallery(List.FolderId))),
        },
        PathIssueItem path => MemberMenu().Build(path.Row),
        UpNextItem next => MemberMenu().Build(next.Row),
        CoverTileItem tile => MemberMenu().Build(tile.Row),
        TagPillViewModel { CanRemove: true } pill when List.Tags.Contains(pill) =>
            [.. new TagPillContextMenuBuilder().Build(pill) ?? [], ContextMenuEntry.Separator, ContextMenuEntry.Item("Remove tag", List.RemoveTagCommand, pill, Symbol.Dismiss, isDanger: true)],
        _ => MemberMenu().Build(target) ?? new TagPillContextMenuBuilder().Build(target),
    };

    private ReadingListMemberContextMenuBuilder MemberMenu() => new(openDetails: row => List.OpenRowDetailsCommand.Execute(row));

    private IReadOnlyList<ContextMenuEntry> FolderMenu(ReadingGalleryTile folder) => ContextMenuEntry.Compact(new[]
    {
        ContextMenuEntry.Item("Open", Gallery.OpenTileCommand, folder, Symbol.FolderOpen),
        ContextMenuEntry.Item("New list here", Gallery.CreateListInFolderCommand, folder, Symbol.Add),
        ContextMenuEntry.Item("New folder", Gallery.CreateFolderCommand, folder, Symbol.FolderAdd),
        ContextMenuEntry.Separator,
        ContextMenuEntry.Item("Rename", Gallery.BeginRenameCommand, folder, Symbol.Rename),
        ContextMenuEntry.Item("Sort A–Z", Gallery.SortFolderCommand, folder, Symbol.TextSortAscending),
        ContextMenuEntry.Item("Export as folder of .cbl…", Gallery.ExportFolderCommand, folder, Symbol.ArrowExportUp),
        ContextMenuEntry.Separator,
        ContextMenuEntry.Item("Delete folder (lists are kept)", Gallery.DeleteTileCommand, folder, Symbol.Delete, isDanger: true),
    });

    private IReadOnlyList<ContextMenuEntry> ListMenu(int listId, int? folderId, IRelayCommand renameCommand, ReadingGalleryTile tile) => ContextMenuEntry.Compact(new[]
    {
        ContextMenuEntry.Item("Open", Gallery.OpenTileCommand, tile, Symbol.Open),
        ContextMenuEntry.Item("Continue reading", Gallery.ReadTileCommand, tile, Symbol.Play),
        ContextMenuEntry.Item("Rename", renameCommand, tile, Symbol.Rename),
        ContextMenuEntry.Item("Duplicate", Gallery.DuplicateTileCommand, tile, Symbol.Copy),
        ContextMenuEntry.SubMenu("Move to folder", Gallery.MoveTargets().Select(t =>
            ContextMenuEntry.Item(t.Label, Gallery.MoveListToCommand, new ReadingListMoveRequest(listId, t.Id), isChecked: t.Id == folderId)),
            Symbol.FolderArrowRight),
        ContextMenuEntry.SubMenu("Export", new[]
        {
            ContextMenuEntry.Item("As .CBL…", Gallery.ExportListAsCommand, new ReadingListExportRequest(listId, "cbl")),
            ContextMenuEntry.Item("As .CSV…", Gallery.ExportListAsCommand, new ReadingListExportRequest(listId, "csv")),
            ContextMenuEntry.Item("As plain text…", Gallery.ExportListAsCommand, new ReadingListExportRequest(listId, "text")),
            ContextMenuEntry.Item("Printable checklist (PDF)…", Gallery.ExportListAsCommand, new ReadingListExportRequest(listId, "pdf")),
        }, Symbol.ArrowExportUp),
        ContextMenuEntry.Separator,
        ContextMenuEntry.Item("Delete", Gallery.DeleteTileCommand, tile, Symbol.Delete, isDanger: true),
    });
}
