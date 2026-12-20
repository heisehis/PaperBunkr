using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services.Scheduling;
using Paperbunkr.Data;
using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public sealed class ReleaseRowViewModel
{
    public required int ReleaseId { get; init; }
    public required int SeriesId { get; init; }
    public required string Title { get; init; }

    public string? Subtitle { get; init; }
    public RemoteCoverSource Cover { get; init; } = new(null);

    public bool IsFollowed { get; init; }

    public bool IsTaken { get; init; }

    public bool IsOwned { get; init; }

    public bool IsHidden { get; init; }
    public bool CanHide => !IsHidden;

    public bool CanFollow => !IsFollowed && !IsHidden;
    public bool CanRequest => !IsTaken && !IsOwned && !IsHidden;

    public bool PrimaryIsRequest => CanRequest;
    public bool PrimaryIsFollow => !CanRequest && CanFollow;

    public bool MenuHasFollow => CanRequest && CanFollow;

    public string StatusText => IsHidden ? "Hidden" : IsOwned ? "In your library" : IsTaken ? "Wanted" : IsFollowed ? "Following" : string.Empty;
    public bool HasStatus => IsHidden || IsOwned || IsTaken || IsFollowed;
    public bool ShowOwnedMark => IsOwned && !IsHidden;

    public DateTime? FocDate { get; init; }
    public string? FocDateText => FocDate is { } d ? $"FOC {d:MMM d}" : null;
    public bool HasFocDate => FocDate is not null;

    public bool IsNewNumberOne { get; init; }

    public bool IsOnMetronPullList { get; init; }

    public ReleaseFormat Format { get; init; }

    public string? ProviderBadge { get; init; }
    public bool HasProviderBadge => ProviderBadge is not null;
    public bool ShowMetronPullTag => IsOnMetronPullList && ProviderBadge?.Contains("Metron", StringComparison.Ordinal) != true;
}

public sealed partial class ReleaseChipViewModel : ObservableObject
{
    public ReleaseChipViewModel(string key, string label)
    {
        Key = key;
        Label = label;
    }

    public string Key { get; }
    public string Label { get; }

    [ObservableProperty] private bool _isActive;

    [ObservableProperty] private int _count;
}

public sealed class ReleaseDayViewModel
{
    public required DateTime Date { get; init; }
    public required IReadOnlyList<ReleaseRowViewModel> Rows { get; init; }
    public string Title => Date.ToString("dddd, MMM d", CultureInfo.CurrentCulture);
    public bool IsReleaseDay => Date.DayOfWeek == DayOfWeek.Wednesday;
    public string DayName => Date.ToString("dddd", CultureInfo.CurrentCulture);
    public string DateText => Date.ToString("d MMM", CultureInfo.CurrentCulture);
    public string CountText => Rows.Count == 1 ? "1 release" : $"{Rows.Count} releases";
}

public sealed class CalendarDayViewModel
{
    public required DateTime Date { get; init; }
    public bool InMonth { get; init; }
    public bool IsToday { get; init; }

    public bool IsInWeek { get; init; }
    public bool HasReleases { get; init; }
    public bool HasFollowed { get; init; }
    public string DayText => Date.Day.ToString(CultureInfo.CurrentCulture);
    public string AutomationName => Date.ToString("dddd, MMMM d", CultureInfo.CurrentCulture) + (HasReleases ? ", has releases" : string.Empty);
}

public sealed partial class WantedScreenViewModel
{
    public const string AllPublishers = "All publishers";

    public const string ReleaseChipAll = "all";
    public const string ReleaseChipNewSeries = "new";

