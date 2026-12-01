using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Views.Stats;

public sealed class CategoryDonut : Control
{
    public static readonly StyledProperty<IReadOnlyList<CompositionSlice>> SlicesProperty =
        AvaloniaProperty.Register<CategoryDonut, IReadOnlyList<CompositionSlice>>(nameof(Slices), Array.Empty<CompositionSlice>());

    public static readonly StyledProperty<double> SweepProgressProperty =
        AvaloniaProperty.Register<CategoryDonut, double>(nameof(SweepProgress), 1d);

    public static readonly StyledProperty<ChartCategoryKind> KindProperty =
        AvaloniaProperty.Register<CategoryDonut, ChartCategoryKind>(nameof(Kind));

    public static readonly StyledProperty<int> MaxSlicesProperty =
        AvaloniaProperty.Register<CategoryDonut, int>(nameof(MaxSlices), 6);

    public static readonly StyledProperty<int> HoveredIndexProperty =
        AvaloniaProperty.Register<CategoryDonut, int>(nameof(HoveredIndex), -1, defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    private int _sweepGeneration;

    static CategoryDonut()
    {
        AffectsRender<CategoryDonut>(SlicesProperty, SweepProgressProperty, KindProperty, MaxSlicesProperty, HoveredIndexProperty);
        AffectsMeasure<CategoryDonut>(SlicesProperty);
    }

    public ChartCategoryKind Kind { get => GetValue(KindProperty); set => SetValue(KindProperty, value); }

    public int MaxSlices { get => GetValue(MaxSlicesProperty); set => SetValue(MaxSlicesProperty, value); }

    public int HoveredIndex { get => GetValue(HoveredIndexProperty); set => SetValue(HoveredIndexProperty, value); }

    internal IReadOnlyList<PaletteSlice> Palette => InsightsChartPalette.Layout(Slices, Kind, MaxSlices);

    private (Point Center, double Outer, double Thickness) Geometry()
    {
        double size = Math.Min(Bounds.Width, Bounds.Height);
        double outer = size / 2;
        return (new Point(Bounds.Width / 2, Bounds.Height / 2), outer, Math.Max(8, outer * 0.28));
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var palette = Palette;
        var (center, outer, thickness) = Geometry();
        int hit = DonutMath.HitTest(DonutMath.Sweeps(palette.Select(s => s.Count).ToList()), center, outer, thickness, e.GetPosition(this));
        HoveredIndex = hit;
        if (hit < 0)
        {
            ToolTip.SetIsOpen(this, false);
            return;
        }

        double total = palette.Sum(s => (double)s.Count);
        ToolTip.SetTip(this, $"{palette[hit].Label} · {palette[hit].Count:N0} · {palette[hit].Count / total:P1}");
        ToolTip.SetPlacement(this, PlacementMode.Pointer);
        ToolTip.SetIsOpen(this, true);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        HoveredIndex = -1;
        ToolTip.SetIsOpen(this, false);
    }

    public double SweepProgress { get => GetValue(SweepProgressProperty); set => SetValue(SweepProgressProperty, value); }

    private void StartEntrance()
    {
        _sweepGeneration++;
        SweepProgress = 1;
        Paperbunkr.App.Controls.Replace.Play(this);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _sweepGeneration++;
        SweepProgress = 1;
        base.OnDetachedFromVisualTree(e);
    }

    public IReadOnlyList<CompositionSlice> Slices { get => GetValue(SlicesProperty); set => SetValue(SlicesProperty, value); }

    protected override Size MeasureOverride(Size availableSize)
    {
        double side = Math.Min(
            double.IsInfinity(availableSize.Width) ? 140 : availableSize.Width,
            double.IsInfinity(availableSize.Height) ? 140 : availableSize.Height);
        return new Size(side, side);
    }

    public override void Render(DrawingContext context)
    {
        context.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size));
        var slices = Palette;
        double total = slices.Sum(s => (double)s.Count);
        double size = Math.Min(Bounds.Width, Bounds.Height);
        if (size <= 0)
        {
            return;
        }

        var (center, outer, thickness) = Geometry();
        double radius = outer - thickness / 2;

        var track = ResolveBrush("PbSurface2Brush", Color.FromRgb(0x33, 0x35, 0x3d));
        context.DrawEllipse(null, new Pen(track, thickness), center, radius, radius);

        if (total <= 0 || slices.Count == 0)
        {
            return;
        }

        var sweeps = DonutMath.Sweeps(slices.Select(s => s.Count).ToList());
        int hovered = HoveredIndex >= 0 && HoveredIndex < slices.Count ? HoveredIndex : -1;

        double startAngle = ArcGeometry.TopAngle;
        for (int i = 0; i < slices.Count; i++)
        {
            var brush = PaletteBrushes.Resolve(this, slices[i], hovered >= 0 && hovered != i ? 0.35 : 1);
            double sweep = sweeps[i] * SweepProgress;
            if (sweep <= 0.0001)
            {
                startAngle += sweep;
                continue;
            }

            double endAngle = startAngle + sweep;

            double gap = slices.Count == 1 ? 0.02 : Math.Min(0.02, sweep * 0.2);
            var geometry = ArcGeometry.CreateArc(center, radius, startAngle + (gap / 2), Math.Max(0.0001, sweep - gap));

            context.DrawGeometry(null, new Pen(brush, thickness) { LineCap = PenLineCap.Flat }, geometry);
            startAngle = endAngle;
        }

        var big = new FormattedText(
            (hovered >= 0 ? slices[hovered].Count : (int)total).ToString("N0"),
            System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default,
            Math.Max(13, outer * 0.34), ResolveBrush("PbTextBrush", Colors.White));
        var small = new FormattedText(
            hovered >= 0 ? slices[hovered].Label : slices.Count == 1 ? slices[0].Label : $"{slices.Count} categories",
            System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default,
            Math.Max(9, outer * 0.15), ResolveBrush("PbTextMutedBrush", Color.FromRgb(0x8b, 0x8f, 0x9a)));
        double blockHeight = big.Height + small.Height;
        context.DrawText(big, new Point(center.X - big.Width / 2, center.Y - blockHeight / 2));
        context.DrawText(small, new Point(center.X - small.Width / 2, center.Y - blockHeight / 2 + big.Height));
    }

    private IBrush ResolveBrush(string key, Color fallback)
        => this.TryFindResource(key, out object? value) && value is IBrush brush ? brush : new SolidColorBrush(fallback);
}
