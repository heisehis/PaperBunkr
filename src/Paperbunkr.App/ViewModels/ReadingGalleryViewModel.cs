using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.ReadingLists;
using Paperbunkr.Data.ReadingLists.Sources;

namespace Paperbunkr.App.ViewModels;

public partial class ReadingGalleryViewModel : ViewModelBase
{
    public Func<PreparedImport, Task>? RequestImportReview { get; set; }
    public Func<Task>? RequestReviewLists { get; set; }
    public Func<Task>? RequestReviewHistory { get; set; }
    [RelayCommand] private Task ReviewLists() => RequestReviewLists?.Invoke() ?? Task.CompletedTask;
    [RelayCommand] private Task ReviewHistory() => RequestReviewHistory?.Invoke() ?? Task.CompletedTask;
    public const int MaxTagChips = 12;

    private readonly IFilePickerService _filePicker;
    private readonly IActivityService _activity;
    private readonly IDialogService? _dialogs;
    private readonly Action<int> _openList;
    private readonly Func<ReadingListExportRequest, Task> _exportList;

    private List<ReadingListFolder> _folders = new();
    private List<ListStats> _lists = new();

    private sealed record ListStats(
        int Id, string Name, int? FolderId, int SortOrder, int Total, int Read, int OwnedUnread, IReadOnlyList<string> CoverKeys,
        string? CoverImageUrl, IReadOnlyList<string> Tags, string? NextLabel, string? FirstCoverKey,
        IReadOnlyList<ReadingProgressSegment> ProgressSegments,
        ReadingListType Type, string? Source, bool HasContinuity, string? Description,
        int? NextIssueId, DateTime UpdatedAt, DateTime CreatedAt);

    internal Func<DateTime> UtcNow { get; set; } = () => DateTime.UtcNow;

    private IReadOnlyList<DateTime> _finishedComicUtc = Array.Empty<DateTime>();

    private readonly Action<int, int>? _readIssue;

    public ReadingGalleryViewModel(IFilePickerService filePicker, IActivityService activity, IDialogService? dialogs, Action<int> openList,
        Func<ReadingListExportRequest, Task> exportList, Action<int, int>? readIssue = null)
    {
        _readIssue = readIssue;
        _filePicker = filePicker;
        _activity = activity;
        _dialogs = dialogs;
        _openList = openList;
        _exportList = exportList;
    }

    public ObservableCollection<ReadingGalleryTile> Tiles { get; } = new();

    public ObservableCollection<ReadingContinueCard> ContinueCards { get; } = new();

    public ObservableCollection<ReadingBreadcrumb> Breadcrumb { get; } = new();

    public ObservableCollection<ReadingTagChip> TagChips { get; } = new();

    public ObservableCollection<ReadingTagChip> AllTagChips { get; } = new();

    public Action? CommandBoxRequested { get; set; }

    public Action<ToastRequest>? ShowToast { get; set; }

    [RelayCommand]
    private void ToggleStage() => StageEnabled = !StageEnabled;

    public ObservableCollection<ReadingContinueCard> AlsoInProgress { get; } = new();

    public ReadingContinueCard? Stage => ContinueCards.FirstOrDefault();

    [ObservableProperty]
    private bool _stageEnabled = true;

    public bool ShowStage => StageEnabled && Stage is not null && StatusFilter == ReadingStatusFilter.All && ActiveTag is null && CurrentFolderId is null;

    partial void OnStageEnabledChanged(bool value) => OnPropertyChanged(nameof(ShowStage));

    [ObservableProperty]
    private ReadingStatusFilter _statusFilter = ReadingStatusFilter.All;

    partial void OnStatusFilterChanged(ReadingStatusFilter value)
    {
        OnPropertyChanged(nameof(ShowStage));
        OnPropertyChanged(nameof(ShowFolderHeading));
        OnPropertyChanged(nameof(SectionTitle));
        RebuildTiles();
    }

    public int AllCount => _lists.Count;

    public int ReadingCount => _lists.Count(l => Matches(l, ReadingStatusFilter.Reading));

    public int NotStartedCount => _lists.Count(l => Matches(l, ReadingStatusFilter.NotStarted));

    public int FinishedCount => _lists.Count(l => Matches(l, ReadingStatusFilter.Finished));

    private static bool Matches(ListStats l, ReadingStatusFilter filter) => filter switch
    {
        ReadingStatusFilter.Reading => l.Read > 0 && l.Read < l.Total,
        ReadingStatusFilter.NotStarted => l.Read == 0,
        ReadingStatusFilter.Finished => l.Total > 0 && l.Read >= l.Total,
        _ => true,
    };

