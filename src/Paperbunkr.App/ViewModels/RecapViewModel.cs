using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public partial class RecapViewModel : ViewModelBase
{
    private readonly Func<DateTime> _nowUtc;
    private readonly Dictionary<int, RecapSnapshot> _cache = new();
    private bool _yearInitialized;
    private bool _isRefreshing;

    public RecapViewModel(IReadingEventRecorder? readingEventRecorder = null, Func<DateTime>? nowUtc = null)
    {
        _nowUtc = nowUtc ?? (() => DateTime.UtcNow);

        if (readingEventRecorder is not null)
        {
            readingEventRecorder.ReadingEventRecorded += () =>
            {
                _cache.Clear();
                if (IsActive)
                {
                    Refresh();
                }
            };
        }
    }

    public bool IsActive { get; set; }

    [ObservableProperty]
    private int _selectedYear;

    [ObservableProperty]
    private RecapSnapshot? _snapshot;

    public IReadOnlyList<YearOption> YearOptions { get; private set; } = Array.Empty<YearOption>();

    public IReadOnlyList<RecapTile> Tiles { get; private set; } = Array.Empty<RecapTile>();

    public RecapTile ItemsFinishedTile => TileAt(0);

    public RecapTile PagesReadTile => TileAt(1);

    public RecapTile LongestStreakTile => TileAt(2);

    public RecapTile BusiestDayTile => TileAt(3);

    public RecapTile TopSeriesTile => TileAt(4);

    public RecapTile TopWriterTile => TileAt(5);

    public RecapTile TopArtistTile => TileAt(6);

    public RecapTile HighestRatedTile => TileAt(7);

    public RecapTile MostRereadTile => TileAt(8);

    private RecapTile TileAt(int index) => index < Tiles.Count ? Tiles[index] : new RecapTile(string.Empty, string.Empty);

    partial void OnSelectedYearChanged(int value)
    {
        if (!_isRefreshing)
        {
            Refresh();
        }
    }

    [RelayCommand]
    private void SetSelectedYear(int value) => SelectedYear = value;

    public void Refresh()
    {
        _isRefreshing = true;
        try
        {
            var availableYears = RecapResolver.AvailableYears(PaperbunkrDb.CreateContext(), _nowUtc());
            int currentYear = _nowUtc().ToLocalTime().Year;

            if (!_yearInitialized)
            {
                _yearInitialized = true;
                SelectedYear = availableYears.Count > 0 ? availableYears[0] : currentYear;
            }

            YearOptions = availableYears.Select(y => new YearOption(y, y == currentYear ? $"{y} (so far)" : y.ToString())
            {
                IsActive = y == SelectedYear,
            }).ToList();
            OnPropertyChanged(nameof(YearOptions));

            RefreshSnapshotForSelectedYear();
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    private void RefreshSnapshotForSelectedYear()
    {
        if (!_cache.TryGetValue(SelectedYear, out var snap))
        {
            using var context = PaperbunkrDb.CreateContext();
            snap = RecapResolver.Build(context, SelectedYear, _nowUtc());
            _cache[SelectedYear] = snap;
        }

        Snapshot = snap;
        using (var coverContext = PaperbunkrDb.CreateContext())
        {
            Tiles = BuildTiles(snap, coverContext);
        }

        OnPropertyChanged(nameof(Tiles));
        foreach (var name in new[]
        {
            nameof(ItemsFinishedTile), nameof(PagesReadTile), nameof(LongestStreakTile), nameof(BusiestDayTile),
            nameof(TopSeriesTile), nameof(TopWriterTile), nameof(TopArtistTile), nameof(HighestRatedTile), nameof(MostRereadTile),
        })
        {
            OnPropertyChanged(name);
        }
    }

    private static IReadOnlyList<RecapTile> BuildTiles(RecapSnapshot snap, PaperbunkrDbContext context)
    {
        string? topSeriesCover = ResolveSeriesCoverKey(context, snap.TopSeries?.SeriesId);
        string? highestRatedCover = ResolveSeriesCoverKey(context, snap.HighestRatedSeries?.SeriesId);
        string? mostRereadCover = ResolveIssueCoverKey(context, snap.MostRereadItem?.IssueId);

        return new[]
        {
            new RecapTile("ITEMS FINISHED", snap.ItemsFinished.ToString("N0")),
            new RecapTile("PAGES READ", snap.PagesRead.ToString("N0")),
            new RecapTile("LONGEST STREAK", snap.LongestStreakDays == 1 ? "1 day" : $"{snap.LongestStreakDays} days"),
            new RecapTile("BUSIEST DAY", snap.BusiestDay is { } d
                ? $"{d.Date:MMM d} · {d.Pages:N0} pages"
                : "Not enough history yet"),
            new RecapTile("TOP SERIES", snap.TopSeries?.DisplayTitle ?? "No series finished this year", topSeriesCover),
            new RecapTile("TOP WRITER", snap.TopWriter?.DisplayTitle ?? "No writer info recorded"),
            new RecapTile("TOP ARTIST", snap.TopArtist?.DisplayTitle ?? "No artist info recorded"),
            new RecapTile("HIGHEST RATED", snap.HighestRatedSeries?.DisplayTitle ?? "No rated series this year", highestRatedCover),
            new RecapTile("MOST REREAD", snap.MostRereadItem?.DisplayTitle ?? "No rereads this year", mostRereadCover),
        };
    }

    private static string? ResolveSeriesCoverKey(PaperbunkrDbContext context, int? seriesId)
    {
        if (seriesId is not { } id)
        {
            return null;
        }

        var series = context.Series.Include(s => s.Issues).FirstOrDefault(s => s.Id == id);
        return series is null ? null : SeriesCardSample.FromSeries(series).CoverKey;
    }

    private static string? ResolveIssueCoverKey(PaperbunkrDbContext context, int? issueId)
    {
        if (issueId is not { } id)
        {
            return null;
        }

        var issue = context.Issues.Find(id);
        return issue is null ? null : CoverFingerprint.Stem(issue.Id, issue.FilePath, issue.FileSize);
    }
}

public sealed record RecapTile(string Label, string Value, string? CoverKey = null);

public sealed record RecapPosterDisplayModel(int Year, bool IsCurrentYear, RecapTile Headline, IReadOnlyList<RecapTile> GridTiles)
{
    public static RecapPosterDisplayModel From(int year, bool isCurrentYear, IReadOnlyList<RecapTile> tiles)
        => new(year, isCurrentYear, tiles[0], tiles.Skip(1).ToList());
}

public sealed partial class YearOption : ObservableObject
{
    public YearOption(int value, string label)
    {
        Value = value;
        Label = label;
    }

    public int Value { get; }

    public string Label { get; }

    [ObservableProperty]
    private bool _isActive;
}