    public IReadOnlyList<ReleaseChipViewModel> ReleaseChips { get; } = new[]
    {
        new ReleaseChipViewModel(ReleaseChipAll, "All") { IsActive = true },
        new ReleaseChipViewModel(ReleaseChipNewSeries, "New #1s"),
        new ReleaseChipViewModel(nameof(ReleaseFormat.Ongoing), "Ongoing"),
        new ReleaseChipViewModel(nameof(ReleaseFormat.Limited), "Limited"),
        new ReleaseChipViewModel(nameof(ReleaseFormat.OneShot), "One-shot"),
        new ReleaseChipViewModel(nameof(ReleaseFormat.Collected), "Collected"),
        new ReleaseChipViewModel(nameof(ReleaseFormat.Other), "Other"),
    };

    [ObservableProperty] private string _releaseChip = ReleaseChipAll;

    [ObservableProperty] private bool _hasReleaseFormats;

    private readonly HashSet<int> _metronPullSeries = new();
    private readonly HashSet<int> _metronPullWatched = new();

    partial void OnReleaseChipChanged(string value)
    {
        foreach (var chip in ReleaseChips)
        {
            chip.IsActive = chip.Key == value;
        }

        ReloadReleases();
    }

    [RelayCommand]
    private void SetReleaseChip(ReleaseChipViewModel chip) => ReleaseChip = chip.Key;

    private void LoadMetronPullList(PaperbunkrDbContext context)
    {
        _metronPullSeries.Clear();
        _metronPullWatched.Clear();
        var settings = context.GetOrCreateAppSettings();
        if (!settings.MetronSyncEnabled || !settings.MetronSyncPullList)
        {
            return;
        }

        foreach (var link in context.MetronSyncLinks.AsNoTracking().Where(l => l.Kind == MetronSyncKind.PullListSeries && l.State == MetronSyncState.Synced))
        {
            _metronPullSeries.Add(link.RemoteId);
            _metronPullWatched.Add(link.LocalId);
        }
    }

    private bool OnMetronPullList(PullListRelease release) =>
        release.Provider == ComicProvider.Metron && _metronPullSeries.Contains(release.SeriesId);

    private bool MatchesReleaseChip(bool isNewNumberOne, ReleaseFormat format) => ReleaseChip switch
    {
        ReleaseChipAll => true,
        ReleaseChipNewSeries => isNewNumberOne,
        var key => Enum.TryParse<ReleaseFormat>(key, out var wanted) && format == wanted,
    };

    public ObservableCollection<ReleaseDayViewModel> ReleaseDays { get; } = new();
    public ObservableCollection<CalendarDayViewModel> CalendarDays { get; } = new();