    [RelayCommand]
    private void SetFilter(string? name)
    {
        if (Enum.TryParse<ReadingStatusFilter>(name, out var filter))
        {
            StatusFilter = filter;
        }
    }

    public static IReadOnlyList<string> SortModes { get; } = new[] { "My order", "Name A to Z", "Progress", "Recently read", "Recently updated", "Date added" };

    [ObservableProperty]
    private string _sortMode = SortModes[0];

    partial void OnSortModeChanged(string value)
    {
        OnPropertyChanged(nameof(SectionTitle));
        RebuildTiles();
    }

    [RelayCommand]
    private void SetSort(string? mode)
    {
        if (mode is not null && SortModes.Contains(mode))
        {
            SortMode = mode;
        }
    }

    public bool ShowFolderHeading => StatusFilter == ReadingStatusFilter.All && ActiveTag is null;

    public string SectionTitle => ActiveTag is { } tag ? "#" + tag : StatusFilter switch
    {
        ReadingStatusFilter.Reading => "Reading",
        ReadingStatusFilter.NotStarted => "Not started",
        ReadingStatusFilter.Finished => "Finished",
        _ => "Lists",
    };

    public string SectionCount => $"{Tiles.Count(t => t.IsList)} · {SortMode}";

    public string FolderCountText => Tiles.Count(t => t.IsFolder).ToString();

    [ObservableProperty]
    private bool _foldersFirst = true;

    partial void OnFoldersFirstChanged(bool value) => RebuildTiles();

    [RelayCommand]
    private void ToggleFoldersFirst() => FoldersFirst = !FoldersFirst;

    [ObservableProperty]
    private int? _currentFolderId;

    [ObservableProperty]
    private string? _activeTag;

    [ObservableProperty]
    private int _moreTagCount;

    public bool HasMoreTags => MoreTagCount > 0;

    public string MoreTagsLabel => $"+{MoreTagCount}";

    partial void OnMoreTagCountChanged(int value)
    {
        OnPropertyChanged(nameof(HasMoreTags));
        OnPropertyChanged(nameof(MoreTagsLabel));
    }

    public bool ShowContinue => ContinueCards.Count > 0;

    public bool HasNoLists => _lists.Count == 0 && _folders.Count == 0;

    public bool IsEmptyFolder => !HasNoLists && Tiles.Count == 0;

    public bool IsInFolder => CurrentFolderId is not null;

    public string? CurrentFolderName => CurrentFolderId is int id ? _folders.FirstOrDefault(f => f.Id == id)?.Name : null;

    public void Refresh()
    {
        using var context = PaperbunkrDb.CreateContext();
        _folders = context.ReadingListFolders.AsNoTracking().ToList();
        var lists = LoadListsForGallery(context);

        _finishedComicUtc = ReadingListForecast.LoadFinishedComicTimestamps(context, UtcNow());
        _lists = lists.Select(list =>
        {
            var items = list.Items.OrderBy(i => i.SortOrder).ThenBy(i => i.Id).ToList();
            var coverKeys = items.Select(i => i.Issue).Where(i => i is { FilePath: not null })
                .Select(i => CoverFingerprint.Stem(i!.Id, i.FilePath, i.FileSize)).ToList();
            var next = items.Select(i => i.Issue).FirstOrDefault(i => i is { FileIsMissing: false } && !i.HasBeenRead());
            return new ListStats(
                list.Id, list.Name, list.FolderId, list.SortOrder, items.Count,
                items.Count(i => i.Issue?.HasBeenRead() == true),
                items.Count(i => i.Issue is { FileIsMissing: false } issue && !issue.HasBeenRead()),
                ReadingListCoverMosaic.PickCoverKeys(coverKeys).Take(4).ToList(),
                list.CoverImageUrl,
                list.Tags.Select(t => t.Value).ToList(),
                next is null ? null : $"{next.Series?.Name ?? "Unknown"} #{next.EffectiveNumber()}",
                coverKeys.FirstOrDefault(), BuildProgressSegments(items),
                list.Type, list.Source, list.ContinuityId is not null, list.Description,
                next?.Id, list.UpdatedAt, list.CreatedAt);
        }).ToList();

        if (CurrentFolderId is int current && _folders.All(f => f.Id != current))
        {
            CurrentFolderId = null;
        }

        LoadLastRead(context);
        RebuildContinue(context);
        RebuildTagChips();
        RebuildTiles();
        RebuildBreadcrumb();
        OnPropertyChanged(nameof(HasNoLists));
        OnPropertyChanged(nameof(AllCount));
        OnPropertyChanged(nameof(ReadingCount));
        OnPropertyChanged(nameof(NotStartedCount));
        OnPropertyChanged(nameof(FinishedCount));
        OnPropertyChanged(nameof(ShowStage));
        OnPropertyChanged(nameof(SectionTitle));
        OnPropertyChanged(nameof(ShowFolderHeading));
        OnPropertyChanged(nameof(IsEmptyFolder));
        OnPropertyChanged(nameof(IsInFolder));
        OnPropertyChanged(nameof(CurrentFolderName));
    }

