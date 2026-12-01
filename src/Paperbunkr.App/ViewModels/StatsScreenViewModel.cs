using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public partial class StatsScreenViewModel : ViewModelBase
{
    private readonly Action<string> _goLibraryWithSearch;
    public Action<string>? GoCreator { get; set; }
    private readonly Func<DateTime> _nowUtc;
    private readonly Dictionary<InsightsRange, StatsSnapshot> _cache = new();

    public StatsScreenViewModel(
        Action<string> goLibraryWithSearch,
        IReadingEventRecorder? readingEventRecorder = null,
        Func<DateTime>? nowUtc = null)
    {
        _goLibraryWithSearch = goLibraryWithSearch;
        _nowUtc = nowUtc ?? (() => DateTime.UtcNow);

        if (readingEventRecorder is not null)
        {
            readingEventRecorder.ReadingEventRecorded += () =>
            {
                _cache.Clear();
                InvalidateReadingDerived();
                if (IsActive)
                {
                    Refresh();
                }
            };
        }
    }

    public bool IsActive { get; set; }

    [ObservableProperty]
    private InsightsRange _range = InsightsRange.Days90;

    [ObservableProperty]
    private StatsSnapshot? _snapshot;

    [ObservableProperty]
    private TrendDisplay? _finishedTrend;

    [ObservableProperty]
    private TrendDisplay? _paceTrend;

    [ObservableProperty]
    private TrendDisplay? _avgToFinishTrend;

    [ObservableProperty]
    private GrowthMeasure _growthMeasure = GrowthMeasure.Issues;

    public IReadOnlyList<GrowthMeasureOption> GrowthMeasureOptions { get; } = new[]
    {
        new GrowthMeasureOption(GrowthMeasure.Issues, "Issues") { IsActive = true },
        new GrowthMeasureOption(GrowthMeasure.Series, "Series"),
    };

    [RelayCommand]
    private void SetGrowthMeasure(GrowthMeasure value)
    {
        GrowthMeasure = value;
        foreach (var option in GrowthMeasureOptions)
        {
            option.IsActive = option.Value == value;
        }
    }

    partial void OnGrowthMeasureChanged(GrowthMeasure value) => RaiseChartsChangedIfReady();

    [ObservableProperty]
    private BacklogScope _burnDownScope = BacklogScope.Comics;

    public IReadOnlyList<BacklogScopeOption> BurnDownScopeOptions { get; } = new[]
    {
        new BacklogScopeOption(BacklogScope.Comics, "Comics") { IsActive = true },
        new BacklogScopeOption(BacklogScope.Books, "Books"),
        new BacklogScopeOption(BacklogScope.All, "All"),
    };

    [RelayCommand]
    private void SetBurnDownScope(BacklogScope value)
    {
        BurnDownScope = value;
        foreach (var option in BurnDownScopeOptions)
        {
            option.IsActive = option.Value == value;
        }
    }

    partial void OnBurnDownScopeChanged(BacklogScope value)
    {
        OnPropertyChanged(nameof(HasBurnDownData));
        OnPropertyChanged(nameof(BurnDownStatusText));
        RaiseChartsChangedIfReady();
    }

    public BurnDownData? BurnDownFor(StatsSnapshot? snapshot) =>
        snapshot?.BurnDownByScope is { } byScope && byScope.TryGetValue(BurnDownScope, out var scoped) ? scoped : snapshot?.BurnDown;

    private void RaiseChartsChangedIfReady()
    {
        if (Snapshot is { } snap)
        {
            ChartsChanged?.Invoke(snap);
        }
    }

    public IReadOnlyList<RangeOption> RangeOptions { get; } = new[]
    {
        new RangeOption(InsightsRange.Days30, "30d"),
        new RangeOption(InsightsRange.Days90, "90d") { IsActive = true },
        new RangeOption(InsightsRange.Months12, "12mo"),
        new RangeOption(InsightsRange.AllTime, "All time"),
    };

    [RelayCommand]
    private void SetRange(InsightsRange value) => Range = value;

    [ObservableProperty]
    private TrendsGroup _selectedTrendsGroup = TrendsGroup.Activity;

    public IReadOnlyList<TrendsGroupOption> TrendsGroupOptions { get; } = new[]
    {
        new TrendsGroupOption(TrendsGroup.Activity, "Activity") { IsActive = true },
        new TrendsGroupOption(TrendsGroup.Composition, "Composition"),
        new TrendsGroupOption(TrendsGroup.TopLists, "Top Lists"),
    };

    public bool IsActivityGroupSelected => SelectedTrendsGroup == TrendsGroup.Activity;

    public bool IsCompositionGroupSelected => SelectedTrendsGroup == TrendsGroup.Composition;

    public bool IsTopListsGroupSelected => SelectedTrendsGroup == TrendsGroup.TopLists;

    [RelayCommand]
    private void SetTrendsGroup(TrendsGroup value) => SelectedTrendsGroup = value;

    partial void OnSelectedTrendsGroupChanged(TrendsGroup value)
    {
        foreach (var option in TrendsGroupOptions)
        {
            option.IsActive = option.Value == value;
        }

        OnPropertyChanged(nameof(IsActivityGroupSelected));
        OnPropertyChanged(nameof(IsCompositionGroupSelected));
        OnPropertyChanged(nameof(IsTopListsGroupSelected));
        EnsureGroupLoaded();
    }

    public bool HasPaceData => Snapshot?.Pace.Any(b => b.Finished > 0 || b.Pages > 0) == true;

    public bool HasBurnDownData => BurnDownFor(Snapshot) is { IsCleared: true } or { HasEnoughHistory: true };

    public string BurnDownStatusText => BurnDownFor(Snapshot) switch
    {
        { IsCleared: true } => "No backlog - all caught up",
        { ProjectedClearDate: { } date } => $"Projected clear: {date:MMM d, yyyy}",
        { HasEnoughHistory: true } => "Not currently trending down",
        _ => string.Empty,
    };

    public bool HasRatings => Snapshot?.Ratings.Any(r => r.Count > 0) == true;

    public bool HasHeatmapData => (Snapshot?.Heatmap.Count ?? 0) > 0;

    public bool HasGrowthData => (Snapshot?.LibraryGrowth.Points.Count ?? 0) > 0;

    public bool HasPublicationYearData => (Snapshot?.PublicationYear.Count ?? 0) > 0;

    public bool HasTopAuthors => (Snapshot?.TopAuthors.Count ?? 0) > 0;

    public bool HasTopArtists => (Snapshot?.TopArtists.Count ?? 0) > 0;

    public int CompositionMax => Math.Max(1, Snapshot?.Composition.ByPublisher.Select(s => s.Count).DefaultIfEmpty(1).Max() ?? 1);

    public int TopAuthorsMax => Math.Max(1, Snapshot?.TopAuthors.Select(s => s.Count).DefaultIfEmpty(1).Max() ?? 1);

    public int TopArtistsMax => Math.Max(1, Snapshot?.TopArtists.Select(s => s.Count).DefaultIfEmpty(1).Max() ?? 1);

    public int TopTagsMax => Math.Max(1, Snapshot?.Composition.ByTags.Select(s => s.Count).DefaultIfEmpty(1).Max() ?? 1);

    public int TopGenresMax => Math.Max(1, Snapshot?.Composition.ByGenre.Select(s => s.Count).DefaultIfEmpty(1).Max() ?? 1);

    partial void OnRangeChanged(InsightsRange value)
    {
        foreach (var option in RangeOptions)
        {
            option.IsActive = option.Value == value;
        }

        Refresh();
    }

    public void Refresh()
    {
        if (!_cache.TryGetValue(Range, out var snap))
        {
            using var context = PaperbunkrDb.CreateContext();
            snap = StatsResolver.Build(context, Range, _nowUtc());
            _cache[Range] = snap;
        }

        Snapshot = snap;
        LoadRhythm();
        EnsureGroupLoaded();
        FinishedTrend = ToDisplay(snap.Trend?.FinishedItems);
        PaceTrend = ToDisplay(snap.Trend?.AvgIssuesPerDay);
        AvgToFinishTrend = ToDisplay(snap.Trend?.AvgDaysToComplete);

        foreach (var name in new[]
        {
            nameof(HasPaceData), nameof(HasBurnDownData), nameof(BurnDownStatusText), nameof(HasRatings), nameof(HasHeatmapData), nameof(HasGrowthData),
            nameof(HasPublicationYearData), nameof(HasTopAuthors), nameof(HasTopArtists),
            nameof(CompositionMax), nameof(TopAuthorsMax), nameof(TopArtistsMax), nameof(TopTagsMax), nameof(TopGenresMax),
        })
        {
            OnPropertyChanged(name);
        }

        ChartsChanged?.Invoke(snap);
    }

    public event Action<StatsSnapshot>? ChartsChanged;

    [RelayCommand]
    private void OpenLibraryFilter(string? value)
    {
        if (!string.IsNullOrWhiteSpace(value) && value != "Unknown")
        {
            _goLibraryWithSearch(value);
        }
    }

    [RelayCommand]
    private void OpenCreator(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name == "Unknown") return;
        if (GoCreator is { } open) open(name);
        else _goLibraryWithSearch(name);
    }

    private static TrendDisplay? ToDisplay(TileTrend? t)
    {
        if (t is null)
        {
            return null;
        }

        if (t.ShowNew)
        {
            return new TrendDisplay(IsUp: true, "new", t.IsGoodDirection, t.SparklinePoints);
        }

        double pct = t.PercentChange ?? 0;
        return new TrendDisplay(IsUp: pct >= 0, $"{Math.Abs(pct):0}%", t.IsGoodDirection, t.SparklinePoints);
    }
}

