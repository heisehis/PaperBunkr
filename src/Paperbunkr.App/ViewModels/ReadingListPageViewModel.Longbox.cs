using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.ReadingLists;
using Paperbunkr.Data.ReadingLists.Sources;

namespace Paperbunkr.App.ViewModels;

public sealed class RunSlice
{
    public int Index { get; init; }

    public required ReadingListItemRowViewModel Row { get; init; }

    public string? CoverKey => Row.CoverKey;

    public bool IsRead => Row.IsRead;

    public bool IsMissing => Row.IsMissing;

    public bool IsNext { get; init; }

    public bool IsUnread => !IsRead && !IsMissing && !IsNext;

    public bool GapBefore { get; init; }

    public string Title => $"{Index + 1}. {Row.TitleLine}";

    public string State => IsMissing ? "Missing" : IsRead ? "Read" : IsNext ? "Up next" : "Not read";

    public string Chapter { get; init; } = string.Empty;

    public bool HasCover => !IsMissing && CoverKey is not null;
}

public sealed partial class RunChapter : ObservableObject
{
    public string Label { get; init; } = string.Empty;

    public int Count { get; init; }

    public bool Gap { get; init; }

    [ObservableProperty]
    private double _width;
}

public sealed record MoveFolderChoice(int? Id, string Label, bool IsCurrent);

internal static class ReadingListToasts
{
    public static void OfferUndo(Action<ToastRequest>? show, string title, string message, Action undo)
    {
        if (show is null)
        {
            return;
        }

        var command = new RelayCommand(() => Dispatcher.UIThread.Post(undo));
        show(new ToastRequest(title, message, ToastSeverity.Success, [new ToastAction("Undo", command)]) { Expires = true });
    }

    public static void Notify(Action<ToastRequest>? show, string title, string message) =>
        show?.Invoke(new ToastRequest(title, message) { Expires = true });
}

public partial class ReadingListPageViewModel
{
    public Action<ToastRequest>? ShowToast { get; set; }

    public Action? CommandBoxRequested { get; set; }

    public Action<int>? OpenStoryEvent { get; set; }

    public Func<IReadOnlyList<(int? Id, string Label)>>? GetMoveTargets { get; set; }

    public Action<int, int?>? MoveToFolder { get; set; }

    public Action<int>? OpenSeriesDetails { get; set; }

    [RelayCommand]
    private void OpenRowDetails(ReadingListItemRowViewModel? row)
    {
        if (row?.Item.Issue is { } issue)
        {
            OpenSeriesDetails?.Invoke(issue.SeriesId);
        }
    }

    [RelayCommand]
    private void SetBulkRole(Paperbunkr.App.Models.EventMembershipRoleOption? option)
    {
        BulkRoleText = option?.Label ?? string.Empty;
        SetRoleForSelectedMembersCommand.Execute(null);
    }

    public int? LinkedStoryEventId { get; private set; }

    public void RequestScrollToUpNext() => ScrollToUpNextRequested?.Invoke(this, EventArgs.Empty);

    public bool StepList(int delta)
    {
        int at = RailLists.ToList().FindIndex(r => r.IsActive);
        if (at < 0 || RailLists.Count < 2)
        {
            return false;
        }

        OpenRailList(RailLists[(at + delta + RailLists.Count) % RailLists.Count]);
        return true;
    }

    [RelayCommand]
    private void OpenCommandBox() => CommandBoxRequested?.Invoke();

    [RelayCommand]
    private void OpenLinkedStoryEvent()
    {
        if (LinkedStoryEventId is int id)
        {
            OpenStoryEvent?.Invoke(id);
        }
    }

    public bool ShowSlimContinue => HasContinueTarget && !IsEditing;

    public string StageEyebrow => TypeCaption.Length > 0 ? TypeCaption : "YOUR LIST";

    public string ProgressText => TotalCount == 0 ? "Empty" : $"{ReadCount} of {TotalCount} read";

    public string ForecastText => ForecastSuffix.Replace(" · at your pace, ", string.Empty).Replace(" · ", " · ").TrimStart(' ', '·');

    public bool HasForecastText => ForecastSuffix.Length > 0;

    public string MissingLabel => MissingCount == 1 ? "1 missing" : $"{MissingCount} missing";