    private static List<ReadingList> LoadListsForGallery(PaperbunkrDbContext context)
    {
        var lists = context.ReadingLists.AsNoTracking().Include(r => r.Tags).ToList();
        var items = context.ReadingListItems.AsNoTracking()
            .Select(i => new ReadingListItem
            {
                Id = i.Id,
                ReadingListId = i.ReadingListId,
                IssueId = i.IssueId,
                SortOrder = i.SortOrder,
                Issue = i.Issue == null ? null : new Issue
                {
                    Id = i.Issue.Id,
                    Number = i.Issue.Number,
                    FilePath = i.Issue.FilePath,
                    FileSize = i.Issue.FileSize,
                    FileIsMissing = i.Issue.FileIsMissing,
                    LastPageRead = i.Issue.LastPageRead,
                    PageCount = i.Issue.PageCount,
                    Series = i.Issue.Series == null ? null : new Series { Name = i.Issue.Series.Name },
                },
            })
            .ToList();

        var unnumbered = items.Where(i => i.Issue is { Number: null }).Select(i => (int?)i.Issue!.Id).Distinct().ToList();
        var numberProposals = context.MetadataProposals.AsNoTracking()
            .Where(p => unnumbered.Contains(p.IssueId) && p.Field == MetadataProposalField.Number && p.Status == MetadataProposalStatus.Accepted)
            .ToList()
            .ToLookup(p => p.IssueId);
        foreach (var issue in items.Select(i => i.Issue).OfType<Issue>().Where(i => i.Number is null))
        {
            issue.MetadataProposals = numberProposals[issue.Id].ToList();
        }

        var itemsByList = items.ToLookup(i => i.ReadingListId);
        foreach (var list in lists)
        {
            list.Items = itemsByList[list.Id].ToList();
        }

        return lists;
    }

    private Dictionary<int, DateTime?> _lastReadByList = new();

    private void LoadLastRead(PaperbunkrDbContext context)
    {
        var members = context.ReadingListItems.AsNoTracking().Select(i => new { i.ReadingListId, i.IssueId }).ToList();
        var last = context.ReadingEvents.AsNoTracking()
            .Where(e => e.ItemType == ReadingItemType.Comic)
            .GroupBy(e => e.ItemId)
            .Select(g => new { g.Key, Last = g.Max(e => e.TimestampUtc) })
            .ToDictionary(x => x.Key, x => x.Last);
        _lastReadByList = members.GroupBy(m => m.ReadingListId)
            .ToDictionary(g => g.Key, g => g.Select(m => last.TryGetValue(m.IssueId, out var t) ? t : (DateTime?)null).Max());
    }

    [RelayCommand]
    private void DuplicateTile(ReadingGalleryTile? tile)
    {
        if (tile is null || tile.IsFolder)
        {
            return;
        }

        int copy;
        using (var context = PaperbunkrDb.CreateContext())
        {
            if (ReadingListSnapshot.Capture(context, tile.Id) is not { } snapshot)
            {
                return;
            }

            copy = ReadingListSnapshot.Restore(context, snapshot, snapshot.Name + " (copy)", dropSourceLinks: true, snapshot.FolderId, sortOrder: null);
        }

        ReadingListToasts.Notify(ShowToast, "List duplicated", $"Opened \"{tile.Name} (copy)\".");
        _openList(copy);
    }

