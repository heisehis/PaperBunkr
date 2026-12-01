using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data.Metadata;
using Paperbunkr.App.Services.Input;

namespace Paperbunkr.App.Views;

public partial class InsightsScreen : UserControl
{
    private InsightsScreenViewModel? _subscribed;

    private readonly FocusReclaimer _focus;

    private IReadOnlyList<(string Label, int Value)> _paceBars = Array.Empty<(string, int)>();
    private IReadOnlyList<(string Label, int Value)> _yearBars = Array.Empty<(string, int)>();
    private IReadOnlyList<(string Label, int Value)> _ratingBars = Array.Empty<(string, int)>();
    private IReadOnlyList<string> _growthMonths = Array.Empty<string>();
    private IReadOnlyList<(string Name, double[] Values)> _growthSeries = Array.Empty<(string, double[])>();
    private ScottPlot.Plottables.VerticalLine? _growthCursor;

    private readonly AttachedInputRegistration _screenInput;

    public IInputService InputService
    {
        get => _screenInput.Service;
        set => _screenInput.Service = value;
    }

    public InsightsScreen()
    {
        InitializeComponent();
        _screenInput = ScreenInput.Attach(this, InputScope.Insights, new Dictionary<string, Func<bool>>
        {
            [InputActionIds.TabNext] = () => TabStrip.Step(this, 1),
            [InputActionIds.TabPrevious] = () => TabStrip.Step(this, -1),
            [InputActionIds.Refresh] = () => DataContext is InsightsScreenViewModel vm && ScreenInput.Deferred(vm.Refresh),
        });
        _focus = new FocusReclaimer(this, () => DataContext is InsightsScreenViewModel,
            () => FocusReclaimer.FocusFirstButton(this, b => b.Classes.Contains("tab") && b.Classes.Contains("active")));
        KeyDown += (_, e) => e.Handled = FocusReclaimer.TryMoveDirectionally(this, e);
        DataContextChanged += (_, _) => Rebind();
        AttachedToVisualTree += (_, _) => _focus.Reclaim();
        PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty && IsVisible)
            {
                _focus.Reclaim();
            }
        };

        AttachHover(PaceChart, (x, y) => InsightsChartHover.DescribeBar(x, y, _paceBars, "finished"));
        AttachHover(PublicationYearChart, (x, y) => InsightsChartHover.DescribeBar(x, y, _yearBars, "issues"));
        AttachHover(RatingsChart, (x, y) => InsightsChartHover.DescribeBar(x, y, _ratingBars, "rated"));
        AttachHover(GrowthChart, (x, _) => InsightsChartHover.DescribeGrowth(x, _growthMonths, _growthSeries), moveCursor: true);

        AttachHover(CommunityChart, (x, y) => DescribeCommunityPoint(x, y));
        foreach (var chart in new[] { GrowthChart, PaceChart, BurnDownChart, RatingsChart, PublicationYearChart, CommunityChart })
        {
            chart.HandleMouseWheelEvent = false;
            chart.UserInputProcessor.RemoveAll<ScottPlot.Interactivity.UserActionResponses.MouseWheelZoom>();
        }
    }

    private void AttachHover(ScottPlot.Avalonia.AvaPlot chart, Func<double, double, string?> describe, bool moveCursor = false)
    {
        chart.PointerMoved += (_, e) =>
        {
            var point = e.GetPosition(chart);
            float scale = chart.DisplayScale;
            var coordinates = chart.Plot.GetCoordinates(new ScottPlot.Pixel((float)point.X * scale, (float)point.Y * scale));
            string? text = describe(coordinates.X, coordinates.Y);

            if (moveCursor && _growthCursor is not null)
            {
                bool show = text is not null;
                if (show)
                {
                    _growthCursor.Position = Math.Round(coordinates.X);
                }

                if (_growthCursor.IsVisible != show || show)
                {
                    _growthCursor.IsVisible = show;
                    chart.Refresh();
                }
            }

            if (text is null)
            {
                ToolTip.SetIsOpen(chart, false);
                return;
            }

            ToolTip.SetTip(chart, text);
            ToolTip.SetPlacement(chart, Avalonia.Controls.PlacementMode.Pointer);
            ToolTip.SetIsOpen(chart, true);
        };
        chart.PointerExited += (_, _) =>
        {
            ToolTip.SetIsOpen(chart, false);
            if (moveCursor && _growthCursor is { IsVisible: true })
            {
                _growthCursor.IsVisible = false;
                chart.Refresh();
            }
        };
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(InsightsScreenViewModel.IsTodayTabSelected) or nameof(InsightsScreenViewModel.IsTrendsTabSelected) or nameof(InsightsScreenViewModel.IsHistoryTabSelected) or nameof(InsightsScreenViewModel.IsRecapTabSelected))
        {
            _focus.ReclaimIfFocusLost();
        }
    }

    private void Rebind()
    {
        if (_subscribed is not null)
        {
            _subscribed.Stats.ChartsChanged -= RenderCharts;
            _subscribed.Stats.CommunityChanged -= RenderCommunity;
            _subscribed.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _subscribed = DataContext as InsightsScreenViewModel;
        if (_subscribed is not null)
        {
            _subscribed.Stats.ChartsChanged += RenderCharts;
            _subscribed.Stats.CommunityChanged += RenderCommunity;
            RenderCommunity(_subscribed.Stats.Community);
            _subscribed.PropertyChanged += OnViewModelPropertyChanged;
            if (_subscribed.Stats.Snapshot is { } snap)
            {
                RenderCharts(snap);
            }
        }
    }

    private IReadOnlyList<Paperbunkr.Data.Metadata.CommunityComparisonRow> _communityRows = Array.Empty<Paperbunkr.Data.Metadata.CommunityComparisonRow>();

    private void RenderCommunity(Paperbunkr.Data.Metadata.CommunityComparison comparison)
    {
        var plot = CommunityChart.Plot;
        plot.Clear();
        InsightsChartTheme.Apply(plot);
        _communityRows = comparison.Rows;

        if (comparison.ComparableSeries < StatsScreenViewModel.MinCommunityComparable)
        {
            CommunityChart.Refresh();
            return;
        }

        var diagonal = plot.Add.Line(0, 0, 100, 100);
        diagonal.Color = InsightsChartTheme.Muted;
        diagonal.LineWidth = 1;
        diagonal.LinePattern = ScottPlot.LinePattern.Dashed;

        var points = plot.Add.Scatter(comparison.Rows.Select(r => r.Community).ToArray(), comparison.Rows.Select(r => r.User).ToArray());
        points.LineWidth = 0;
        points.MarkerSize = 7;
        points.Color = InsightsChartTheme.Accent;

        plot.Axes.SetLimits(0, 100, 0, 100);
        plot.XLabel("Community score");
        plot.YLabel("Your score");
        plot.HideLegend();
        CommunityChart.Refresh();
    }

    private string? DescribeCommunityPoint(double x, double y)
    {
        Paperbunkr.Data.Metadata.CommunityComparisonRow? nearest = null;
        double best = 16;
        foreach (var row in _communityRows)
        {
            double d = (row.Community - x) * (row.Community - x) + (row.User - y) * (row.User - y);
            if (d < best)
            {
                best = d;
                nearest = row;
            }
        }

        return nearest is null ? null : $"{nearest.SeriesName}: you {nearest.User:0}, community {nearest.Community:0}";
    }

    private void RenderCharts(StatsSnapshot snapshot)
    {
        RenderPace(snapshot);
        RenderPublicationYear(snapshot);
        RenderLibraryGrowth(snapshot);
        RenderBurnDown(snapshot);
        RenderRatings(snapshot);
    }

    private void RenderLibraryGrowth(StatsSnapshot snapshot)
    {
        var plot = GrowthChart.Plot;
        plot.Clear();
        InsightsChartTheme.Apply(plot);

        _growthMonths = Array.Empty<string>();
        _growthSeries = Array.Empty<(string, double[])>();
        _growthCursor = null;

        var vm = _subscribed?.Stats;
        var rawPoints = snapshot.LibraryGrowth.Points;
        if (vm is null || rawPoints.Count == 0)
        {
            GrowthChart.Refresh();
            return;
        }

        IEnumerable<GrowthPoint> units = vm.GrowthMeasure == GrowthMeasure.Series
            ? rawPoints.Where(p => p.SeriesId is null)
                .Concat(rawPoints.Where(p => p.SeriesId is not null)
                    .GroupBy(p => p.SeriesId!.Value)
                    .Select(g => g.OrderBy(p => p.AddedDate).First()))
            : rawPoints;

        var unitList = units.ToList();
        if (unitList.Count == 0)
        {
            GrowthChart.Refresh();
            return;
        }

        var months = unitList.Select(p => new DateTime(p.AddedDate.Year, p.AddedDate.Month, 1))
            .Distinct().OrderBy(d => d).ToList();
        double[] xs = months.Select((_, i) => (double)i).ToArray();

        var perMonth = unitList.GroupBy(p => new DateTime(p.AddedDate.Year, p.AddedDate.Month, 1))
            .ToDictionary(g => g.Key, g => g.Count());

        double[] ys = new double[months.Count];
        double running = 0;
        for (int i = 0; i < months.Count; i++)
        {
            if (perMonth.TryGetValue(months[i], out int added))
            {
                running += added;
            }

            ys[i] = running;
        }

        var scatter = plot.Add.Scatter(xs, ys);
        scatter.Color = InsightsChartTheme.Accent;
        scatter.LineWidth = 2;
        scatter.MarkerSize = 0;

        _growthMonths = months.Select(m => m.ToString("MMM yy")).ToList();
        _growthSeries = new List<(string Name, double[] Values)> { ("Total", ys) };
        _growthCursor = plot.Add.VerticalLine(0);
        _growthCursor.IsVisible = false;
        _growthCursor.Color = InsightsChartTheme.Muted;
        _growthCursor.LineWidth = 1;

        int tickStep = Math.Max(1, months.Count / 8);
        var tickPositions = new List<double>();
        var tickLabels = new List<string>();
        for (int i = 0; i < months.Count; i += tickStep)
        {
            tickPositions.Add(i);
            tickLabels.Add(months[i].ToString("MMM yy"));
        }

        plot.Axes.Bottom.TickGenerator = new ScottPlot.TickGenerators.NumericManual(tickPositions.ToArray(), tickLabels.ToArray());
        plot.Axes.Bottom.MajorTickStyle.Length = 0;
        IntegerLeftTicks(plot, (int)Math.Ceiling(running));
        plot.Axes.Margins(bottom: 0, top: 0.15);
        plot.HideLegend();

        GrowthChart.Refresh();
    }

    private void RenderPace(StatsSnapshot snapshot)
    {
        var plot = PaceChart.Plot;
        plot.Clear();
        InsightsChartTheme.Apply(plot);

        var buckets = snapshot.Pace;
        _paceBars = buckets.Select(b => (b.Label, b.Finished)).ToList();
        if (buckets.Count == 0)
        {
            PaceChart.Refresh();
            return;
        }

        var accent = InsightsChartTheme.Accent;
        var bars = buckets.Select((b, i) => new ScottPlot.Bar
        {
            Position = i,
            Value = b.Finished,
            FillColor = accent,
            LineWidth = 0,
        }).ToList();

        plot.Add.Bars(bars);
        plot.Axes.Bottom.TickGenerator = new ScottPlot.TickGenerators.NumericManual(
            buckets.Select((_, i) => (double)i).ToArray(),
            buckets.Select(b => b.Label).ToArray());
        plot.Axes.Bottom.MajorTickStyle.Length = 0;
        IntegerLeftTicks(plot, buckets.Max(b => b.Finished));
        plot.Axes.Margins(bottom: 0, top: 0.15);
        plot.HideLegend();
        PaceChart.Refresh();
    }

    private void RenderPublicationYear(StatsSnapshot snapshot)
    {
        var plot = PublicationYearChart.Plot;
        plot.Clear();
        InsightsChartTheme.Apply(plot);

        var buckets = snapshot.PublicationYear;
        _yearBars = buckets.Select(b => (b.Year.ToString(), b.Count)).ToList();
        if (buckets.Count == 0)
        {
            PublicationYearChart.Refresh();
            return;
        }

        var accent = InsightsChartTheme.Accent;
        var bars = buckets.Select((b, i) => new ScottPlot.Bar
        {
            Position = i,
            Value = b.Count,
            FillColor = accent,
            LineWidth = 0,
        }).ToList();

        plot.Add.Bars(bars);
        plot.Axes.Bottom.TickGenerator = new ScottPlot.TickGenerators.NumericManual(
            buckets.Select((_, i) => (double)i).ToArray(),
            buckets.Select(b => b.Year.ToString()).ToArray());
        plot.Axes.Bottom.MajorTickStyle.Length = 0;
        IntegerLeftTicks(plot, buckets.Max(b => b.Count));
        plot.Axes.Margins(bottom: 0, top: 0.15);
        plot.HideLegend();
        PublicationYearChart.Refresh();
    }

    private void RenderRatings(StatsSnapshot snapshot)
    {
        var plot = RatingsChart.Plot;
        plot.Clear();
        InsightsChartTheme.Apply(plot);

        var buckets = snapshot.Ratings;
        _ratingBars = buckets.Select(b => ($"Score {b.Stars}", b.Count)).ToList();
        if (buckets.Count == 0 || buckets.All(b => b.Count == 0))
        {
            RatingsChart.Refresh();
            return;
        }

        int peak = buckets.Max(b => b.Count);
        var bars = buckets.Select((b, i) => new ScottPlot.Bar
        {
            Position = i,
            Value = b.Count > 0 ? b.Count : peak * 0.04,
            FillColor = b.Count > 0
                ? InsightsChartPalette.RampColor(i, buckets.Count)
                : InsightsChartPalette.RampColor(i, buckets.Count).WithAlpha(0.25),
            LineWidth = 0,
            ValueLabel = b.Count > 0 ? b.Count.ToString("N0") : string.Empty,
        }).ToList();

        var barPlot = plot.Add.Bars(bars);
        barPlot.ValueLabelStyle.ForeColor = InsightsChartTheme.Text;
        barPlot.ValueLabelStyle.FontSize = 11;
        plot.Axes.Bottom.TickGenerator = new ScottPlot.TickGenerators.NumericManual(
            buckets.Select((_, i) => (double)i).ToArray(),
            buckets.Select(b => b.Stars.ToString()).ToArray());
        plot.Axes.Bottom.MajorTickStyle.Length = 0;
        IntegerLeftTicks(plot, buckets.Max(b => b.Count));
        plot.Axes.Margins(bottom: 0, top: 0.15);
        plot.HideLegend();
        RatingsChart.Refresh();
    }

    private void RenderBurnDown(StatsSnapshot snapshot)
    {
        var plot = BurnDownChart.Plot;
        plot.Clear();
        InsightsChartTheme.Apply(plot);

        var burnDown = _subscribed?.Stats.BurnDownFor(snapshot) ?? snapshot.BurnDown;
        var points = burnDown.Points;
        if (!burnDown.HasEnoughHistory && !burnDown.IsCleared || points.Count == 0)
        {
            BurnDownChart.Refresh();
            return;
        }

        var allDates = points.Select(p => p.Date).Concat(burnDown.ProjectedPoints?.Select(p => p.Date) ?? Array.Empty<DateOnly>()).ToList();
        var reference = allDates.Min();
        double X(DateOnly d) => d.DayNumber - reference.DayNumber;

        var solid = plot.Add.Scatter(points.Select(p => X(p.Date)).ToArray(), points.Select(p => (double)p.BacklogCount).ToArray());
        solid.Color = InsightsChartTheme.Accent;
        solid.LineWidth = 2;
        solid.MarkerSize = 0;

        int maxY = points.Max(p => p.BacklogCount);

        if (burnDown.ProjectedPoints is { } projected)
        {
            var dashed = plot.Add.Scatter(projected.Select(p => X(p.Date)).ToArray(), projected.Select(p => (double)p.BacklogCount).ToArray());
            dashed.Color = InsightsChartTheme.Muted;
            dashed.LineWidth = 2;
            dashed.MarkerSize = 0;
            dashed.LinePattern = ScottPlot.LinePattern.Dashed;
            maxY = System.Math.Max(maxY, projected.Max(p => p.BacklogCount));
        }

        int tickStep = System.Math.Max(1, allDates.Count / 8);
        var orderedDates = allDates.Distinct().OrderBy(d => d).ToList();
        var tickPositions = new System.Collections.Generic.List<double>();
        var tickLabels = new System.Collections.Generic.List<string>();
        for (int i = 0; i < orderedDates.Count; i += tickStep)
        {
            tickPositions.Add(X(orderedDates[i]));
            tickLabels.Add(orderedDates[i].ToString("MMM d"));
        }

        plot.Axes.Bottom.TickGenerator = new ScottPlot.TickGenerators.NumericManual(tickPositions.ToArray(), tickLabels.ToArray());
        plot.Axes.Bottom.MajorTickStyle.Length = 0;
        IntegerLeftTicks(plot, maxY);
        plot.Axes.Margins(bottom: 0, top: 0.15);
        plot.HideLegend();
        BurnDownChart.Refresh();
    }

    private async void OnExportPosterClick(object? sender, RoutedEventArgs e)
    {
        if (_subscribed?.Recap.Snapshot is not { } snap)
        {
            return;
        }

        string? path = await new FilePickerService().PickSaveFileAsync(
            "Export Year in Review", $"paperbunkr-recap-{snap.Year}.png", "png", "PNG Image");
        if (path is null)
        {
            return;
        }

        var poster = new RecapPosterView
        {
            DataContext = RecapPosterDisplayModel.From(snap.Year, snap.IsCurrentYear, _subscribed.Recap.Tiles),
        };
        try
        {
            ControlImageExporter.RenderToPng(PosterExportHost, poster, new Size(1080, 1920), path);
        }
        catch (Exception ex)
        {
            _subscribed.Activity?.RaiseAlert(new ActivityAlert
            {
                Severity = ActivityAlertSeverity.Error,
                Title = "Couldn't export Year in Review",
                Detail = ex.Message,
                DedupeKey = "recap-export-failed",
            });
        }
    }

    private static void IntegerLeftTicks(ScottPlot.Plot plot, int max)
    {
        int top = System.Math.Max(1, max);
        int step = top <= 5 ? 1 : (int)System.Math.Ceiling(top / 5.0);
        var positions = new System.Collections.Generic.List<double>();
        for (int v = 0; v <= top; v += step)
        {
            positions.Add(v);
        }

        plot.Axes.Left.TickGenerator = new ScottPlot.TickGenerators.NumericManual(
            positions.ToArray(), positions.Select(v => v.ToString("0")).ToArray());
    }
}