    public bool HasMissing => MissingCount > 0;

    [ObservableProperty]
    private bool _isRenamingList;

    [ObservableProperty]
    private string _renameListText = string.Empty;

    [RelayCommand]
    private void BeginRenameList()
    {
        if (!IsListOpen)
        {
            return;
        }

        RenameListText = ListName;
        IsRenamingList = true;
    }

    [RelayCommand]
    private void CommitRenameList()
    {
        if (!IsRenamingList)
        {
            return;
        }

        IsRenamingList = false;
        string name = RenameListText.Trim();
        if (name.Length == 0 || name == ListName || _activeReadingListId is not int listId)
        {
            return;
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            if (context.ReadingLists.Find(listId) is { } list)
            {
                list.Name = name;
                list.UpdatedAt = DateTime.UtcNow;
                context.SaveChanges();
            }
        }

        Dispatcher.UIThread.Post(Reload);
    }

    [RelayCommand]
    private void CancelRenameList() => IsRenamingList = false;

    [ObservableProperty]
    private IReadOnlyList<string> _stageCoverKeys = Array.Empty<string>();

    partial void OnStageCoverKeysChanged(IReadOnlyList<string> value)
    {
        OnPropertyChanged(nameof(StageFrontKey));
        OnPropertyChanged(nameof(StageMidKey));
        OnPropertyChanged(nameof(StageBackKey));
    }

    public string? StageFrontKey => StageCoverKeys.Count > 0 ? StageCoverKeys[0] : null;

    public string? StageMidKey => StageCoverKeys.Count > 1 ? StageCoverKeys[1] : null;

    public string? StageBackKey => StageCoverKeys.Count > 2 ? StageCoverKeys[2] : null;

    public ObservableCollection<RunSlice> RunSlices { get; } = new();

    public ObservableCollection<RunChapter> RunChapters { get; } = new();

    [ObservableProperty]
    private double _runSliceWidth = 22;

    public bool HasRun => RunSlices.Count > 1;

    private double _runAvailable;

    public void LayoutRun(double available)
    {
        _runAvailable = available;
        int gaps = RunChapters.Count(c => c.Gap);
        double usable = Math.Max(0, available - gaps * 8);
        double width = RunSlices.Count == 0 ? 22 : Math.Clamp(usable / RunSlices.Count - 2, 3, 40);
        RunSliceWidth = width;
        foreach (var chapter in RunChapters)
        {
            chapter.Width = Math.Max(0, chapter.Count * (width + 2) + (chapter.Gap ? 8 : 0));
        }
    }

    private void RebuildRun()
    {
        RunSlices.Clear();
        RunChapters.Clear();
        int next = _rows.FindIndex(r => r.IsNextUp);
        string? previous = null;
        var chapters = new List<(string Label, int Count, bool Gap)>();
        for (int i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            string label = row.Item.GroupLabel ?? string.Empty;
            bool gap = i > 0 && !string.Equals(label, previous, StringComparison.Ordinal);
            if (i == 0 || gap)
            {
                chapters.Add((label, 0, gap));
            }

            chapters[^1] = (chapters[^1].Label, chapters[^1].Count + 1, chapters[^1].Gap);
            RunSlices.Add(new RunSlice { Index = i, Row = row, IsNext = i == next, GapBefore = gap, Chapter = label });
            previous = label;
        }

        foreach (var (label, count, gap) in chapters)
        {
            RunChapters.Add(new RunChapter { Label = label, Count = count, Gap = gap });
        }

        OnPropertyChanged(nameof(HasRun));
        OnPropertyChanged(nameof(HasChapterLabels));
        if (_runAvailable > 0)
        {
            LayoutRun(_runAvailable);
        }
    }

    public bool HasChapterLabels => RunChapters.Any(c => c.Label.Length > 0);

    public event EventHandler<object>? ScrollToItemRequested;

