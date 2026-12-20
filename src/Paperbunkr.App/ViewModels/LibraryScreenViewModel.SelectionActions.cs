using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels.LibraryActions;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Plugins;

namespace Paperbunkr.App.ViewModels;

public partial class LibraryScreenViewModel
{
    private Func<string, Task> _setClipboardText = ClipboardHelper.CopyTextAsync;

    internal Func<string, Task> SetClipboardText
    {
        get => _setClipboardText;
        set => _setClipboardText = value;
    }

    internal IReadOnlyList<int> IssueIdsOf(LibraryTarget target) =>
        target.IsSeries ? ExpandSeriesToIssueIds(target.Ids) : target.Ids;

    internal IList<IssueListRow> VisibleIssueRows => GetOrderedVisibleIssueRows();

    internal IList<SeriesCardSample> VisibleSeriesCards => GetOrderedVisibleSeriesCards();

    public IReadOnlyList<LibraryBarItem> BarLeadingItems { get; private set; } = Array.Empty<LibraryBarItem>();

    public IReadOnlyList<LibraryBarItem> BarTrailingItems { get; private set; } = Array.Empty<LibraryBarItem>();

    public IReadOnlyList<LibraryBarItem> BarPillItems { get; private set; } = Array.Empty<LibraryBarItem>();

    internal IReadOnlyList<Paperbunkr.App.ContextMenus.ContextMenuEntry> BarOverflowEntries { get; private set; } =
        Array.Empty<Paperbunkr.App.ContextMenus.ContextMenuEntry>();

    private void BuildPill(IReadOnlyList<LibraryBarItem> items)
    {
        BarOverflowEntries = Paperbunkr.App.ContextMenus.ContextMenuEntry.Compact(items
            .Where(i => i.IsSeparator || !i.IsPrimary)
            .Select(i => i.Entry ?? Paperbunkr.App.ContextMenus.ContextMenuEntry.Separator)
            .ToList()).ToList();
        var pill = items.Where(i => !i.IsSeparator && i.IsPrimary).ToList();
        if (BarOverflowEntries.Count > 0)
        {
            var more = new Paperbunkr.App.ContextMenus.ContextMenuEntry
            {
                Header = "More actions",
                Icon = FluentIcons.Common.Symbol.MoreHorizontal,
                Children = BarOverflowEntries,
            };
            int close = pill.FindIndex(i => i.ActionId == "clear-selection");
            pill.Insert(close < 0 ? pill.Count : close, new LibraryBarItem(more, false, false, LibraryBarItem.MoreId));
        }

        BarPillItems = pill;
        OnPropertyChanged(nameof(BarPillItems));
    }

    public string SelectionCountLabel => HasMemberSelection
        ? $"{MemberSelectionCount} selected"
        : HasSelection
        ? $"{SelectionCount} selected"
        : SeriesSelectionCount == 1 ? "1 series selected" : $"{SeriesSelectionCount} series selected";

    private bool _clipboardHooked;

