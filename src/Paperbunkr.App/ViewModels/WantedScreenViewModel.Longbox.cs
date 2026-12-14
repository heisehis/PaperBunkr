using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data;
using Paperbunkr.Data.Acquisition;

namespace Paperbunkr.App.ViewModels;

public enum PullSegment
{
    All,
    Following,
    TrackedOnly,
    Paused,
}

public sealed class StageDayViewModel
{
    public required string Label { get; init; }
    public required int Count { get; init; }
    public bool IsToday { get; init; }
    public bool IsPast { get; init; }
    public bool HasCount => Count > 0;
}

public sealed partial class PublisherChoiceViewModel : ObservableObject
{
    public PublisherChoiceViewModel(string name) => Name = name;

    public string Name { get; }

    [ObservableProperty] private int _count;

    [ObservableProperty] private bool _isActive;
}

public sealed partial class WantedScreenViewModel
{
    public ObservableCollection<StageDayViewModel> StageDays { get; } = new();

    public ObservableCollection<PublisherChoiceViewModel> PublisherChoices { get; } = new();

    [ObservableProperty] private string _stageDay = string.Empty;

    [ObservableProperty] private string _stageDate = string.Empty;

    [ObservableProperty] private string _stageLabel = string.Empty;

    [ObservableProperty] private string _stageMeta = string.Empty;

    [ObservableProperty] private string _stageSub = string.Empty;

    [ObservableProperty] private bool _hasStagePull;

    [ObservableProperty] private string _findText = string.Empty;

    [ObservableProperty] private bool _isStatusOpen;

    [ObservableProperty] private bool _isFiltersOpen;

    [ObservableProperty] private bool _isSortOpen;

    [ObservableProperty] private bool _isOverflowOpen;