    private void RebuildContinue(PaperbunkrDbContext context)
    {
        ContinueCards.Clear();
        var eligible = _lists.Where(l => l.Read > 0 && l.OwnedUnread > 0).ToList();
        if (eligible.Count > 0)
        {
            var memberIssues = context.ReadingListItems.AsNoTracking()
                .Where(i => eligible.Select(l => l.Id).Contains(i.ReadingListId))
                .Select(i => new { i.ReadingListId, i.IssueId })
                .ToList();
            var issueIds = memberIssues.Select(m => m.IssueId).Distinct().ToList();
            var lastByIssue = context.ReadingEvents.AsNoTracking()
                .Where(e => e.ItemType == ReadingItemType.Comic && issueIds.Contains(e.ItemId))
                .GroupBy(e => e.ItemId)
                .Select(g => new { IssueId = g.Key, Last = g.Max(e => e.TimestampUtc) })
                .ToDictionary(x => x.IssueId, x => x.Last);
            var lastByList = memberIssues
                .GroupBy(m => m.ReadingListId)
                .ToDictionary(g => g.Key, g => g.Select(m => lastByIssue.TryGetValue(m.IssueId, out var t) ? t : (DateTime?)null).Max());

            var order = ReadingContinueRow.Select(eligible.Select(l =>
                new ContinueCandidate(l.Id, l.Read, l.OwnedUnread, lastByList.GetValueOrDefault(l.Id))));
            foreach (int id in order)
            {
                var l = _lists.First(x => x.Id == id);
                var forecast = ReadingListForecast.Compute(_finishedComicUtc, l.Total - l.Read, Math.Max(0, l.Total - l.Read - l.OwnedUnread), UtcNow());
                var card = new ReadingContinueCard
                {
                    ListId = l.Id,
                    Name = l.Name,
                    CoverKey = l.FirstCoverKey,
                    CoverKeys = l.CoverKeys,
                    NextLine = $"next: {l.NextLabel} · {l.Read}/{l.Total}",
                    NextLabel = l.NextLabel ?? string.Empty,
                    ReadLine = $"{l.Read} of {l.Total} read",
                    ForecastLine = forecast is null ? string.Empty : ReadingListForecast.FormatFinishBy(forecast.FinishByUtc, UtcNow()),
                    NextIssueId = l.NextIssueId,
                    Progress = l.Total == 0 ? 0 : (double)l.Read / l.Total,
                    ArcCover = ArcCoverImageCache.Get(l.Id),
                };
                ContinueCards.Add(card);
            }
        }

        AlsoInProgress.Clear();
        foreach (var other in ContinueCards.Skip(1).Take(2))
        {
            AlsoInProgress.Add(other);
        }

        OnPropertyChanged(nameof(Stage));
        OnPropertyChanged(nameof(ShowStage));
        OnPropertyChanged(nameof(ShowContinue));
        OnPropertyChanged(nameof(ShowContinueRow));
    }

    private void RebuildTagChips()
    {
        TagChips.Clear();
        AllTagChips.Clear();
        var grouped = _lists.SelectMany(l => l.Tags.Distinct(StringComparer.OrdinalIgnoreCase))
            .GroupBy(t => t, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        var counts = grouped.Select(g => g.Key).ToList();
        foreach (var g in grouped)
        {
            AllTagChips.Add(new ReadingTagChip(g.Key, "#" + g.Key, string.Equals(g.Key, ActiveTag, StringComparison.OrdinalIgnoreCase)) { Count = g.Count() });
        }

        if (counts.Count == 0)
        {
            MoreTagCount = 0;
            return;
        }

        TagChips.Add(new ReadingTagChip(null, "All", ActiveTag is null));
        foreach (var tag in counts.Take(MaxTagChips))
        {
            TagChips.Add(new ReadingTagChip(tag, "#" + tag, string.Equals(tag, ActiveTag, StringComparison.OrdinalIgnoreCase)) { Count = grouped.First(g => g.Key == tag).Count() });
        }

        MoreTagCount = Math.Max(0, counts.Count - MaxTagChips);
    }

    private void RebuildTiles()
    {
        Tiles.Clear();
        if (ActiveTag is { } tag)
        {
            foreach (var list in Ordered(_lists.Where(l => l.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase) && Matches(l, StatusFilter)), alphabetical: true))
            {
                Tiles.Add(ListTile(list));
            }
        }
        else if (StatusFilter != ReadingStatusFilter.All)
        {
            foreach (var list in Ordered(_lists.Where(l => Matches(l, StatusFilter)), alphabetical: true))
            {
                Tiles.Add(ListTile(list));
            }
        }
        else
        {
            var parents = _folders.ToDictionary(f => f.Id, f => f.ParentFolderId);
            foreach (var folder in _folders.Where(f => f.ParentFolderId == CurrentFolderId).OrderBy(f => f.SortOrder).ThenBy(f => f.Id))
            {
                var inside = _lists.Where(l => IsUnder(l.FolderId, folder.Id, parents)).ToList();
                int total = inside.Sum(l => l.Total);
                int read = inside.Sum(l => l.Read);
                int percent = total == 0 ? 0 : (int)Math.Round(100.0 * read / total);
                Tiles.Add(new ReadingGalleryTile
                {
                    IsFolder = true,
                    Id = folder.Id,
                    Name = folder.Name,
                    ParentFolderId = folder.ParentFolderId,
                    SortOrder = folder.SortOrder,
                    SubLine = $"{(inside.Count == 1 ? "1 list" : $"{inside.Count} lists")} · {percent}%",
                    Progress = total == 0 ? 0 : (double)read / total,
                    CoverKeys = inside.OrderBy(l => l.SortOrder).Select(l => l.FirstCoverKey).OfType<string>().Take(4).ToList(),
                });
            }

            foreach (var list in Ordered(_lists.Where(l => l.FolderId == CurrentFolderId), alphabetical: false))
            {
                Tiles.Add(ListTile(list));
            }
        }

        if (!FoldersFirst)
        {
            var folders = Tiles.Where(t => t.IsFolder).ToList();
            foreach (var folder in folders)
            {
                Tiles.Remove(folder);
                Tiles.Add(folder);
            }
        }

        OnPropertyChanged(nameof(IsEmptyFolder));
        OnPropertyChanged(nameof(SectionCount));
        OnPropertyChanged(nameof(FolderCountText));
    }