    public bool HasNoReleases => ReleaseDays.Count == 0;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(ReleaseWeekLabel), nameof(ReleaseWeekCaption), nameof(IsViewingThisWeek))]
    private DateTime _releaseWeekStart;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(CalendarTitle))]
    private DateTime _calendarMonth;

    [ObservableProperty] private bool _isCalendarOpen;

    [ObservableProperty] private bool _isReleasesLoading;

    [ObservableProperty] private bool _releaseLoadFailed;

    [ObservableProperty] private int _releaseCount;

    [ObservableProperty] private string _releasePublisherText = AllPublishers;

    [ObservableProperty] private bool _releasesFollowedOnly;

    [ObservableProperty] private bool _releasesShowHidden;

    [ObservableProperty] private IReadOnlyList<string> _releasePublisherNames = new[] { AllPublishers };

    [ObservableProperty] private string _releasesEmptyText = string.Empty;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(StatusChipText))] private string _releaseFreshnessText = string.Empty;

    [ObservableProperty] private string? _releaseFreshnessTip;

    public const string AutoUpdateOffTip = "The “Fetch weekly releases” task is switched off under Preferences → Automation, so the list doesn't update by itself. The week you open is still fetched, and Refresh fetches it again.";

    public string ReleaseWeekLabel => WeekLabel(ReleaseWeekStart);
    public string ReleaseWeekCaption => WeekTitle(ReleaseWeekStart, _today());
    public bool IsViewingThisWeek => ReleaseWeekStart == WeekStart(_today());
    public string CalendarTitle => CalendarMonth.ToString("MMMM yyyy", CultureInfo.CurrentCulture);

    private DateTime? _releasesRefreshedAt;
    private string _releaseSignature = string.Empty;
    private readonly HashSet<DateTime> _fetchedWeeks = new();
    private CancellationTokenSource? _weekFetch;
    private Dictionary<DateTime, (int Count, bool Followed)> _releaseDayInfo = new();

    partial void OnReleasePublisherTextChanged(string value) => ReloadReleases();

    partial void OnReleasesFollowedOnlyChanged(bool value) => ReloadReleases();

    partial void OnReleasesShowHiddenChanged(bool value) => ReloadReleases();

    partial void OnActiveTabChanged(WantedTab value)
    {
        if (value == WantedTab.Releases)
        {
            _ = GoToWeekAsync(ReleaseWeekStart);
        }
        else if (value == WantedTab.ThisWeek)
        {
            using var context = _createContext();
            LoadMetronPullList(context);
            LoadThisWeek(context, _today());
        }
    }

    private void ReloadReleases()
    {
        using var context = _createContext();
        LoadReleases(context, _today());
        OnPropertyChanged(nameof(HasNoReleases));
        OnPropertyChanged(nameof(ReleaseFilterCount));
        OnPropertyChanged(nameof(HasReleaseFilterCount));
    }

    private void LoadReleases(PaperbunkrDbContext context, DateTime today)
    {
        var releases = context.PullListReleases.AsNoTracking().OrderBy(r => r.StoreDate).ThenBy(r => r.SeriesName).ThenBy(r => r.IssueNumber).ToList();
        var listProvider = PullListService.ListProvider(context);
        bool mixed = releases.Any(r => r.Provider == ComicProvider.VerseDB);
        var shownProviders = releases.Select(r => r.Provider).Append(listProvider).Distinct().ToList();
        var seriesInfo = context.ReleaseSeries.AsNoTracking().Where(m => shownProviders.Contains(m.Provider)).ToDictionary(m => (m.Provider, m.SeriesId));
        var publishers = seriesInfo.Values.Select(m => m.Publisher).Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!)
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
        var names = new[] { AllPublishers }.Concat(publishers).ToList();
        if (!names.SequenceEqual(ReleasePublisherNames))
        {
            ReleasePublisherNames = names;
        }

        var followed = new Dictionary<(ComicProvider, int), WatchedSeries>();
        var tracked = new Dictionary<(ComicProvider, int), WatchedSeries>();
        foreach (var watched in context.WatchedSeries.AsNoTracking().ToList())
        {
            foreach (var provider in shownProviders)
            {
                if (PullListService.ListSeriesIdFor(context, watched, provider) is not int listId)
                {
                    continue;
                }

                tracked[(provider, listId)] = watched;
                if (watched.WatchFutureReleases && !watched.IsPaused)
                {
                    followed[(provider, listId)] = watched;
                }
            }
        }

        var wantedNumbers = context.WantedIssues.AsNoTracking()
            .Where(w => w.Status != WantedIssueStatus.Ignored && w.Status != WantedIssueStatus.Failed && w.Status != WantedIssueStatus.Imported)
            .Select(w => new { w.WatchedSeriesId, w.IssueNumber }).ToList();
        var library = new LibraryMatcher(context);
        var findText = FindText.Trim();
        var weekFrom = ReleaseWeekStart.Date;
        var weekTo = weekFrom.AddDays(6);
        var publisherCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var chipTally = new List<(bool IsNew, ReleaseFormat Format)>();
        int weekTotal = 0;

        bool publisherFilter = !string.Equals(ReleasePublisherText, AllPublishers, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(ReleasePublisherText);
        var rows = new List<(DateTime Date, ReleaseRowViewModel Row)>();
        foreach (var merged in ReleaseMerge.Collapse(releases))
        {
            var release = merged.Release;
            var twin = merged.Twin;
            seriesInfo.TryGetValue((release.Provider, release.SeriesId), out var info);
            bool inWeek = release.StoreDate.Date >= weekFrom && release.StoreDate.Date <= weekTo;
            if (inWeek && (!release.IsHidden || ReleasesShowHidden))
            {
                weekTotal++;
                if (!string.IsNullOrWhiteSpace(info?.Publisher))
                {
                    publisherCounts[info!.Publisher!] = publisherCounts.GetValueOrDefault(info.Publisher!) + 1;
                }
            }

            if (publisherFilter && !string.Equals(info?.Publisher, ReleasePublisherText, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (release.IsHidden && !ReleasesShowHidden)
            {
                continue;
            }

            if (findText.Length > 0 && $"{release.SeriesName} #{release.IssueNumber}".IndexOf(findText, StringComparison.OrdinalIgnoreCase) < 0)
            {
                continue;
            }

            bool isFollowed = followed.ContainsKey((release.Provider, release.SeriesId))
                || (twin is not null && followed.ContainsKey((twin.Provider, twin.SeriesId)));
            if (ReleasesFollowedOnly && !isFollowed)
            {
                continue;
            }

            var format = NewIssueRules.FormatOf(info?.SeriesType);
            bool isNewNumberOne = NewIssueRules.IsNewNumberOne(release.IssueNumber, info?.SeriesType);
            if (inWeek)
            {
                chipTally.Add((isNewNumberOne, format));
            }

            if (!MatchesReleaseChip(isNewNumberOne, format))
            {
                continue;
            }

            if (!tracked.TryGetValue((release.Provider, release.SeriesId), out var watchedSeries) && twin is not null)
            {
                tracked.TryGetValue((twin.Provider, twin.SeriesId), out watchedSeries);
            }
            bool isOwned = library.OwnsRelease(release, info?.YearBegan, watchedSeries?.SeriesId);
            bool isTaken = isOwned
                || (watchedSeries is not null && wantedNumbers.Any(w => w.WatchedSeriesId == watchedSeries.Id && IssueNumbers.Equal(w.IssueNumber, release.IssueNumber)));

            rows.Add((release.StoreDate.Date, new ReleaseRowViewModel
            {
                ReleaseId = release.Id,
                SeriesId = release.SeriesId,
                Title = $"{release.SeriesName} #{release.IssueNumber}",
                Subtitle = info?.Publisher,
                Cover = new RemoteCoverSource(release.CoverImageUrl),
                IsFollowed = isFollowed,
                IsTaken = isTaken,
                IsOwned = isOwned,
                IsHidden = release.IsHidden,
                FocDate = release.FocDate,
                IsNewNumberOne = isNewNumberOne,
                IsOnMetronPullList = OnMetronPullList(release) || (twin is not null && OnMetronPullList(twin)),
                ProviderBadge = ReleaseMerge.Badge(merged, mixed),
                Format = format,
            }));
        }

        foreach (var chip in ReleaseChips)
        {
            chip.Count = chip.Key switch
            {
                ReleaseChipAll => chipTally.Count,
                ReleaseChipNewSeries => chipTally.Count(t => t.IsNew),
                var key => Enum.TryParse<ReleaseFormat>(key, out var wantedFormat) ? chipTally.Count(t => t.Format == wantedFormat) : 0,
            };
        }

        SyncPublisherChoices(publisherCounts, weekTotal);

        HasReleaseFormats = listProvider != ComicProvider.ComicVine && seriesInfo.Values.Any(m => m.SeriesType is not null);

        var settings = context.GetOrCreateAcquisitionSettings();
        if (settings.PullListRefreshedAt != _releasesRefreshedAt)
        {
            _releasesRefreshedAt = settings.PullListRefreshedAt;
            _fetchedWeeks.Clear();
        }

        var weekStart = ReleaseWeekStart.Date;
        var weekEnd = weekStart.AddDays(6);
        var weekRows = rows.Where(r => r.Date >= weekStart && r.Date <= weekEnd).ToList();

        string signature = weekStart.Ticks + "|" + string.Join(",", weekRows.Select(r => $"{r.Row.ReleaseId}:{r.Row.IsTaken}:{r.Row.IsFollowed}:{r.Row.IsHidden}:{r.Row.IsOnMetronPullList}:{r.Row.IsOwned}:{r.Row.ProviderBadge}"));
        if (signature != _releaseSignature)
        {
            _releaseSignature = signature;
            Fill(ReleaseDays, weekRows.GroupBy(r => r.Date).OrderBy(g => g.Key)
                .Select(g => new ReleaseDayViewModel { Date = g.Key, Rows = g.Select(r => r.Row).ToList() }));
        }

        ReleaseCount = weekRows.Count;
        _releaseDayInfo = rows.GroupBy(r => r.Date).ToDictionary(g => g.Key, g => (g.Count(), g.Any(r => r.Row.IsFollowed)));
        BuildCalendar(today);

        var weekFetchedAt = releases.Where(r => r.StoreDate.Date >= weekStart && r.StoreDate.Date <= weekEnd).Select(r => (DateTime?)r.FetchedAt).Max();
        var updatedAt = weekFetchedAt ?? settings.PullListRefreshedAt;
        bool autoUpdateOff = !settings.Enabled && !WeeklyTaskEnabled(context);
        string freshness = updatedAt is DateTime at
            ? $"{ComicProviderFactory.DisplayName(listProvider)} · updated {Ago(DateTime.UtcNow - at)}"
            : string.Empty;
        ReleaseFreshnessText = autoUpdateOff
            ? (freshness.Length == 0 ? "Auto-update off" : freshness + " · auto-update off")
            : freshness;
        ReleaseFreshnessTip = autoUpdateOff ? AutoUpdateOffTip : null;
        if (ReleaseSourceStatus.VerseDb is { } verseDbStatus)
        {
            ReleaseFreshnessText = ReleaseFreshnessText.Length == 0 ? verseDbStatus : $"{ReleaseFreshnessText} · {verseDbStatus}";
            ReleaseFreshnessTip = ReleaseFreshnessTip is null ? verseDbStatus : $"{verseDbStatus}\n{ReleaseFreshnessTip}";
        }

        var hasSource = ComicProviderFactory.IsAvailable(context, ComicProvider.VerseDB) || ComicProviderFactory.IsAvailable(context, ComicProvider.Metron) || ComicProviderFactory.IsAvailable(context, ComicProvider.ComicVine);
        bool weekHasAny = releases.Any(r => r.StoreDate.Date >= weekStart && r.StoreDate.Date <= weekEnd);
        ReleasesEmptyText = ReleaseLoadFailed
            ? "Couldn't load this week. Check your connection and the login under Preferences → Connections, then try again."
            : weekHasAny
                ? "Nothing matches these filters."
                : !hasSource
                    ? "The weekly pull list comes from Metron, or from ComicVine when Metron is not connected. Save either under Preferences → Connections and it fills in on the next check."
                    : releases.Count == 0 && settings.PullListRefreshedAt is null
                        ? "Nothing fetched yet. Press Refresh, or wait for the next automatic check."
                        : "No releases this week.";
    }

    private static bool WeeklyTaskEnabled(PaperbunkrDbContext context) =>
        context.ScheduledTaskStates.AsNoTracking().Where(s => s.TaskId == ScheduledTaskCatalog.WeeklyReleases).Select(s => (bool?)s.Enabled).FirstOrDefault()
        ?? ScheduledTaskCatalog.All.First(t => t.Id == ScheduledTaskCatalog.WeeklyReleases).DefaultEnabled;

    private void BuildCalendar(DateTime today)
    {
        var month = new DateTime(CalendarMonth == default ? WeekStart(today).Year : CalendarMonth.Year, CalendarMonth == default ? WeekStart(today).Month : CalendarMonth.Month, 1);
        var first = WeekStart(month);
        var weekStart = ReleaseWeekStart.Date;
        Fill(CalendarDays, Enumerable.Range(0, 42).Select(i =>
        {
            var date = first.AddDays(i);
            _releaseDayInfo.TryGetValue(date, out var info);
            return new CalendarDayViewModel
            {
                Date = date,
                InMonth = date.Month == month.Month,
                IsToday = date == today.Date,
                IsInWeek = date >= weekStart && date <= weekStart.AddDays(6),
                HasReleases = info.Count > 0,
                HasFollowed = info.Followed,
            };
        }));
    }

    private static string Ago(TimeSpan span) => span.TotalMinutes < 1 ? "just now"
        : span.TotalMinutes < 60 ? $"{(int)span.TotalMinutes}m ago"
        : span.TotalHours < 48 ? $"{(int)span.TotalHours}h ago"
        : $"{(int)span.TotalDays}d ago";

    private static DateTime WeekStart(DateTime date)
    {
        int offset = ((int)date.DayOfWeek + 6) % 7;
        return date.Date.AddDays(-offset);
    }

    private static string WeekLabel(DateTime weekStart)
    {
        var end = weekStart.AddDays(6);
        return weekStart.Month == end.Month
            ? $"{weekStart.ToString("MMM d", CultureInfo.CurrentCulture)} – {end.Day}"
            : $"{weekStart.ToString("MMM d", CultureInfo.CurrentCulture)} – {end.ToString("MMM d", CultureInfo.CurrentCulture)}";
    }

    private static string WeekTitle(DateTime weekStart, DateTime today)
    {
        int weeks = (int)((weekStart - WeekStart(today)).TotalDays / 7);
        return weeks switch
        {
            0 => "This week",
            1 => "Next week",
            -1 => "Last week",
            _ => string.Empty,
        };
    }

    private bool NeedsWeekFetch(DateTime weekStart) =>
        !PullListService.CacheCovers(_releasesRefreshedAt, DateTime.UtcNow, _today(), weekStart, weekStart.AddDays(6))
        && !_fetchedWeeks.Contains(weekStart);

    private async Task GoToWeekAsync(DateTime weekStart, bool force = false)
    {
        _weekFetch?.Cancel();
        _weekFetch = null;
        IsReleasesLoading = false;
        ReleaseLoadFailed = false;
        ReleaseWeekStart = weekStart;
        CalendarMonth = new DateTime(weekStart.AddDays(3).Year, weekStart.AddDays(3).Month, 1);
        ReloadReleases();
        if (!force && !NeedsWeekFetch(weekStart))
        {
            return;
        }

        var cts = new CancellationTokenSource();
        _weekFetch = cts;
        IsReleasesLoading = true;
        bool fetched = false;
        try
        {
            fetched = await _fetchReleases(weekStart, weekStart.AddDays(6), cts.Token);
            if (!cts.IsCancellationRequested)
            {
                _fetchedWeeks.Add(weekStart);
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (ComicVineException ex)
        {
            ReleaseLoadFailed = true;
            Notify(ex.Message, isError: true);
        }
        finally
        {
            if (ReferenceEquals(_weekFetch, cts))
            {
                _weekFetch = null;
                IsReleasesLoading = false;
            }
        }

        if (!cts.IsCancellationRequested && ReleaseWeekStart == weekStart && (fetched || ReleaseLoadFailed))
        {
            ReloadReleases();
        }
    }

    [RelayCommand] private Task PreviousWeekAsync() => GoToWeekAsync(ReleaseWeekStart.AddDays(-7));

    [RelayCommand] private Task NextWeekAsync() => GoToWeekAsync(ReleaseWeekStart.AddDays(7));

    [RelayCommand] private Task ThisWeekAsync() => GoToWeekAsync(WeekStart(_today()));

    [RelayCommand] private Task RefreshReleaseWeekAsync() => GoToWeekAsync(ReleaseWeekStart, force: true);

    public void RefreshFromInput()
    {
        Refresh();
        if (IsReleasesTab)
        {
            RefreshReleaseWeekCommand.Execute(null);
        }
        else if (IsThisWeekTab)
        {
            RefreshReleasesCommand.Execute(null);
        }
    }

    [RelayCommand] private void ToggleCalendar() => IsCalendarOpen = !IsCalendarOpen;

    [RelayCommand]
    private void PreviousMonth()
    {
        CalendarMonth = CalendarMonth.AddMonths(-1);
        BuildCalendar(_today());
    }

    [RelayCommand]
    private void NextMonth()
    {
        CalendarMonth = CalendarMonth.AddMonths(1);
        BuildCalendar(_today());
    }

    [RelayCommand]
    private async Task PickDateAsync(CalendarDayViewModel day)
    {
        await Task.Yield();
        IsCalendarOpen = false;
        await GoToWeekAsync(WeekStart(day.Date));
    }

    private static WatchedSeries TrackForRelease(PaperbunkrDbContext context, PullListRelease release, bool follow)
    {
        var existing = context.WatchedSeries.AsEnumerable().FirstOrDefault(w => PullListService.ListSeriesIdFor(context, w, release.Provider) == release.SeriesId);
        if (existing is not null)
        {
            if (follow && !existing.WatchFutureReleases)
            {
                WantedService.SetWatchFutureReleases(context, existing.Id, true);
            }

            return existing;
        }

        var info = context.ReleaseSeries.Find(release.Provider, release.SeriesId);
        var volume = new ComicVineVolume(release.SeriesId, info?.Name ?? release.SeriesName, info?.Publisher, info?.YearBegan, 0, null);
        int? localSeriesId = context.Series.AsEnumerable().FirstOrDefault(s => SeriesNames.Same(s.Name, volume.Name))?.Id;
        return WantedService.TrackVolume(context, volume, localSeriesId, follow, release.Provider);
    }

    [RelayCommand]
    private void RequestRelease(ReleaseRowViewModel row) => _post(() =>
    {
        string message;
        using (var context = _createContext())
        {
            var release = context.PullListReleases.Find(row.ReleaseId);
            if (release is null)
            {
                return;
            }

            var watched = TrackForRelease(context, release, follow: false);
            var made = WantedService.RequestFromRelease(context, watched, release);
            message = made is null ? $"{row.Title} is already wanted or in your library." : $"Requested {row.Title}.";
        }

        Notify(message, isError: false);
        Refresh();
    });

    [RelayCommand]
    private void FollowReleaseSeries(ReleaseRowViewModel row) => _post(() =>
    {
        string name;
        int requested;
        using (var context = _createContext())
        {
            var release = context.PullListReleases.Find(row.ReleaseId);
            if (release is null)
            {
                return;
            }

            var watched = TrackForRelease(context, release, follow: true);
            name = watched.Name;
            requested = PullListService.PromoteFollowedReleases(context, _today());
        }

        Notify(requested > 0 ? $"Following {name}: requested {requested} upcoming issue{(requested == 1 ? string.Empty : "s")}." : $"Following {name}: new issues will be requested automatically.", isError: false);
        Refresh();
    });

    [RelayCommand]
    private void HideRelease(ReleaseRowViewModel row) => _post(() => SetReleaseHidden(row, hidden: true));

    [RelayCommand]
    private void RestoreRelease(ReleaseRowViewModel row) => _post(() => SetReleaseHidden(row, hidden: false));

    private void SetReleaseHidden(ReleaseRowViewModel row, bool hidden)
    {
        using (var context = _createContext())
        {
            var release = context.PullListReleases.Find(row.ReleaseId);
            if (release is null)
            {
                return;
            }

            release.IsHidden = hidden;
            foreach (var twin in context.PullListReleases.Where(r => r.Provider != release.Provider).AsEnumerable().Where(r => ReleaseMerge.SameIssue(release, r)))
            {
                twin.IsHidden = hidden;
            }

            context.SaveChanges();
        }

        Notify(hidden ? $"Hid {row.Title}. Turn on Show hidden to bring it back." : $"Restored {row.Title}.", isError: false);
        Refresh();
    }
}