    [RelayCommand]
    private void JumpToSlice(RunSlice? slice)
    {
        if (slice is null || _activeReadingListId is not int id)
        {
            return;
        }

        if (IsCoversMode)
        {
            ScrollToItemRequested?.Invoke(this, CoverTiles.FirstOrDefault(t => t.Row == slice.Row)!);
            return;
        }

        if (_collapsedByList.TryGetValue(id, out var set) && slice.Chapter.Length > 0 && set.Remove(slice.Chapter))
        {
            RebuildPath();
        }

        var target = PathItems.FirstOrDefault(p => p is PathIssueItem pi && pi.Row == slice.Row || p is UpNextItem un && un.Row == slice.Row);
        if (target is null)
        {
            return;
        }

        SetPeek(target);
        ScrollToItemRequested?.Invoke(this, target);
    }

    [RelayCommand]
    private void JumpToChapter(RunChapter? chapter)
    {
        if (chapter is null || _activeReadingListId is not int id || IsCoversMode)
        {
            return;
        }

        if (_collapsedByList.TryGetValue(id, out var set) && set.Remove(chapter.Label))
        {
            RebuildPath();
        }

        var header = PathItems.OfType<ChapterHeaderItem>().FirstOrDefault(h => h.Label == chapter.Label);
        if (header is not null)
        {
            ScrollToItemRequested?.Invoke(this, header);
        }
    }

    [RelayCommand]
    private void TogglePeek(PathItem? item)
    {
        if (item is null)
        {
            return;
        }

        bool was = item is PathIssueItem p ? p.IsPeeked : item is UpNextItem u && u.IsPeeked;
        ClearPeek();
        if (!was)
        {
            SetPeek(item);
        }
    }

    private void ClearPeek()
    {
        foreach (var existing in PathItems)
        {
            switch (existing)
            {
                case PathIssueItem { IsPeeked: true } pi:
                    pi.IsPeeked = false;
                    break;
                case UpNextItem { IsPeeked: true } un:
                    un.IsPeeked = false;
                    break;
            }
        }
    }

    private void SetPeek(PathItem item)
    {
        ClearPeek();
        switch (item)
        {
            case PathIssueItem pi:
                pi.IsPeeked = true;
                break;
            case UpNextItem un:
                un.IsPeeked = true;
                break;
        }
    }

    [RelayCommand]
    private void MarkRowRead(ReadingListItemRowViewModel? row)
    {
        if (row is not null)
        {
            ToggleReadRow(row);
        }
    }

    [ObservableProperty]
    private bool _isChecksOpen;

    public int ChecksCount => (HasOverlap ? 1 : 0) + (HasCanonicalPanel ? 1 : 0) + (HasRebuildNote ? 1 : 0) + (HasChronologyCheck ? 1 : 0);

    public bool ShowChecksSummary => ChecksCount > 1 && !IsChecksOpen;

    public bool ShowChecksBody => ChecksCount > 0 && !ShowChecksSummary;

    public bool ShowChecksCollapse => ChecksCount > 1 && IsChecksOpen;

    public string ChecksTitle => $"{ChecksCount} things to check";

    public string ChecksSummaryText
    {
        get
        {
            var parts = new List<string>();
            if (HasOverlap)
            {
                parts.Add(CurrentOverlap is { } o ? $"{o.Shared} issues shared with {o.Name}" : "overlaps another list");
            }

            if (HasCanonicalPanel)
            {
                parts.Add("ComicVine differs");
            }

            if (HasRebuildNote)
            {
                parts.Add("a rebuild note");
            }

            if (HasChronologyCheck)
            {
                parts.Add("out of story order");
            }

            return string.Join(" · ", parts);
        }
    }

