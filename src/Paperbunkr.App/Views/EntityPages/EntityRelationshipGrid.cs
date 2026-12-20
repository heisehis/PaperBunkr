using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;

namespace Paperbunkr.App.Views.EntityPages;

public sealed class EntityRelationshipGrid : Panel
{
    public static readonly StyledProperty<int> MaxColumnsProperty =
        AvaloniaProperty.Register<EntityRelationshipGrid, int>(nameof(MaxColumns), 3);

    public static readonly StyledProperty<double> CompactWidthProperty =
        AvaloniaProperty.Register<EntityRelationshipGrid, double>(nameof(CompactWidth), 680);

    public static readonly StyledProperty<double> GapProperty =
        AvaloniaProperty.Register<EntityRelationshipGrid, double>(nameof(Gap), 8);

    static EntityRelationshipGrid()
    {
        AffectsMeasure<EntityRelationshipGrid>(MaxColumnsProperty, CompactWidthProperty, GapProperty);
    }

    public int MaxColumns
    {
        get => GetValue(MaxColumnsProperty);
        set => SetValue(MaxColumnsProperty, value);
    }

    public double CompactWidth
    {
        get => GetValue(CompactWidthProperty);
        set => SetValue(CompactWidthProperty, value);
    }

    public double Gap
    {
        get => GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    private double FiniteWidth(double width) => double.IsFinite(width)
        ? Math.Max(0, width)
        : double.IsFinite(Bounds.Width) && Bounds.Width > 0 ? Bounds.Width : Math.Max(0, CompactWidth);

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = FiniteWidth(availableSize.Width);
        int columns = width <= CompactWidth ? 1 : Math.Clamp(MaxColumns, 1, 3);
        double gap = Math.Max(0, Gap);
        double cellWidth = Math.Max(0, (width - (columns - 1) * gap) / columns);
        foreach (var child in Children)
        {
            if (child.IsVisible) child.Measure(new Size(cellWidth, double.PositiveInfinity));
        }

        return new Size(width, Place(width, false));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Place(FiniteWidth(finalSize.Width), true);
        return finalSize;
    }

    private double Place(double width, bool arrange)
    {
        var children = new List<Control>();
        foreach (var child in Children)
        {
            if (child.IsVisible) children.Add(child);
        }

        int columns = width <= CompactWidth ? 1 : Math.Clamp(MaxColumns, 1, 3);
        double gap = Math.Max(0, Gap);
        double cellWidth = Math.Max(0, (width - (columns - 1) * gap) / columns);
        double y = 0;
        for (int start = 0; start < children.Count; start += columns)
        {
            int end = Math.Min(children.Count, start + columns);
            double height = 0;
            for (int index = start; index < end; index++) height = Math.Max(height, children[index].DesiredSize.Height);
            if (arrange)
            {
                for (int index = start; index < end; index++)
                    children[index].Arrange(new Rect((index - start) * (cellWidth + gap), y, cellWidth, height));
            }

            y += height + (end < children.Count ? gap : 0);
        }

        return y;
    }
}