    [ObservableProperty] private bool _isTrackOpen;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsPullAll), nameof(IsPullFollowing), nameof(IsPullTracked), nameof(IsPullPaused))]
    private PullSegment _pullSegment = PullSegment.All;

    public bool IsPullAll => PullSegment == PullSegment.All;
    public bool IsPullFollowing => PullSegment == PullSegment.Following;
    public bool IsPullTracked => PullSegment == PullSegment.TrackedOnly;
    public bool IsPullPaused => PullSegment == PullSegment.Paused;

    [ObservableProperty] private int _pullAllCount;
    [ObservableProperty] private int _pullFollowingCount;
    [ObservableProperty] private int _pullTrackedCount;
    [ObservableProperty] private int _pullPausedCount;

    public bool HasNoPullMatches => SeriesRows.Count > 0 && PullListItems.Count == 0;

    public string StatusChipText => IsSearching
        ? PrimaryActionText
        : !HasReleaseSource
            ? "No release source"
            : string.IsNullOrEmpty(ReleaseFreshnessText) ? "Releases connected" : ReleaseFreshnessText;

    public bool IsStatusBad => !HasReleaseSource;

    public bool IsStatusWarn => HasReleaseSource && ShowDownloadHint;

    public bool IsStatusOk => !IsStatusBad && !IsStatusWarn;

    public int ReleaseFilterCount =>
        (!string.Equals(ReleasePublisherText, AllPublishers, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(ReleasePublisherText) ? 1 : 0)
        + (ReleasesFollowedOnly ? 1 : 0)
        + (ReleasesShowHidden ? 1 : 0);

    public bool HasReleaseFilterCount => ReleaseFilterCount > 0;

    partial void OnFindTextChanged(string value)
    {
        if (ActiveTab == WantedTab.ThisWeek && !string.IsNullOrWhiteSpace(value))
        {
            ActiveTab = WantedTab.Releases;
        }

        ReloadReleases();
        RebuildPullItems();
        RebuildQueue();
    }

    partial void OnPullSegmentChanged(PullSegment value) => RebuildPullItems();

    private WatchedSeriesRowViewModel? _stopAfterRow;

    [ObservableProperty] private bool _isStopAfterOpen;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(StopAfterHint))]
    private string _stopAfterValue = string.Empty;

    [ObservableProperty] private string _stopAfterTitle = string.Empty;

    [ObservableProperty] private string _stopAfterSeriesName = string.Empty;

    [ObservableProperty] private string _stopAfterSummary = string.Empty;

    [ObservableProperty] private RemoteCoverSource _stopAfterCover = new(null);

    [ObservableProperty] private bool _canClearStopAfter;

    public string StopAfterHint => string.IsNullOrWhiteSpace(StopAfterValue)
        ? "Leave the number empty to keep following with no end."
        : $"Issues up to #{StopAfterValue.Trim().TrimStart('#')} keep being requested, then the series pauses.";

    [RelayCommand]
    private void EditStopAfter(WatchedSeriesRowViewModel row)
    {
        _stopAfterRow = row;
        StopAfterTitle = $"Stop following {row.Name} after…";
        StopAfterSeriesName = row.Name;
        StopAfterSummary = row.DetailText;
        StopAfterCover = row.Cover;
        CanClearStopAfter = !string.IsNullOrWhiteSpace(row.StopAfterIssue);
        var next = System.Text.RegularExpressions.Regex.Match(row.DetailText ?? string.Empty, @"next #(\S+)");
        StopAfterValue = !string.IsNullOrWhiteSpace(row.StopAfterIssue) ? row.StopAfterIssue! : next.Success ? next.Groups[1].Value : string.Empty;
        IsStopAfterOpen = true;
    }

    [RelayCommand]
    private void StepStopAfter(string delta)
    {
        double current = double.TryParse(StopAfterValue.Trim().TrimStart('#'), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
        double next = Math.Max(1, Math.Floor(current) + (delta == "-1" ? -1 : 1));
        StopAfterValue = next.ToString("0", CultureInfo.InvariantCulture);
    }

    [RelayCommand]
    private void SaveStopAfter()
    {
        var row = _stopAfterRow;
        string value = StopAfterValue;
        IsStopAfterOpen = false;
        if (row is not null)
        {
            _post(() => ApplyStopAfter(row.Id, value));
        }
    }

    [RelayCommand]
    private void ClearStopAfter()
    {
        var row = _stopAfterRow;
        IsStopAfterOpen = false;
        if (row is not null)
        {
            _post(() => ApplyStopAfter(row.Id, null));
        }
    }

    [RelayCommand]
    private void CancelStopAfter() => IsStopAfterOpen = false;

    private bool MatchesFind(string text) =>
        string.IsNullOrWhiteSpace(FindText) || text.IndexOf(FindText.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;

    [RelayCommand]
    private void SetPullSegment(string name)
    {
        if (Enum.TryParse<PullSegment>(name, out var segment))
        {
            PullSegment = segment;
        }
    }

    [RelayCommand]
    private void ClearFind() => FindText = string.Empty;

    [RelayCommand]
    private void ToggleStatus() => IsStatusOpen = !IsStatusOpen;

    [RelayCommand]
    private void ToggleFilters() => IsFiltersOpen = !IsFiltersOpen;

    [RelayCommand]
    private void ToggleSort() => IsSortOpen = !IsSortOpen;

    [RelayCommand]
    private void ToggleOverflow() => IsOverflowOpen = !IsOverflowOpen;

    [RelayCommand]
    private void ToggleTrack() => IsTrackOpen = !IsTrackOpen;

    [RelayCommand]
    private void ToggleFollowedOnly() => ReleasesFollowedOnly = !ReleasesFollowedOnly;

    [RelayCommand]
    private void ToggleShowHidden() => ReleasesShowHidden = !ReleasesShowHidden;

    [RelayCommand]
    private void SetPublisher(PublisherChoiceViewModel choice) => _post(() => ReleasePublisherText = choice.Name);

    [RelayCommand]
    private void SetQueueSort(string name) => _post(() =>
    {
        IsSortOpen = false;
        QueueSortText = name;
    });

    [RelayCommand]
    private void ClearReleaseFilters()
    {
        ReleasePublisherText = AllPublishers;
        ReleasesFollowedOnly = false;
        ReleasesShowHidden = false;
        ReleaseChip = ReleaseChipAll;
        FindText = string.Empty;
    }

    private void SyncPublisherChoices(Dictionary<string, int> counts, int total)
    {
        var existing = PublisherChoices.ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);
        var desired = new List<PublisherChoiceViewModel>();
        foreach (var name in ReleasePublisherNames)
        {
            if (!existing.TryGetValue(name, out var choice))
            {
                choice = new PublisherChoiceViewModel(name);
            }

            choice.Count = string.Equals(name, AllPublishers, StringComparison.OrdinalIgnoreCase) ? total : counts.GetValueOrDefault(name);
            choice.IsActive = string.Equals(name, ReleasePublisherText, StringComparison.OrdinalIgnoreCase);
            desired.Add(choice);
        }

        SyncList(PublisherChoices, desired);
    }

    private void RebuildPullItems()
    {
        var rows = SeriesRows.ToList();
        PullAllCount = rows.Count;
        PullFollowingCount = rows.Count(r => r.WatchFutureReleases && !r.IsPaused);
        PullTrackedCount = rows.Count(r => !r.WatchFutureReleases);
        PullPausedCount = rows.Count(r => r.WatchFutureReleases && r.IsPaused);
        FollowingCount = rows.Count(r => r.WatchFutureReleases);

        var shown = rows.Where(r => MatchesFind(r.Name)).ToList();
        List<WatchedSeriesRowViewModel> following;
        List<WatchedSeriesRowViewModel> trackedOnly;
        switch (PullSegment)
        {
            case PullSegment.Following:
                following = shown.Where(r => r.WatchFutureReleases && !r.IsPaused).ToList();
                trackedOnly = new();
                break;
            case PullSegment.TrackedOnly:
                following = new();
                trackedOnly = shown.Where(r => !r.WatchFutureReleases).ToList();
                break;
            case PullSegment.Paused:
                following = shown.Where(r => r.WatchFutureReleases && r.IsPaused).ToList();
                trackedOnly = new();
                break;
            default:
                following = shown.Where(r => r.WatchFutureReleases).ToList();
                trackedOnly = shown.Where(r => !r.WatchFutureReleases).ToList();
                break;
        }

        string followingTitle = PullSegment == PullSegment.Paused ? "PAUSED" : "FOLLOWING";
        _followingHeader.Text = $"{followingTitle} · {following.Count}";
        _trackedHeader.Text = $"TRACKED ONLY · {trackedOnly.Count}";
        var items = new List<object>();
        if (following.Count > 0)
        {
            items.Add(_followingHeader);
            items.AddRange(following);
        }

        if (trackedOnly.Count > 0)
        {
            items.Add(_trackedHeader);
            items.AddRange(trackedOnly);
        }

        SyncList(PullListItems, items);
        OnPropertyChanged(nameof(HasNoPullMatches));
    }

    private void BuildStage(PaperbunkrDbContext context, WeeklyDigestResult digest, DateTime today)
    {
        var culture = CultureInfo.CurrentCulture;
        var wednesday = digest.WeekStart.AddDays(2);
        StageDay = wednesday.ToString("dddd", culture);
        StageDate = wednesday.ToString("d MMMM", culture);
        StageLabel = today.Date == wednesday ? "New comic day" : today.Date < wednesday ? $"Out {wednesday.ToString("dddd", culture)}" : "Out this week";
        HasStagePull = digest.PullList.Count > 0;
        string issues = digest.PullList.Count == 1 ? "1 issue" : $"{digest.PullList.Count} issues";
        StageMeta = digest.Cost is { } cost ? $"{issues} from your pull list · {WeeklyDigest.FormatCost(cost)}" : $"{issues} from your pull list";
        int following = context.WatchedSeries.Count(w => w.WatchFutureReleases);
        string weekEnd = digest.WeekStart.AddDays(6).ToString("d MMM", culture);
        string weekRange = digest.WeekStart.Month == digest.WeekStart.AddDays(6).Month
            ? $"{digest.WeekStart.Day}–{weekEnd}"
            : $"{digest.WeekStart.ToString("d MMM", culture)} – {weekEnd}";
        StageSub = following == 0 ? $"Not following anything yet · Week of {weekRange}" : $"Following {following} series · Week of {weekRange}";

        var days = new List<StageDayViewModel>();
        for (int i = 0; i < 7; i++)
        {
            var day = digest.WeekStart.AddDays(i);
            days.Add(new StageDayViewModel
            {
                Label = day.ToString("ddd d", culture),
                Count = digest.PullList.Count(d => d.Release.StoreDate.Date == day),
                IsToday = day == today.Date,
                IsPast = day < today.Date,
            });
        }

        Fill(StageDays, days);
    }
}
