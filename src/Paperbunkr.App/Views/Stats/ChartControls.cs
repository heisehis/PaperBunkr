using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views.Stats;

public abstract class ChartBase : Control
{
    protected const double LeftAxis = 36;
    protected const double BottomAxis = 18;
    protected const double TopPad = 14;

    private string? _tip;

    protected ChartBase()
    {
        ToolTip.SetShowDelay(this, 0);
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
        ResourcesChanged += (_, _) => InvalidateVisual();
    }

    protected IBrush Brush(string key)
        => this.TryFindResource(key, ActualThemeVariant, out object? value) && value is IBrush brush ? brush : Brushes.Gray;

    protected Color ColorOf(string key)
        => this.TryFindResource(key, ActualThemeVariant, out object? value) && value is Color color ? color : Colors.Gray;

    protected static FormattedText Text(string text, IBrush brush, double size = 10)
        => new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Typeface.Default, size, brush);

    protected static double NiceMax(double max)
    {
        if (max <= 0)
        {
            return 1;
        }

        double power = Math.Pow(10, Math.Floor(Math.Log10(max)));
        double step = power >= 10 ? power / 2 : power;
        return Math.Max(2, Math.Ceiling(max / step) * step);
    }

    protected void DrawGrid(DrawingContext context, double max, double plotHeight)
    {
        var line = new Pen(Brush("PbBorderBrush"), 1);
        var ink = Brush("PbTextMutedBrush");
        for (int i = 0; i <= 2; i++)
        {
            double y = Math.Round(TopPad + plotHeight * (1 - i / 2.0)) + 0.5;
            context.DrawLine(line, new Point(LeftAxis, y), new Point(Bounds.Width, y));
            var label = Text(Math.Round(max * i / 2).ToString("N0", CultureInfo.CurrentCulture), ink);
            context.DrawText(label, new Point(LeftAxis - 6 - label.Width, y - label.Height / 2));
        }
    }

    protected abstract string? TipAt(Point point);

    protected virtual void OnHoverChanged(Point? point)
    {
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var point = e.GetPosition(this);
        OnHoverChanged(point);
        ShowTip(TipAt(point));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        OnHoverChanged(null);
        ShowTip(null);
    }

    protected void ShowTip(string? tip)
    {
        if (tip == _tip)
        {
            return;
        }

        _tip = tip;
        ToolTip.SetIsOpen(this, false);
        ToolTip.SetTip(this, tip);
        if (tip is not null)
        {
            ToolTip.SetPlacement(this, PlacementMode.Pointer);
            ToolTip.SetIsOpen(this, true);
        }
    }

    protected override Size MeasureOverride(Size availableSize)
        => new(double.IsInfinity(availableSize.Width) ? 360 : availableSize.Width, double.IsNaN(Height) ? 160 : Height);
}

public sealed class PbBarChart : ChartBase
{
    public static readonly StyledProperty<IReadOnlyList<ChartPoint>?> PointsProperty =
        AvaloniaProperty.Register<PbBarChart, IReadOnlyList<ChartPoint>?>(nameof(Points));

    public static readonly StyledProperty<bool> RampProperty = AvaloniaProperty.Register<PbBarChart, bool>(nameof(Ramp));

    public static readonly StyledProperty<bool> ShowValuesProperty = AvaloniaProperty.Register<PbBarChart, bool>(nameof(ShowValues));

    private int _hover = -1;

    static PbBarChart() => AffectsRender<PbBarChart>(PointsProperty, RampProperty, ShowValuesProperty);

    public IReadOnlyList<ChartPoint>? Points { get => GetValue(PointsProperty); set => SetValue(PointsProperty, value); }

    public bool Ramp { get => GetValue(RampProperty); set => SetValue(RampProperty, value); }

    public bool ShowValues { get => GetValue(ShowValuesProperty); set => SetValue(ShowValuesProperty, value); }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (Points is not { Count: > 0 } points || Bounds.Width <= LeftAxis)
        {
            return;
        }