    private IEnumerable<ListStats> Ordered(IEnumerable<ListStats> lists, bool alphabetical) => SortMode switch
    {
        "Name A to Z" => lists.OrderBy(l => l.Name, StringComparer.CurrentCultureIgnoreCase),
        "Progress" => lists.OrderByDescending(l => l.Total == 0 ? 0 : (double)l.Read / l.Total).ThenBy(l => l.Name, StringComparer.CurrentCultureIgnoreCase),
        "Recently read" => lists.OrderByDescending(l => _lastReadByList.GetValueOrDefault(l.Id)).ThenBy(l => l.Name, StringComparer.CurrentCultureIgnoreCase),
        "Recently updated" => lists.OrderByDescending(l => l.UpdatedAt),
        "Date added" => lists.OrderByDescending(l => l.CreatedAt),
        _ => alphabetical
            ? lists.OrderBy(l => l.Name, StringComparer.CurrentCultureIgnoreCase)
            : lists.OrderBy(l => l.SortOrder).ThenBy(l => l.Id),
    };

    [RelayCommand]
    private void ReadTile(ReadingGalleryTile? tile)
    {
        if (tile is null || tile.IsFolder)
        {
            return;
        }

        var stats = _lists.FirstOrDefault(l => l.Id == tile.Id);
        if (stats?.NextIssueId is int issueId && _readIssue is not null)
        {
            _readIssue(issueId, tile.Id);
        }
        else
        {
            _openList(tile.Id);
        }
    }

    [RelayCommand]
    private void ReadCard(ReadingContinueCard? card)
    {
        if (card is null)
        {
            return;
        }

        if (card.NextIssueId is int issueId && _readIssue is not null)
        {
            _readIssue(issueId, card.ListId);
        }
        else
        {
            _openList(card.ListId);
        }
    }

    private ReadingGalleryTile ListTile(ListStats list)
    {
        int unread = list.Total - list.Read;
        bool finished = list.Total > 0 && unread == 0;
        var now = UtcNow();
        var forecast = finished ? null : ReadingListForecast.Compute(_finishedComicUtc, unread, Math.Max(0, unread - list.OwnedUnread), now);
        string issues = list.Total == 1 ? "1 ISSUE" : $"{list.Total} ISSUES";
        string caption = ReadingListTypeCaption.For(list.Type, !string.IsNullOrEmpty(list.Source), list.HasContinuity) ?? string.Empty;
        string source = string.IsNullOrEmpty(list.Source) ? string.Empty : ReadingListSourceRegistry.GetDisplayName(list.Source).ToUpperInvariant() + " · ";
        var tile = new ReadingGalleryTile
        {
            Id = list.Id,
            Name = list.Name,
            ParentFolderId = list.FolderId,
            SortOrder = list.SortOrder,
            SubLine = $"{list.Read} / {list.Total} read",
            Progress = list.Total == 0 ? 0 : (double)list.Read / list.Total,
            ProgressSegments = list.ProgressSegments,
            CoverKeys = list.CoverKeys,
            Tags = list.Tags,
            TypeCaption = caption.Length == 0 ? null : caption,
            CaptionLine = (caption.Length == 0 ? string.Empty : "· ") + source + issues,
            Synopsis = ReadingListPageViewModel.CleanSynopsis(list.Description),
            IsFinished = finished,
            FooterLeft = finished ? "✓ Finished" : list.Read == 0 ? "Not started" : $"{list.Read} / {list.Total} read",
            FooterRight = forecast is null ? string.Empty : ReadingListForecast.FormatFinishBy(forecast.FinishByUtc, now),
            ArcCover = ArcCoverImageCache.Get(list.Id),
        };
        if (tile.ArcCover is null && !string.IsNullOrEmpty(list.CoverImageUrl))
        {
            _ = LoadArcCoverAsync(tile, list.CoverImageUrl);
        }

        return tile;
    }

