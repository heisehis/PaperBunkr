using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data;
using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public sealed partial class WatchedSeriesRowViewModel : ObservableObject
{
    public WatchedSeriesRowViewModel(bool watchFutureReleases) => _watchFutureReleases = watchFutureReleases;

    public required int Id { get; init; }

    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private string? _subtitle;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanOpen))]
    private int? _seriesId;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(CountsText))]
    private int _missingCount;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(CountsText))]
    private int _wantedCount;

    [ObservableProperty] private bool _isMetron;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasProviderBadge), nameof(ShowMetronPullChip))]
    private string? _providerBadge;

    public bool HasProviderBadge => !string.IsNullOrEmpty(ProviderBadge);

    public bool ShowMetronPullChip => IsOnMetronPullList && ProviderBadge?.Contains("Metron", StringComparison.Ordinal) != true;
    [ObservableProperty] private RemoteCoverSource _cover = new(null);

    private string? _coverUrl;

    public bool CanOpen => SeriesId is not null;
    public string CountsText => $"{MissingCount} missing · {WantedCount} wanted";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(PausedTag), nameof(HasPausedTag), nameof(StopsAfterTag), nameof(HasStopsAfterTag))]
    private bool _isPaused;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(PausedTag))]
    private WatchedSeriesPauseReason _pausedReason;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(PausedTag), nameof(StopsAfterTag), nameof(HasStopsAfterTag))]
    private string? _stopAfterIssue;

    [ObservableProperty] private bool _pauseWhenEnded = true;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowMetronPullChip))] private bool _isOnMetronPullList;
    [ObservableProperty] private string _detailText = string.Empty;

    public string? PausedTag => !IsPaused ? null : PausedReason switch
    {
        WatchedSeriesPauseReason.StoppedAfter => $"Stopped at #{StopAfterIssue}",
        WatchedSeriesPauseReason.SeriesEnded => "Ended · paused",
        _ => "Paused",
    };

    public bool HasPausedTag => PausedTag is not null;

    public string? StopsAfterTag => !IsPaused && !string.IsNullOrWhiteSpace(StopAfterIssue) ? $"Stops after #{StopAfterIssue}" : null;

    public bool HasStopsAfterTag => StopsAfterTag is not null;

    public bool IsTrackedOnly => !WatchFutureReleases;

    internal void ApplyRules(bool isPaused, WatchedSeriesPauseReason reason, string? stopAfter, bool pauseWhenEnded, bool onMetron, string detail)
    {
        IsPaused = isPaused;
        PausedReason = reason;
        StopAfterIssue = stopAfter;
        PauseWhenEnded = pauseWhenEnded;
        IsOnMetronPullList = onMetron;
        DetailText = detail;
    }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsTrackedOnly))]
    private bool _watchFutureReleases;

    public event Action<WatchedSeriesRowViewModel>? FollowChanged;

    private bool _loading;

    partial void OnWatchFutureReleasesChanged(bool value)
    {
        if (!_loading)
        {
            FollowChanged?.Invoke(this);
        }
    }

    internal void Update(string name, string? subtitle, int? seriesId, bool isMetron, string? coverUrl, int missing, int wanted, bool follow)
    {
        Name = name;
        Subtitle = subtitle;
        SeriesId = seriesId;
        IsMetron = isMetron;
        MissingCount = missing;
        WantedCount = wanted;
        if (!string.Equals(_coverUrl, coverUrl, StringComparison.Ordinal))
        {
            _coverUrl = coverUrl;
            Cover = new RemoteCoverSource(coverUrl);
        }

        _loading = true;
        try
        {
            WatchFutureReleases = follow;
        }
        finally
        {
            _loading = false;
        }
    }
}

public sealed partial class PullListHeaderViewModel : ObservableObject
{
    public PullListHeaderViewModel(string key) => Key = key;

    public string Key { get; }

    [ObservableProperty] private string _text = string.Empty;
}

public sealed class VolumeResultViewModel
{
    public required ComicVineVolume Volume { get; init; }
    public string Title => Volume.StartYear is int year ? $"{Volume.Name} ({year})" : Volume.Name;
    public string Subtitle => $"{Volume.Publisher ?? "Unknown publisher"} · {Volume.CountOfIssues} issues";
    public bool IsTracked { get; init; }

    public bool IsBestMatch { get; init; }