public sealed record TrendDisplay(bool IsUp, string Text, bool IsGood, IReadOnlyList<double> Sparkline);

public sealed partial class RangeOption : ObservableObject
{
    public RangeOption(InsightsRange value, string label)
    {
        Value = value;
        Label = label;
    }

    public InsightsRange Value { get; }

    public string Label { get; }

    [ObservableProperty]
    private bool _isActive;
}

public enum GrowthMeasure { Series, Issues }

public sealed partial class GrowthMeasureOption : ObservableObject
{
    public GrowthMeasureOption(GrowthMeasure value, string label)
    {
        Value = value;
        Label = label;
    }

    public GrowthMeasure Value { get; }

    public string Label { get; }

    [ObservableProperty]
    private bool _isActive;
}

public sealed partial class BacklogScopeOption : ObservableObject
{
    public BacklogScopeOption(BacklogScope value, string label)
    {
        Value = value;
        Label = label;
    }

    public BacklogScope Value { get; }

    public string Label { get; }

    [ObservableProperty]
    private bool _isActive;
}

public enum TrendsGroup { Activity, Composition, TopLists }

public sealed partial class TrendsGroupOption : ObservableObject
{
    public TrendsGroupOption(TrendsGroup value, string label)
    {
        Value = value;
        Label = label;
    }

    public TrendsGroup Value { get; }

    public string Label { get; }

    [ObservableProperty]
    private bool _isActive;
}