    private static IReadOnlyList<ReadingProgressSegment> BuildProgressSegments(IReadOnlyList<ReadingListItem> items)
    {
        const int maximumSegments = 24;
        if (items.Count <= maximumSegments) return items.Select(i => new ReadingProgressSegment(i.Issue?.HasBeenRead() == true)).ToList();
        return Enumerable.Range(0, maximumSegments).Select(bucket =>
        {
            int start = bucket * items.Count / maximumSegments;
            int end = (bucket + 1) * items.Count / maximumSegments;
            return new ReadingProgressSegment(end > start && items.Skip(start).Take(end - start).All(i => i.Issue?.HasBeenRead() == true));
        }).ToList();
    }

    private static async Task LoadArcCoverAsync(ReadingGalleryTile tile, string url)
    {
        var bitmap = await ArcCoverImageCache.DownloadAndCacheAsync(tile.Id, url, System.Threading.CancellationToken.None);
        if (bitmap is not null)
        {
            tile.ArcCover = bitmap;
        }
    }

    private static bool IsUnder(int? folderId, int ancestor, IReadOnlyDictionary<int, int?> parents)
    {
        var seen = new HashSet<int>();
        for (int? f = folderId; f is int id && seen.Add(id); f = parents.GetValueOrDefault(id))
        {
            if (id == ancestor)
            {
                return true;
            }
        }

        return false;
    }

    private void RebuildBreadcrumb()
    {
        Breadcrumb.Clear();
        var chain = new List<ReadingListFolder>();
        var byId = _folders.ToDictionary(f => f.Id);
        var seen = new HashSet<int>();
        for (int? f = CurrentFolderId; f is int id && byId.TryGetValue(id, out var folder) && seen.Add(id); f = folder.ParentFolderId)
        {
            chain.Insert(0, folder);
        }

        Breadcrumb.Add(new ReadingBreadcrumb(null, "Reading Lists", chain.Count == 0));
        for (int i = 0; i < chain.Count; i++)
        {
            Breadcrumb.Add(new ReadingBreadcrumb(chain[i].Id, chain[i].Name, i == chain.Count - 1));
        }
    }

    [RelayCommand]
    public void OpenFolder(int? folderId)
    {
        ActiveTag = null;
        CurrentFolderId = folderId;
        Refresh();
    }

    [RelayCommand]
    private void OpenCrumb(ReadingBreadcrumb? crumb)
    {
        if (crumb is not null)
        {
            OpenFolder(crumb.FolderId);
        }
    }

    [RelayCommand]
    private void OpenTile(ReadingGalleryTile? tile)
    {
        if (tile is null)
        {
            return;
        }

        if (tile.IsFolder)
        {
            OpenFolder(tile.Id);
        }
        else
        {
            _openList(tile.Id);
        }
    }

    [RelayCommand]
    private void OpenContinue(ReadingContinueCard? card)
    {
        if (card is not null)
        {
            _openList(card.ListId);
        }
    }

    [RelayCommand]
    private void SelectTag(ReadingTagChip? chip)
    {
        ActiveTag = chip?.Value;
        RebuildTagChips();
        RebuildTiles();
        OnPropertyChanged(nameof(ShowContinue));
        OnPropertyChanged(nameof(ShowContinueRow));
    }

    public void FilterByTag(string tag)
    {
        ActiveTag = tag;
        Refresh();
    }

    partial void OnActiveTagChanged(string? value)
    {
        OnPropertyChanged(nameof(ShowContinueRow));
        OnPropertyChanged(nameof(ShowStage));
        OnPropertyChanged(nameof(ShowFolderHeading));
        OnPropertyChanged(nameof(SectionTitle));
    }

    public bool ShowContinueRow => ActiveTag is null && CurrentFolderId is null && ContinueCards.Count > 0;

    partial void OnCurrentFolderIdChanged(int? value)
    {
        OnPropertyChanged(nameof(ShowContinueRow));
        OnPropertyChanged(nameof(ShowStage));
    }

