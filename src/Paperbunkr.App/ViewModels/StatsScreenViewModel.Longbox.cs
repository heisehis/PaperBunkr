using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public sealed record ChartPoint(string Label, double Value, string Tip);

public sealed record ChartLine(IReadOnlyList<ChartPoint> Points, IReadOnlyList<ChartPoint> Projected)
{
    public static ChartLine Empty { get; } = new(Array.Empty<ChartPoint>(), Array.Empty<ChartPoint>());
}

public sealed record ScatterPoint(int SeriesId, string Name, double Community, double User)
{
    public string Tip => $"{Name}: you {User:0}, community {Community:0}";
}

public sealed record RecordTile(string Label, string Title, string Value, string? CoverKey, int? SeriesId)
{
    public bool HasCover => CoverKey is not null;

    public bool CanOpen => SeriesId is not null;
}

public sealed record RankRow(string Label, double Fraction, string ValueText);

public partial class StatsScreenViewModel
{
    public IReadOnlyList<ChartPoint> PaceBars => Snapshot?.Pace
        .Select(b => new ChartPoint(b.Label, b.Finished, $"{b.Label}: {b.Finished:N0} finished"))
        .ToList() ?? new List<ChartPoint>();

    public IReadOnlyList<ChartPoint> YearBars => Snapshot?.PublicationYear
        .Select(b => new ChartPoint(b.Year.ToString(CultureInfo.InvariantCulture), b.Count, $"{b.Year}: {b.Count:N0} issues"))
        .ToList() ?? new List<ChartPoint>();

    public IReadOnlyList<ChartPoint> RatingBars => Snapshot?.Ratings
        .Select(b => new ChartPoint(b.Stars.ToString(CultureInfo.InvariantCulture), b.Count, $"Score {b.Stars}: {b.Count:N0} rated"))
        .ToList() ?? new List<ChartPoint>();

    public ChartLine GrowthLine
    {
        get
        {
            var raw = Snapshot?.LibraryGrowth.Points;
            if (raw is null || raw.Count == 0)
            {
                return ChartLine.Empty;
            }

            IEnumerable<GrowthPoint> units = GrowthMeasure == GrowthMeasure.Series
                ? raw.Where(p => p.SeriesId is null)
                    .Concat(raw.Where(p => p.SeriesId is not null)
                        .GroupBy(p => p.SeriesId!.Value)
                        .Select(g => g.OrderBy(p => p.AddedDate).First()))
                : raw;

            var perMonth = units
                .GroupBy(p => new DateTime(p.AddedDate.Year, p.AddedDate.Month, 1))
                .OrderBy(g => g.Key)
                .ToList();

            string unit = GrowthMeasure == GrowthMeasure.Series ? "series" : "issues";
            var points = new List<ChartPoint>(perMonth.Count);
            double running = 0;
            foreach (var month in perMonth)
            {
                running += month.Count();
                string label = month.Key.ToString("MMM yy", CultureInfo.CurrentCulture);
                points.Add(new ChartPoint(label, running, $"{label}: {running:N0} {unit}"));
            }

            return new ChartLine(points, Array.Empty<ChartPoint>());
        }
    }

    public ChartLine BurnDownLine
    {
        get
        {
            var data = BurnDownFor(Snapshot);
            if (data is null || (!data.HasEnoughHistory && !data.IsCleared) || data.Points.Count == 0)
            {
                return ChartLine.Empty;
            }

            ChartPoint Point(BurnDownPoint p, bool projected)
            {
                string label = p.Date.ToString("MMM d", CultureInfo.CurrentCulture);
                return new ChartPoint(label, p.BacklogCount, $"{label}: {p.BacklogCount:N0} unread{(projected ? " (projected)" : string.Empty)}");
            }

            var projected = data.ProjectedPoints?.Where(p => p.Date > data.Points[^1].Date).Select(p => Point(p, true)).ToList()
                ?? new List<ChartPoint>();
            return new ChartLine(data.Points.Select(p => Point(p, false)).ToList(), projected);
        }
    }

    public IReadOnlyList<ScatterPoint> CommunityPoints => Community.Rows
        .Select(r => new ScatterPoint(r.SeriesId, r.SeriesName, r.Community, r.User))
        .ToList();

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void OpenScatterPoint(ScatterPoint? point)
    {
        if (point is not null)
        {
            GoDetailForSeries?.Invoke(point.SeriesId);
        }
    }

    public string RangeLabel => Range switch
    {
        InsightsRange.Days30 => "30 days",
        InsightsRange.Days90 => "90 days",
        InsightsRange.Months12 => "12 months",
        _ => "all time",
    };

