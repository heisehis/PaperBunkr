using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;

namespace Paperbunkr.App.Controls;

public sealed class MasonryPanel : Panel
{
    public static readonly StyledProperty<double> MinColumnWidthProperty =
        AvaloniaProperty.Register<MasonryPanel, double>(nameof(MinColumnWidth), 300);

    public static readonly StyledProperty<int> MaxColumnsProperty =
        AvaloniaProperty.Register<MasonryPanel, int>(nameof(MaxColumns), 3);

    public static readonly StyledProperty<double> GapProperty =
        AvaloniaProperty.Register<MasonryPanel, double>(nameof(Gap), 20);

    static MasonryPanel()
    {
        AffectsMeasure<MasonryPanel>(MinColumnWidthProperty, MaxColumnsProperty, GapProperty);
    }

    public double MinColumnWidth
    {
        get => GetValue(MinColumnWidthProperty);
        set => SetValue(MinColumnWidthProperty, value);
    }

    public int MaxColumns
    {
        get => GetValue(MaxColumnsProperty);
        set => SetValue(MaxColumnsProperty, value);
    }

    public double Gap
    {
        get => GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) || availableSize.Width <= 0 ? MinColumnWidth : availableSize.Width;
        double cell = CellWidth(width, out int columns);
        var visible = Children.Where(c => c.IsVisible).ToList();
        foreach (var child in visible)
        {
            child.Measure(new Size(cell, double.PositiveInfinity));
        }

        return new Size(width, Place(visible, cell, columns, null));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double cell = CellWidth(finalSize.Width, out int columns);
        var placements = new List<(Control Child, Rect Bounds)>();
        Place(Children.Where(c => c.IsVisible).ToList(), cell, columns, placements);
        foreach (var (child, bounds) in placements)
        {
            child.Arrange(bounds);
        }

        return finalSize;
    }

    private double CellWidth(double width, out int columns)
    {
        columns = Math.Clamp((int)Math.Floor((width + Gap) / (MinColumnWidth + Gap)), 1, Math.Max(1, MaxColumns));
        return Math.Max(0, (width - (columns - 1) * Gap) / columns);
    }

    private double Place(IReadOnlyList<Control> children, double cell, int columns, List<(Control Child, Rect Bounds)>? placements)
    {
        var heights = new double[columns];
        foreach (var child in children)
        {
            int column = Array.IndexOf(heights, heights.Min());
            double top = heights[column] > 0 ? heights[column] + Gap : 0;
            placements?.Add((child, new Rect(column * (cell + Gap), top, cell, child.DesiredSize.Height)));
            heights[column] = top + child.DesiredSize.Height;
        }

        return heights.Max();
    }
}