        double plot = Bounds.Height - BottomAxis - TopPad;
        double max = NiceMax(points.Max(p => p.Value));
        DrawGrid(context, max, plot);

        double band = (Bounds.Width - LeftAxis) / points.Count;
        double width = Math.Max(1, Math.Min(34, band - 2));
        var ink = Brush("PbTextMutedBrush");
        double widest = points.Max(p => Text(p.Label, ink).Width);
        int every = Math.Max(1, (int)Math.Ceiling((widest + 8) / band));
        var accent = Brush("PbAccentBrush");

        for (int i = 0; i < points.Count; i++)
        {
            var point = points[i];
            double x = LeftAxis + i * band + (band - width) / 2;
            IBrush fill = accent;
            if (Ramp)
            {
                fill = new SolidColorBrush(InsightsChartPalette.RampColor(i, points.Count, ColorOf("PbDangerColor"), ColorOf("PbBadgeColor"), ColorOf("PbSuccessColor")),
                    point.Value > 0 ? 1 : 0.3);
            }

            double height = point.Value > 0 ? Math.Max(3, plot * point.Value / max) : Ramp ? 3 : 0;
            if (height > 0)
            {
                double radius = Math.Min(4, Math.Min(width / 2, height));
                var rect = new Rect(x, TopPad + plot - height, width, height);
                using (context.PushOpacity(_hover < 0 || _hover == i ? 1 : 0.55))
                {
                    context.DrawRectangle(fill, null, new RoundedRect(rect, radius, radius, 0, 0));
                }

                if (ShowValues && point.Value > 0)
                {
                    var value = Text(point.Value.ToString("N0", CultureInfo.CurrentCulture), Brush("PbTextBrush"), 11);
                    context.DrawText(value, new Point(x + width / 2 - value.Width / 2, rect.Y - value.Height - 1));
                }
            }

            if (i % every == 0)
            {
                var label = Text(point.Label, ink);
                double lx = Math.Clamp(x + width / 2 - label.Width / 2, 0, Math.Max(0, Bounds.Width - label.Width));
                context.DrawText(label, new Point(lx, Bounds.Height - label.Height));
            }
        }
    }

    private int IndexAt(Point p)
    {
        if (Points is not { Count: > 0 } points || p.X < LeftAxis || p.X > Bounds.Width)
        {
            return -1;
        }

        return Math.Min(points.Count - 1, (int)((p.X - LeftAxis) / ((Bounds.Width - LeftAxis) / points.Count)));
    }

    protected override string? TipAt(Point point)
    {
        int index = IndexAt(point);
        return index < 0 ? null : Points![index].Tip;
    }

    protected override void OnHoverChanged(Point? point)
    {
        int index = point is { } p ? IndexAt(p) : -1;
        if (index != _hover)
        {
            _hover = index;
            InvalidateVisual();
        }
    }
}

public sealed class PbLineChart : ChartBase
{
    public static readonly StyledProperty<ChartLine?> LineProperty = AvaloniaProperty.Register<PbLineChart, ChartLine?>(nameof(Line));

    public static readonly StyledProperty<bool> AreaProperty = AvaloniaProperty.Register<PbLineChart, bool>(nameof(Area), true);

    private int _hover = -1;

    static PbLineChart() => AffectsRender<PbLineChart>(LineProperty, AreaProperty);

    public ChartLine? Line { get => GetValue(LineProperty); set => SetValue(LineProperty, value); }

    public bool Area { get => GetValue(AreaProperty); set => SetValue(AreaProperty, value); }

    private IReadOnlyList<ChartPoint> All => Line is null ? Array.Empty<ChartPoint>() : Line.Points.Concat(Line.Projected).ToList();

    private double X(int index, int count) => LeftAxis + 8 + (count <= 1 ? 0 : (Bounds.Width - LeftAxis - 16) * index / (count - 1.0));

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        var all = All;
        if (all.Count == 0 || Bounds.Width <= LeftAxis + 16)
        {
            return;
        }