    [RelayCommand]
    private void ToggleChecks() => IsChecksOpen = !IsChecksOpen;

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        switch (e.PropertyName)
        {
            case nameof(HasOverlap):
            case nameof(HasCanonicalPanel):
            case nameof(HasRebuildNote):
            case nameof(HasChronologyCheck):
            case nameof(IsChecksOpen):
            case nameof(CurrentOverlap):
                OnPropertyChanged(nameof(ChecksCount));
                OnPropertyChanged(nameof(ShowChecksSummary));
                OnPropertyChanged(nameof(ShowChecksBody));
                OnPropertyChanged(nameof(ShowChecksCollapse));
                OnPropertyChanged(nameof(ChecksTitle));
                OnPropertyChanged(nameof(ChecksSummaryText));
                break;
            case nameof(TotalCount):
            case nameof(ReadCount):
                OnPropertyChanged(nameof(ProgressText));
                break;
            case nameof(MissingCount):
                OnPropertyChanged(nameof(MissingLabel));
                OnPropertyChanged(nameof(HasMissing));
                break;
            case nameof(ForecastSuffix):
                OnPropertyChanged(nameof(ForecastText));
                OnPropertyChanged(nameof(HasForecastText));
                break;
            case nameof(IsEditing):
            case nameof(HasContinueTarget):
                OnPropertyChanged(nameof(ShowSlimContinue));
                break;
            case nameof(TypeCaption):
                OnPropertyChanged(nameof(StageEyebrow));
                break;
            case nameof(SelectedArcSource):
                OnPropertyChanged(nameof(ArcSourceMarkKeyForSearch));
                break;
        }
    }

    public string? ArcSourceMarkKeyForSearch => ReadingListSourceRegistry.GetMarkKey(SelectedArcSource.Key);

    public ObservableCollection<MoveFolderChoice> MoveFolderChoices { get; } = new();

    private void RefreshMoveFolderChoices()
    {
        MoveFolderChoices.Clear();
        foreach (var (id, label) in GetMoveTargets?.Invoke() ?? Array.Empty<(int?, string)>())
        {
            MoveFolderChoices.Add(new MoveFolderChoice(id, label.TrimStart(), id == FolderId));
        }
    }

    [RelayCommand]
    private void MoveToFolderChoice(MoveFolderChoice? choice)
    {
        if (choice is not null && _activeReadingListId is int id && choice.Id != FolderId)
        {
            MoveToFolder?.Invoke(id, choice.Id);
            Dispatcher.UIThread.Post(Reload);
        }
    }

    [RelayCommand]
    private async Task DeleteList()
    {
        if (_activeReadingListId is not int listId)
        {
            return;
        }

        string name = ListName;
        if (_dialogs is not null && !await _dialogs.ConfirmAsync($"Delete the reading list \"{name}\"? The comics themselves stay in your library.",
                title: "Delete reading list", confirmLabel: "Delete", isDestructive: true))
        {
            return;
        }

        Paperbunkr.Data.Entities.ReadingList? snapshot;
        int? folder = FolderId;
        using (var context = PaperbunkrDb.CreateContext())
        {
            snapshot = ReadingListSnapshot.Capture(context, listId);
            if (context.ReadingLists.Find(listId) is { } list)
            {
                context.ReadingLists.Remove(list);
                context.SaveChanges();
            }
        }

        _activeReadingListId = null;
        OnPropertyChanged(nameof(IsListOpen));
        _openGallery(folder);
        if (snapshot is not null)
        {
            ReadingListToasts.OfferUndo(ShowToast, "List deleted", $"\"{name}\" was deleted.", () =>
            {
                int restored;
                using (var context = PaperbunkrDb.CreateContext())
                {
                    restored = ReadingListSnapshot.Restore(context, snapshot, snapshot.Name, dropSourceLinks: false, snapshot.FolderId, snapshot.SortOrder);
                }

                _openList(restored);
            });
        }
    }

    [RelayCommand]
    private void DuplicateList()
    {
        if (_activeReadingListId is not int listId)
        {
            return;
        }

        int copy;
        string name;
        using (var context = PaperbunkrDb.CreateContext())
        {
            if (ReadingListSnapshot.Capture(context, listId) is not { } snapshot)
            {
                return;
            }

            name = snapshot.Name + " (copy)";
            copy = ReadingListSnapshot.Restore(context, snapshot, name, dropSourceLinks: true, snapshot.FolderId, sortOrder: null);
        }

        ReadingListToasts.Notify(ShowToast, "List duplicated", $"Opened \"{name}\".");
        _openList(copy);
    }

    private void OfferRemoveUndo(int listId, IReadOnlyList<ReadingListItemSnapshot> snapshots)
    {
        if (snapshots.Count == 0)
        {
            return;
        }

        string what = snapshots.Count == 1 ? "1 issue was removed." : $"{snapshots.Count} issues were removed.";
        ReadingListToasts.OfferUndo(ShowToast, "Removed from the list", what, () =>
        {
            using (var context = PaperbunkrDb.CreateContext())
            {
                ReadingListSnapshot.RestoreItems(context, listId, snapshots);
            }

            if (_activeReadingListId == listId)
            {
                Reload();
            }
        });
    }
}