    public RemoteCoverSource Cover { get; init; } = new(null);

    public const int PageSize = 15;
}

public sealed partial class WantedScreenViewModel
{
    public ObservableCollection<WatchedSeriesRowViewModel> SeriesRows { get; } = new();

    public ObservableCollection<object> PullListItems { get; } = new();

    private readonly PullListHeaderViewModel _followingHeader = new("following");
    private readonly PullListHeaderViewModel _trackedHeader = new("tracked");

    [ObservableProperty] private int _followingCount;
    public ObservableCollection<VolumeResultViewModel> SearchResults { get; } = new();

    public bool HasNoSeries => SeriesRows.Count == 0;
    public bool HasSearchResults => SearchResults.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SeriesSearchWatermark), nameof(HasSeriesProviderCredentials))]
    private string _seriesProviderText = "ComicVine";

    public static IReadOnlyList<string> ProviderNames => SeriesMissingIssuesViewModel.ProviderNames;

    public string SeriesSearchWatermark => $"Search {ComicProviderFactory.DisplayName(ComicProviderFactory.Parse(SeriesProviderText))}, e.g. Spawn";

    public bool HasSeriesProviderCredentials
    {
        get
        {
            using var context = _createContext();
            return ComicProviderFactory.IsAvailable(context, ComicProviderFactory.Parse(SeriesProviderText));
        }
    }

    [ObservableProperty]
    private string _seriesSearchText = string.Empty;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasSeriesSearchMessage))]
    private string _seriesSearchMessage = string.Empty;

    public bool HasSeriesSearchMessage => !string.IsNullOrEmpty(SeriesSearchMessage);

    private void LoadSeries(PaperbunkrDbContext context)
    {
        var known = SeriesRows.ToDictionary(r => r.Id);
        var desired = new List<WatchedSeriesRowViewModel>();
        var all = context.WatchedSeries.AsEnumerable()
            .OrderBy(w => w.WatchFutureReleases ? 0 : 1).ThenBy(w => w.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var today = _today().Date;
        var listProvider = PullListService.ListProvider(context);
        var upcomingReleases = context.PullListReleases.Where(r => r.StoreDate >= today).OrderBy(r => r.StoreDate).ToList();

        var issueCovers = context.WantedIssues.Where(w => w.CoverImageUrl != null).OrderBy(w => w.Id).AsEnumerable()
            .GroupBy(w => w.WatchedSeriesId).ToDictionary(g => g.Key, g => g.First().CoverImageUrl);
        var cachedCovers = PullListService.CachedCovers(context, all.Where(w => w.Provider == ComicProvider.Metron).Select(w => w.ExternalVolumeId));
        var providerBadges = WatchedSeriesSources.Badges(context, all);

        foreach (var watched in all)
        {
            string subtitle = string.Join(" · ", new[] { watched.Publisher, watched.StartYear?.ToString(CultureInfo.InvariantCulture) }.Where(s => !string.IsNullOrEmpty(s)));
            int missing = WantedService.GetMissing(context, watched).Count;
            int wanted = context.WantedIssues.Count(w => w.WatchedSeriesId == watched.Id && w.Status == WantedIssueStatus.Wanted);
            if (!known.Remove(watched.Id, out var row))
            {
                row = new WatchedSeriesRowViewModel(watched.WatchFutureReleases) { Id = watched.Id };
                row.FollowChanged += OnFollowChanged;
            }

            row.Update(watched.Name, subtitle, watched.SeriesId, watched.Provider == ComicProvider.Metron,
                watched.CoverImageUrl ?? issueCovers.GetValueOrDefault(watched.Id) ?? cachedCovers.GetValueOrDefault(watched.ExternalVolumeId),
                missing, wanted, watched.WatchFutureReleases);
            row.ProviderBadge = providerBadges.GetValueOrDefault(watched.Id);
            row.ApplyRules(watched.IsPaused, watched.PausedReason, watched.StopAfterIssue, watched.PauseWhenEnded,
                _metronPullWatched.Contains(watched.Id),
                DetailFor(context, watched, subtitle, missing, wanted, listProvider, upcomingReleases, today));
            desired.Add(row);
        }

        foreach (var gone in known.Values)
        {
            gone.FollowChanged -= OnFollowChanged;
        }

        SyncList(SeriesRows, desired);

        RebuildPullItems();
        OnPropertyChanged(nameof(HasNoSeries));
    }

    private static string DetailFor(PaperbunkrDbContext context, WatchedSeries watched, string subtitle, int missing, int wanted,
        ComicProvider listProvider, IReadOnlyList<PullListRelease> upcomingReleases, DateTime today)
    {
        var parts = new List<string>();
        if (!string.IsNullOrEmpty(subtitle))
        {
            parts.Add(subtitle);
        }

        if (watched.WatchFutureReleases)
        {
            var culture = CultureInfo.CurrentCulture;
            var releaseProvider = watched.Provider == ComicProvider.VerseDB ? ComicProvider.VerseDB : listProvider;
            var next = PullListService.ListSeriesIdFor(context, watched, releaseProvider) is int listId
                ? upcomingReleases.FirstOrDefault(r => r.Provider == releaseProvider && r.SeriesId == listId)
                : null;
            if (next is not null)
            {
                parts.Add($"next #{next.IssueNumber} {next.StoreDate.ToString("ddd MMM d", culture)}");
            }
            else if (context.CatalogIssues.Where(c => c.WatchedSeriesId == watched.Id && c.StoreDate != null && c.StoreDate >= today)
                         .OrderBy(c => c.StoreDate).FirstOrDefault() is { } catalogNext)
            {
                parts.Add($"next #{catalogNext.IssueNumber} {catalogNext.StoreDate!.Value.ToString("ddd MMM d", culture)}");
            }
            else
            {
                parts.Add("nothing announced");
            }

            if (wanted > 0)
            {
                parts.Add($"{wanted} wanted");
            }
        }
        else
        {
            parts.Add($"{missing} missing · {wanted} wanted");
        }

        return string.Join(" · ", parts);
    }

    [RelayCommand]
    private void ToggleFollow(WatchedSeriesRowViewModel row)
    {
        row.WatchFutureReleases = !row.WatchFutureReleases;
        _post(Refresh);
    }

    [RelayCommand]
    private void TogglePause(WatchedSeriesRowViewModel row) => _post(() =>
    {
        using (var context = _createContext())
        {
            FollowRules.SetPaused(context, row.Id, !row.IsPaused);
        }

        Notify(row.IsPaused ? $"Resumed {row.Name}: new issues will be requested again." : $"Paused {row.Name}: no new issues will be requested until you resume it.", isError: false);
        Refresh();
    });

    [RelayCommand]
    private void TogglePauseWhenEnded(WatchedSeriesRowViewModel row) => _post(() =>
    {
        using (var context = _createContext())
        {
            FollowRules.SetPauseWhenEnded(context, row.Id, !row.PauseWhenEnded);
            FollowRules.Apply(context);
        }

        Refresh();
    });

    [RelayCommand]
    private void StopAfter(WatchedSeriesRowViewModel row) =>
        _promptText(row.StopAfterIssue, $"Stop following {row.Name} after issue…", "Enter an issue number, or leave it empty to keep following.", value => _post(() => ApplyStopAfter(row.Id, value)));

    internal void ApplyStopAfter(int watchedSeriesId, string? value)
    {
        string? number = string.IsNullOrWhiteSpace(value) ? null : value.Trim().TrimStart('#');
        if (number is not null && !double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
        {
            Notify("Enter an issue number, like 360.", isError: true);
            return;
        }

        using (var context = _createContext())
        {
            FollowRules.SetStopAfter(context, watchedSeriesId, number);
            FollowRules.Apply(context);
        }

        Refresh();
    }

    [RelayCommand]
    private void OpenSeries(WatchedSeriesRowViewModel row)
    {
        if (row.SeriesId is int seriesId)
        {
            _openSeries(seriesId);
        }
    }

    [RelayCommand]
    private async Task SearchSeriesAsync(CancellationToken cancellationToken)
    {
        var query = SeriesSearchText.Trim();
        if (query.Length == 0)
        {
            return;
        }

        SeriesSearchMessage = string.Empty;
        var provider = ComicProviderFactory.Parse(SeriesProviderText);
        HashSet<int> tracked;
        using (var context = _createContext())
        {
            if (!ComicProviderFactory.IsAvailable(context, provider))
            {
                SeriesSearchMessage = ComicProviderFactory.MissingCredentialsMessage(provider).Replace("first.", "to search for series.");
                return;
            }

            tracked = context.WatchedSeries.Where(w => w.Provider == provider).Select(w => w.ExternalVolumeId).ToHashSet();
        }

        try
        {
            var volumes = await VolumeSearchService.SearchAndRankAsync(_createProvider(provider), query, new LocalSeriesHints(query), cancellationToken);
            if (provider == ComicProvider.Metron && volumes.Count > 0)
            {
                using var coverContext = _createContext();
                var covers = PullListService.CachedCovers(coverContext, volumes.Take(VolumeResultViewModel.PageSize).Select(r => r.Volume.Id));
                volumes = volumes.Select(r => covers.TryGetValue(r.Volume.Id, out var url) ? r with { Volume = r.Volume with { ImageUrl = url } } : r).ToList();
            }

            Fill(SearchResults, volumes.Take(VolumeResultViewModel.PageSize).Select((r, i) => new VolumeResultViewModel { Volume = r.Volume, IsTracked = tracked.Contains(r.Volume.Id), IsBestMatch = i == 0 && volumes.Count > 1, Cover = new RemoteCoverSource(r.Volume.ImageUrl) }));
            OnPropertyChanged(nameof(HasSearchResults));
            SeriesSearchMessage = volumes.Count == 0 ? $"No {ComicProviderFactory.DisplayName(provider)} series found for \"{query}\"." : string.Empty;
        }
        catch (ComicVineException ex)
        {
            SeriesSearchMessage = ex.Message;
        }
    }

    [RelayCommand]
    private async Task TrackVolumeAsync(VolumeResultViewModel result, CancellationToken cancellationToken)
    {
        var provider = ComicProviderFactory.Parse(SeriesProviderText);
        using (var check = _createContext())
        {
            if (!ComicProviderFactory.IsAvailable(check, provider))
            {
                SeriesSearchMessage = ComicProviderFactory.MissingCredentialsMessage(provider);
                return;
            }
        }

        try
        {
            var issues = await _createProvider(provider).GetVolumeIssuesAsync(result.Volume.Id, cancellationToken);

            int missing;
            using (var context = _createContext())
            {
                int? seriesId = context.Series.AsEnumerable().FirstOrDefault(s => SeriesNames.Same(s.Name, result.Volume.Name))?.Id;
                var watched = WantedService.TrackVolume(context, result.Volume, seriesId, watchFutureReleases: false, provider);
                WantedService.RefreshCatalog(context, watched, issues);
                missing = WantedService.GetMissing(context, watched).Count;
            }

            _post(() =>
            {
                Refresh();
                Fill(SearchResults, SearchResults.Select(r => new VolumeResultViewModel { Volume = r.Volume, IsTracked = r.IsTracked || r.Volume.Id == result.Volume.Id, IsBestMatch = r.IsBestMatch, Cover = r.Cover }));
                Notify($"Tracking {result.Title}: {missing} of {issues.Count} issues missing.", isError: false);
            });
        }
        catch (ComicVineException ex)
        {
            SeriesSearchMessage = ex.Message;
        }
    }

    [RelayCommand]
    private async Task UntrackSeriesAsync(WatchedSeriesRowViewModel row)
    {
        string wanted = row.WantedCount switch
        {
            0 => string.Empty,
            1 => " Its 1 wanted issue is dropped.",
            var n => $" Its {n} wanted issues are dropped.",
        };
        if (!await _confirm($"Stop tracking {row.Name}?{wanted} Issues already in your library are not touched.", "Untrack"))
        {
            return;
        }

        _post(() =>
        {
            using (var context = _createContext())
            {
                var watched = context.WatchedSeries.FirstOrDefault(w => w.Id == row.Id);
                if (watched is not null)
                {
                    context.WatchedSeries.Remove(watched);
                    context.SaveChanges();
                }
            }

            Refresh();
            Notify($"No longer tracking {row.Name}.", isError: false);
        });
    }

    private void OnFollowChanged(WatchedSeriesRowViewModel row)
    {
        using var context = _createContext();
        WantedService.SetWatchFutureReleases(context, row.Id, row.WatchFutureReleases);
        Notify(row.WatchFutureReleases
            ? $"Following {row.Name}: new issues will be requested automatically."
            : $"No longer following {row.Name}.", isError: false);
    }
}