        double plot = Bounds.Height - BottomAxis - TopPad;
        double max = NiceMax(all.Max(p => p.Value));
        DrawGrid(context, max, plot);

        Point At(int i) => new(X(i, all.Count), TopPad + plot * (1 - all[i].Value / max));

        int solid = Line!.Points.Count;
        var accent = Brush("PbAccentBrush");
        var muted = Brush("PbTextMutedBrush");

        if (solid > 1)
        {
            if (Area)
            {
                var fill = new StreamGeometry();
                using (var sink = fill.Open())
                {
                    sink.BeginFigure(new Point(At(0).X, TopPad + plot), true);
                    for (int i = 0; i < solid; i++)
                    {
                        sink.LineTo(At(i));
                    }

                    sink.LineTo(new Point(At(solid - 1).X, TopPad + plot));
                    sink.EndFigure(true);
                }

                using (context.PushOpacity(0.12))
                {
                    context.DrawGeometry(accent, null, fill);
                }
            }

            var stroke = new Pen(accent, 2, lineJoin: PenLineJoin.Round);
            for (int i = 1; i < solid; i++)
            {
                context.DrawLine(stroke, At(i - 1), At(i));
            }
        }

        var dashed = new Pen(muted, 2, new DashStyle(new double[] { 3, 3 }, 0));
        for (int i = Math.Max(1, solid); i < all.Count; i++)
        {
            context.DrawLine(dashed, At(i - 1), At(i));
        }

        var ring = new Pen(Brush("PbSurface2Brush"), 2);
        if (solid > 0)
        {
            context.DrawEllipse(accent, ring, At(solid - 1), 4, 4);
        }

        if (_hover >= 0 && _hover < all.Count)
        {
            var p = At(_hover);
            context.DrawLine(new Pen(muted, 1), new Point(p.X, TopPad), new Point(p.X, TopPad + plot));
            context.DrawEllipse(accent, ring, p, 4, 4);
        }

        double widest = all.Max(p => Text(p.Label, muted).Width);
        double step = all.Count <= 1 ? Bounds.Width : (Bounds.Width - LeftAxis - 16) / (all.Count - 1);
        int every = Math.Max(1, (int)Math.Ceiling((widest + 12) / Math.Max(1, step)));
        for (int i = 0; i < all.Count; i += every)
        {
            var label = Text(all[i].Label, muted);
            double x = Math.Clamp(X(i, all.Count) - label.Width / 2, 0, Math.Max(0, Bounds.Width - label.Width));
            context.DrawText(label, new Point(x, Bounds.Height - label.Height));
        }
    }

    private int IndexAt(Point p)
    {
        int count = All.Count;
        if (count == 0 || p.X < LeftAxis)
        {
            return -1;
        }

        return count == 1 ? 0 : Math.Clamp((int)Math.Round((p.X - LeftAxis - 8) / ((Bounds.Width - LeftAxis - 16) / (count - 1.0))), 0, count - 1);
    }

    protected override string? TipAt(Point point)
    {
        int index = IndexAt(point);
        return index < 0 ? null : All[index].Tip;
    }

    protected override void OnHoverChanged(Point? point)
    {
        int index = point is { } p ? IndexAt(p) : -1;
        if (index != _hover)
        {
            _hover = index;
            InvalidateVisual();
        }
    }
}

public sealed class PbScatterChart : ChartBase
{
    public static readonly StyledProperty<IReadOnlyList<ScatterPoint>?> PointsProperty =
        AvaloniaProperty.Register<PbScatterChart, IReadOnlyList<ScatterPoint>?>(nameof(Points));

    public static readonly StyledProperty<ICommand?> OpenCommandProperty =
        AvaloniaProperty.Register<PbScatterChart, ICommand?>(nameof(OpenCommand));

    private ScatterPoint? _hover;