    public string FinishedLabel => $"Finished · {RangeLabel}";

    public IReadOnlyList<RankRow> GenreRows => Rank(Snapshot?.Composition.ByGenre);

    public IReadOnlyList<RankRow> TagRows => Rank(Snapshot?.Composition.ByTags);

    public IReadOnlyList<RankRow> PublisherRows => Rank(Snapshot?.Composition.ByPublisher);

    public IReadOnlyList<RankRow> AuthorRows => Rank(Snapshot?.TopAuthors);

    public IReadOnlyList<RankRow> ArtistRows => Rank(Snapshot?.TopArtists);

    private static IReadOnlyList<RankRow> Rank(IReadOnlyList<CompositionSlice>? slices)
    {
        if (slices is null || slices.Count == 0)
        {
            return Array.Empty<RankRow>();
        }

        double max = Math.Max(1, slices.Max(s => s.Count));
        return slices.Select(s => new RankRow(s.Label, s.Count / max, s.Count.ToString("N0", CultureInfo.CurrentCulture))).ToList();
    }

    public IReadOnlyList<RecordTile> Records { get; private set; } = Array.Empty<RecordTile>();

    public bool IsNotCompositionData => Snapshot is null;

    private void RefreshRecords(StatsSnapshot snapshot)
    {
        var highlights = snapshot.Highlights;
        var groups = new (string Label, HighlightGroup? Group)[]
        {
            ("HIGHEST RATED", highlights.HighestRated),
            ("MOST REREAD", highlights.MostReread),
            ("LONGEST JOURNEY", highlights.LongestJourney),
            ("FASTEST COMPLETION", highlights.FastestCompletion),
        };

        var covers = new Dictionary<int, string?>();
        var seriesByIssue = new Dictionary<int, int>();
        var seriesIds = groups.Where(g => g.Group?.SeriesId is not null).Select(g => g.Group!.SeriesId!.Value).ToList();
        var issueIds = groups.Where(g => g.Group?.IssueId is not null).Select(g => g.Group!.IssueId!.Value).ToList();
        var issueCovers = new Dictionary<int, string?>();
        if (seriesIds.Count > 0 || issueIds.Count > 0)
        {
            using var context = PaperbunkrDb.CreateContext();
            foreach (var series in context.Series.AsNoTracking().Include(s => s.Issues).Where(s => seriesIds.Contains(s.Id)).ToList())
            {
                covers[series.Id] = SeriesCardSample.FromSeries(series).CoverKey;
            }

            foreach (var issue in context.Issues.AsNoTracking().Where(i => issueIds.Contains(i.Id)).ToList())
            {
                issueCovers[issue.Id] = CoverFingerprint.Stem(issue.Id, issue.FilePath, issue.FileSize);
                seriesByIssue[issue.Id] = issue.SeriesId;
            }
        }

        var tiles = new List<RecordTile>();
        foreach (var (label, group) in groups)
        {
            if (group is null || group.Titles.Count == 0)
            {
                tiles.Add(new RecordTile(label, "Not enough data yet", "—", null, null));
                continue;
            }

            string? cover = group.IssueId is int issueId ? issueCovers.GetValueOrDefault(issueId)
                : group.SeriesId is int seriesId ? covers.GetValueOrDefault(seriesId)
                : null;
            int? open = group.SeriesId ?? (group.IssueId is int id && seriesByIssue.TryGetValue(id, out int owner) ? owner : null);
            tiles.Add(new RecordTile(label, group.DisplayTitle, group.Detail, cover, open));
        }

        tiles.Add(new RecordTile("PLAN TO READ", "series on your list", highlights.PlanToReadCount.ToString("N0", CultureInfo.CurrentCulture), null, null));
        tiles.Add(new RecordTile("ZERO PROGRESS", "added, never started", highlights.ZeroProgressCount.ToString("N0", CultureInfo.CurrentCulture), null, null));
        Records = tiles;
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void OpenRecord(RecordTile? tile)
    {
        if (tile?.SeriesId is int seriesId)
        {
            GoDetailForSeries?.Invoke(seriesId);
        }
    }

    private void RaiseChartData()
    {
        foreach (var name in new[]
        {
            nameof(PaceBars), nameof(YearBars), nameof(RatingBars), nameof(GrowthLine), nameof(BurnDownLine), nameof(RangeLabel), nameof(FinishedLabel),
            nameof(GenreRows), nameof(TagRows), nameof(PublisherRows), nameof(AuthorRows), nameof(ArtistRows), nameof(Records),
        })
        {
            OnPropertyChanged(name);
        }
    }
}