    internal void RaiseBarItems()
    {
        if (!_clipboardHooked)
        {
            _clipboardHooked = true;
            _metadataClipboard.Changed += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                OnPropertyChanged(nameof(HasMetadataClipboard));
                RaiseBarItems();
            });
        }

        var catalog = new LibraryActionCatalog(this);
        var items = HasMemberSelection ? catalog.BuildMemberBar()
            : catalog.ForSelection() is { } context ? catalog.BuildBar(context) : Array.Empty<LibraryBarItem>();
        BarLeadingItems = items.Where(i => !i.IsTrailing).ToList();
        BarTrailingItems = items.Where(i => i.IsTrailing && !i.IsSeparator).ToList();
        OnPropertyChanged(nameof(BarLeadingItems));
        OnPropertyChanged(nameof(BarTrailingItems));
        BuildPill(items.ToList());
        OnPropertyChanged(nameof(SelectionCountLabel));
    }

    partial void OnCanWriteMetadataToFilesChanged(bool value) => RaiseBarItems();

    internal IReadOnlyList<Paperbunkr.App.ContextMenus.ContextMenuEntry> BuildBarMenu(string actionId)
    {
        var catalog = new LibraryActionCatalog(this);
        if (catalog.ForSelection() is not { } context)
        {
            return Array.Empty<Paperbunkr.App.ContextMenus.ContextMenuEntry>();
        }

        var entry = catalog.BuildBar(context).FirstOrDefault(i => i.ActionId == actionId)?.Entry;
        return entry?.Children ?? (IReadOnlyList<Paperbunkr.App.ContextMenus.ContextMenuEntry>)Array.Empty<Paperbunkr.App.ContextMenus.ContextMenuEntry>();
    }

    [RelayCommand]
    private void MarkTargetRead(LibraryTarget target) => MarkIssuesRead(IssueIdsOf(target));

    [RelayCommand]
    private void MarkTargetUnread(LibraryTarget target) => MarkIssuesUnread(IssueIdsOf(target));

    [RelayCommand]
    private void MarkReadUpToHere(int issueId)
    {
        List<int> ids;
        using (var context = PaperbunkrDb.CreateContext(includeRemote: true))
        {
            var issue = context.Issues.Find(issueId);
            if (issue is null)
            {
                return;
            }

            var ordered = context.Issues.Where(i => i.SeriesId == issue.SeriesId).ToList()
                .Where(i => !i.IsSpecial())
                .OrderByRun()
                .ToList();
            int index = ordered.FindIndex(i => i.Id == issueId);
            ids = index < 0 ? new List<int> { issueId } : ordered.Take(index + 1).Select(i => i.Id).ToList();
        }

        MarkIssuesRead(ids);
    }

    internal static bool CanMarkReadUpTo(IssueListRow row) => row.NumberSortKey is not null;

    [RelayCommand]
    private void SetSeriesContentTypeFor((IReadOnlyList<int> SeriesIds, ContentType Value) args)
    {
        if (UpdateSeries(args.SeriesIds, s => SeriesContentTypeEditor.SetManual(s, args.Value)))
        {
            LoadFromDatabase();
        }
    }

    [RelayCommand]
    private async Task ClassifyTarget(LibraryTarget target)
    {
        var ids = target.Ids.ToList();
        if (ids.Count == 0)
        {
            return;
        }

        using var job = _activity.StartJob(ActivityJobKind.SyncMetadata, ids.Count == 1 ? "Classifying 1 series" : $"Classifying {ids.Count} series");
        try
        {
            var result = await ContentTypeClassifierRunner.RunAsync(
                ContentTypeClassifierRunner.ManualBudget,
                (done, total) => job.Report(done, total, $"{done} / {total} series"),
                job.CancellationToken,
                ids);
            job.Succeed(
                ContentTypeClassifierRunner.Summarize(result),
                result.Queued > 0 ? new Models.ActivityLink(ActivityLinkKind.Preferences, "LibraryHealth") : null,
                itemsProcessed: result.Applied + result.Queued);
            LoadFromDatabase();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            job.Fail("Classifying series failed", ex: ex);
        }
    }

    [RelayCommand]
    private void SetSeriesStatusFor((IReadOnlyList<int> SeriesIds, SeriesStatus Value) args)
    {
        if (UpdateSeries(args.SeriesIds, s => s.Status = args.Value))
        {
            foreach (int id in args.SeriesIds)
            {
                InvalidateSeriesProjection(id, s => s.Status = args.Value);
            }
        }
    }

    [RelayCommand]
    private void SetSeriesReadingStatusFor((IReadOnlyList<int> SeriesIds, ReadingStatus Value) args)
    {
        if (UpdateSeries(args.SeriesIds, s => s.ReadingStatus = args.Value))
        {
            foreach (int id in args.SeriesIds)
            {
                InvalidateSeriesProjection(id, s => s.ReadingStatus = args.Value);
            }
        }
    }

    [RelayCommand]
    private void SetSeriesReadingModeFor((IReadOnlyList<int> SeriesIds, ReadingMode Value) args)
    {
        if (UpdateSeries(args.SeriesIds, s => s.ReadingMode = args.Value))
        {
            foreach (int id in args.SeriesIds)
            {
                InvalidateSeriesProjection(id, s => s.ReadingMode = args.Value);
            }
        }
    }

    private bool UpdateSeries(IReadOnlyList<int> seriesIds, Action<Series> apply)
    {
        var local = LocalSeriesOnly(seriesIds);
        if (local.Count == 0)
        {
            return false;
        }

        using var context = PaperbunkrDb.CreateContext();
        var series = context.Series.Where(s => local.Contains(s.Id)).ToList();
        foreach (var s in series)
        {
            apply(s);
        }

        context.SaveChanges();
        return series.Count > 0;
    }

    [RelayCommand]
    private void RevealTarget(LibraryTarget target)
    {
        var ids = IssueIdsOf(target);
        if (ids.Count == 0)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var issues = context.Issues.Where(i => ids.Contains(i.Id) && i.FilePath != null).ToList();
        if (issues.Count == 1)
        {
            RevealInExplorerHelper.RevealIssue(issues[0], _activity);
        }
        else if (issues.Count > 1)
        {
            RevealInExplorerHelper.RevealIssues(issues, _activity);
        }
    }

    [RelayCommand]
    private async Task CopyFilePaths(LibraryTarget target)
    {
        var ids = IssueIdsOf(target).Where(id => !_remoteIssueIds.Contains(id)).ToList();
        if (ids.Count == 0)
        {
            return;
        }

        Dictionary<int, string> paths;
        using (var context = PaperbunkrDb.CreateContext())
        {
            paths = context.Issues.Where(i => ids.Contains(i.Id) && i.FilePath != null)
                .Select(i => new { i.Id, i.FilePath })
                .ToList()
                .ToDictionary(i => i.Id, i => i.FilePath!);
        }

        IEnumerable<int> order = target.IsSeries
            ? ids
            : VisibleIssueRows.Select(r => r.Id).Where(ids.Contains).Concat(ids).Distinct();
        var lines = order.Where(paths.ContainsKey).Select(id => paths[id]).ToList();
        if (lines.Count == 0)
        {
            return;
        }

        await _setClipboardText(string.Join(Environment.NewLine, lines));
        _showToast("Copied", lines.Count == 1 ? "Copied the file path." : $"Copied {lines.Count} file paths.");
    }

    [RelayCommand]
    private void InvertSelection()
    {
        if (IsCollectionView)
        {
            _memberSelectionCollectionId = _activeCollectionId;
            MemberSelection.InvertWithin(CollectionTiles);
            MemberSelectionCount = MemberSelection.Count;
            RaiseBarItems();
        }
        else if (IsSeriesGranularity)
        {
            SeriesSelection.InvertWithin(GetOrderedVisibleSeriesCards());
            SeriesSelectionCount = SeriesSelection.Count;
        }
        else
        {
            Selection.InvertWithin(GetOrderedVisibleIssueRows());
            SelectionCount = Selection.Count;
        }
    }

    [RelayCommand]
    private void ClearAnySelection()
    {
        if (HasSelection)
        {
            ClearSelection();
        }

        if (HasSeriesSelection)
        {
            ClearSeriesSelection();
        }

        if (HasMemberSelection)
        {
            ClearMemberSelection();
        }
    }

    [RelayCommand]
    private void BulkEditTarget(LibraryTarget target)
    {
        if (target.IsSeries)
        {
            var local = LocalSeriesOnly(target.Ids);
            if (local.Count > 0)
            {
                _goBulkSeriesProperties(local);
            }
        }
        else
        {
            OpenIssueEditor(target.Ids);
        }
    }

    [RelayCommand]
    private void AddTargetToReadingList((LibraryTarget Target, int ReadingListId) args)
    {
        using var context = PaperbunkrDb.CreateContext();
        var list = context.ReadingLists.Find(args.ReadingListId);
        if (list is null)
        {
            return;
        }

        AddIssuesToReadingList(context, list, IssueIdsOf(args.Target));
        context.SaveChanges();
    }

    [RelayCommand]
    private void CreateReadingListAndAddTarget(LibraryTarget target)
    {
        using var context = PaperbunkrDb.CreateContext();
        var now = DateTime.UtcNow;
        var list = new ReadingList
        {
            Name = "New Reading List",
            SortOrder = context.ReadingLists.Count(),
            Type = ReadingListType.User,
            CreatedAt = now,
            UpdatedAt = now,
        };
        context.ReadingLists.Add(list);
        context.SaveChanges();

        AddIssuesToReadingList(context, list, IssueIdsOf(target));
        context.SaveChanges();
        Avalonia.Threading.Dispatcher.UIThread.Post(() => LoadFromDatabase());
    }

    [RelayCommand]
    private async Task RunLibraryPluginOnTarget((LibraryTarget Target, Command Command) args) =>
        await RunLibraryPluginOn(IssueIdsOf(args.Target), args.Command);
}