    static PbScatterChart() => AffectsRender<PbScatterChart>(PointsProperty);

    public IReadOnlyList<ScatterPoint>? Points { get => GetValue(PointsProperty); set => SetValue(PointsProperty, value); }

    public ICommand? OpenCommand { get => GetValue(OpenCommandProperty); set => SetValue(OpenCommandProperty, value); }

    private const double AxisTitle = 14;

    private Rect Plot => new(LeftAxis + AxisTitle, TopPad, Math.Max(0, Bounds.Width - LeftAxis - AxisTitle - 12),
        Math.Max(0, Bounds.Height - TopPad - BottomAxis - AxisTitle));

    private Point At(double community, double user)
        => new(Plot.X + Plot.Width * community / 100, Plot.Y + Plot.Height * (1 - user / 100));

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (Points is not { Count: > 0 } points || Plot.Width <= 0)
        {
            return;
        }

        var line = new Pen(Brush("PbBorderBrush"), 1);
        var muted = Brush("PbTextMutedBrush");
        for (int v = 0; v <= 100; v += 25)
        {
            double y = At(0, v).Y;
            context.DrawLine(line, new Point(Plot.X, y), new Point(Plot.Right, y));
            var left = Text(v.ToString(CultureInfo.InvariantCulture), muted);
            context.DrawText(left, new Point(Plot.X - 6 - left.Width, y - left.Height / 2));
            var bottom = Text(v.ToString(CultureInfo.InvariantCulture), muted);
            context.DrawText(bottom, new Point(At(v, 0).X - bottom.Width / 2, Plot.Bottom + 4));
        }

        context.DrawLine(new Pen(muted, 1, new DashStyle(new double[] { 5, 5 }, 0)), At(0, 0), At(100, 100));

        var accent = Brush("PbAccentBrush");
        var ring = new Pen(Brush("PbSurface2Brush"), 1.5);
        foreach (var point in points)
        {
            double radius = ReferenceEquals(point, _hover) || point == _hover ? 7 : 5;
            context.DrawEllipse(accent, ring, At(point.Community, point.User), radius, radius);
        }

        var higher = Text("You rate higher", muted);
        context.DrawText(higher, new Point(Plot.X + 8, Plot.Y + 2));
        var lower = Text("You rate lower", muted);
        context.DrawText(lower, new Point(Plot.Right - lower.Width - 8, Plot.Bottom - lower.Height - 2));

        var xTitle = Text("Community score", muted);
        context.DrawText(xTitle, new Point(Plot.Center.X - xTitle.Width / 2, Bounds.Height - xTitle.Height));
        var yTitle = Text("Your score", muted);
        using (context.PushTransform(Matrix.CreateRotation(-Math.PI / 2) * Matrix.CreateTranslation(0, Plot.Center.Y + yTitle.Width / 2)))
        {
            context.DrawText(yTitle, new Point(0, 0));
        }
    }

    private ScatterPoint? Nearest(Point p)
    {
        ScatterPoint? nearest = null;
        double best = 144;
        foreach (var point in Points ?? Array.Empty<ScatterPoint>())
        {
            var at = At(point.Community, point.User);
            double distance = (at.X - p.X) * (at.X - p.X) + (at.Y - p.Y) * (at.Y - p.Y);
            if (distance < best)
            {
                best = distance;
                nearest = point;
            }
        }

        return nearest;
    }

    protected override string? TipAt(Point point) => Nearest(point)?.Tip;

    protected override void OnHoverChanged(Point? point)
    {
        var nearest = point is { } p ? Nearest(p) : null;
        Cursor = nearest is null ? Cursor.Default : new Cursor(StandardCursorType.Hand);
        if (nearest != _hover)
        {
            _hover = nearest;
            InvalidateVisual();
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.InitialPressMouseButton == MouseButton.Left && Nearest(e.GetPosition(this)) is { } point)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() => OpenCommand?.Execute(point));
        }
    }
}