    [RelayCommand]
    private void CreateFolder(ReadingGalleryTile? parent)
    {
        int? parentId = parent is { IsFolder: true } ? parent.Id : CurrentFolderId;
        int newId;
        using (var context = PaperbunkrDb.CreateContext())
        {
            var folder = ReadingListFolders.Create(context, "New folder", parentId);
            context.SaveChanges();
            newId = folder.Id;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (parentId != CurrentFolderId)
            {
                OpenFolder(parentId);
            }
            else
            {
                Refresh();
            }

            if (Tiles.FirstOrDefault(t => t.IsFolder && t.Id == newId) is { } tile)
            {
                BeginRename(tile);
            }
        });
    }

    [RelayCommand]
    private void CreateListInFolder(ReadingGalleryTile? folder)
    {
        int listId;
        using (var context = PaperbunkrDb.CreateContext())
        {
            var now = DateTime.UtcNow;
            var list = new ReadingList { Name = "New Reading List", Type = ReadingListType.User, CreatedAt = now, UpdatedAt = now };
            context.ReadingLists.Add(list);
            ReadingListFolders.PlaceNewList(context, list, folder is { IsFolder: true } ? folder.Id : CurrentFolderId);
            context.SaveChanges();
            listId = list.Id;
        }

        _openList(listId);
    }

    [RelayCommand]
    private void SortFolder(ReadingGalleryTile? folder)
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            ReadingListFolders.SortAlphabetically(context, folder is { IsFolder: true } ? folder.Id : CurrentFolderId);
            context.SaveChanges();
        }

        Dispatcher.UIThread.Post(Refresh);
    }

    public void MoveListToFolder(int listId, int? folderId)
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            ReadingListFolders.MoveList(context, listId, folderId, int.MaxValue);
            context.SaveChanges();
        }

        Dispatcher.UIThread.Post(Refresh);
    }

    [RelayCommand]
    private void MoveListTo(ReadingListMoveRequest? request)
    {
        if (request is not null)
        {
            MoveListToFolder(request.ListId, request.FolderId);
        }
    }

    [RelayCommand]
    private Task ExportListAs(ReadingListExportRequest? request) => request is null ? Task.CompletedTask : _exportList(request);

    public IReadOnlyList<(int? Id, string Label)> MoveTargets()
    {
        var byId = _folders.ToDictionary(f => f.Id);
        var targets = new List<(int?, string)> { (null, "Top level") };
        var infos = _folders.Select(f => new SidebarFolderInfo(f.Id, f.ParentFolderId, f.SortOrder, false)).ToList();
        foreach (var slot in ReadingSidebarTree.Flatten(infos, Array.Empty<SidebarListInfo>()))
        {
            targets.Add((slot.Id, new string(' ', slot.Depth * 3) + byId[slot.Id].Name));
        }

        return targets;
    }

    [RelayCommand]
    private async Task DeleteTile(ReadingGalleryTile? tile)
    {
        if (tile is null)
        {
            return;
        }

        string message = tile.IsFolder
            ? $"Delete the folder \"{tile.Name}\"? Its lists and folders move up a level; nothing is deleted with it."
            : $"Delete the reading list \"{tile.Name}\"? The comics themselves stay in your library.";
        if (_dialogs is not null && !await _dialogs.ConfirmAsync(message, title: tile.IsFolder ? "Delete folder" : "Delete reading list", confirmLabel: "Delete", isDestructive: true))
        {
            return;
        }

        Paperbunkr.Data.Entities.ReadingList? snapshot = null;
        using (var context = PaperbunkrDb.CreateContext())
        {
            if (tile.IsFolder)
            {
                ReadingListFolders.Delete(context, tile.Id);
            }
            else if (context.ReadingLists.Find(tile.Id) is { } list)
            {
                snapshot = ReadingListSnapshot.Capture(context, tile.Id);
                context.ReadingLists.Remove(list);
            }

            context.SaveChanges();
        }

        Dispatcher.UIThread.Post(Refresh);
        if (snapshot is not null)
        {
            ReadingListToasts.OfferUndo(ShowToast, "List deleted", $"\"{snapshot.Name}\" was deleted.", () =>
            {
                using (var context = PaperbunkrDb.CreateContext())
                {
                    ReadingListSnapshot.Restore(context, snapshot, snapshot.Name, dropSourceLinks: false, snapshot.FolderId, snapshot.SortOrder);
                }

                Refresh();
            });
        }
    }

    [RelayCommand]
    private void BeginRename(ReadingGalleryTile? tile)
    {
        if (tile is null)
        {
            return;
        }

        foreach (var other in Tiles.Where(t => t.IsRenaming))
        {
            other.IsRenaming = false;
        }

        tile.RenameText = tile.Name;
        tile.IsRenaming = true;
    }

    [RelayCommand]
    private void CommitRename(ReadingGalleryTile? tile)
    {
        if (tile is not { IsRenaming: true })
        {
            return;
        }

        tile.IsRenaming = false;
        string name = tile.RenameText.Trim();
        if (name.Length == 0 || name == tile.Name)
        {
            return;
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            if (tile.IsFolder)
            {
                ReadingListFolders.Rename(context, tile.Id, name);
            }
            else if (context.ReadingLists.Find(tile.Id) is { } list)
            {
                list.Name = name;
                list.UpdatedAt = DateTime.UtcNow;
            }

            context.SaveChanges();
        }

        Dispatcher.UIThread.Post(Refresh);
    }

    [RelayCommand]
    private void CancelRename(ReadingGalleryTile? tile)
    {
        if (tile is not null)
        {
            tile.IsRenaming = false;
        }
    }

    private IReadOnlyList<SidebarSlot> LevelSlots() =>
        Tiles.Select(t => new SidebarSlot(t.IsFolder, t.Id, 0, t.ParentFolderId)).ToList();

    private static SidebarSlot SlotOf(ReadingGalleryTile tile) => new(tile.IsFolder, tile.Id, 0, tile.ParentFolderId);

    public bool CanDrop(ReadingGalleryTile source, ReadingGalleryTile target, SidebarDropZone zone) =>
        ActiveTag is null && ReadingSidebarTree.ResolveDrop(SlotOf(source), SlotOf(target), zone, LevelSlots()) is not null;

    public bool ApplyDrop(ReadingGalleryTile source, ReadingGalleryTile target, SidebarDropZone zone)
    {
        if (ActiveTag is not null || ReadingSidebarTree.ResolveDrop(SlotOf(source), SlotOf(target), zone, LevelSlots()) is not { } move)
        {
            return false;
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            bool moved = move.IsFolder
                ? ReadingListFolders.Move(context, move.Id, move.TargetFolderId, move.Index)
                : ReadingListFolders.MoveList(context, move.Id, move.TargetFolderId, move.Index);
            if (!moved)
            {
                return false;
            }

            context.SaveChanges();
        }

        Dispatcher.UIThread.Post(Refresh);
        return true;
    }

    [RelayCommand]
    private async Task ImportFolder()
    {
        string? root = await _filePicker.PickFolderAsync("Import a folder of reading lists");
        if (root is not null)
        {
            await ImportFolderTreeAsync(root);
        }
    }

    public async Task ImportFolderTreeAsync(string directory)
    {
        if (RequestImportReview is not null)
        {
            var input = await Task.Run(() => ReadingListImportReview.PrepareFolder(directory));
            await RequestImportReview(input);
            return;
        }
        using var job = _activity.StartJob(ActivityJobKind.Import, $"Importing reading lists from {Path.GetFileName(directory)}");
        int? parent = CurrentFolderId;
        try
        {
            var result = await Task.Run(() =>
            {
                using var context = PaperbunkrDb.CreateContext();
                return ReadingListFolderIO.Import(context, directory, parent);
            });
            string summary = result.Failures.Count == 0
                ? $"Imported {result.ListsImported} list{(result.ListsImported == 1 ? "" : "s")} in {result.FoldersCreated} folder{(result.FoldersCreated == 1 ? "" : "s")}."
                : $"Imported {result.ListsImported} list(s); {result.Failures.Count} file(s) failed: {string.Join("; ", result.Failures.Take(3))}";
            job.Succeed(summary, itemsProcessed: result.ListsImported, itemsFailed: result.Failures.Count);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            job.Fail($"Import failed: {ex.Message}", ex: ex);
        }

        Refresh();
    }

    [RelayCommand]
    private async Task ExportFolder(ReadingGalleryTile? folder)
    {
        int? folderId = folder is { IsFolder: true } ? folder.Id : CurrentFolderId;
        if (folderId is not int id)
        {
            return;
        }

        string? root = await _filePicker.PickFolderAsync("Export folder as .CBL files");
        if (root is null)
        {
            return;
        }

        using var job = _activity.StartJob(ActivityJobKind.Other, "Exporting folder as .CBL files");
        try
        {
            using var context = PaperbunkrDb.CreateContext();
            string name = context.ReadingListFolders.Find(id)?.Name ?? "Reading lists";
            int written = ReadingListFolderIO.Export(context, id, Path.Combine(root, ReadingListFolderIO.SafeName(name)));
            job.Succeed($"Exported {written} list{(written == 1 ? "" : "s")} to {root}.", itemsProcessed: written);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            job.Fail($"Export failed: {ex.Message}", ex: ex);
        }
    }

    public int? FolderOf(int listId) => _lists.FirstOrDefault(l => l.Id == listId)?.FolderId;
}
