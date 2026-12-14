using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;

namespace Paperbunkr.App.Controls;

public sealed class FormFlowPanel : Panel
{
    public static readonly AttachedProperty<int> SpanProperty =
        AvaloniaProperty.RegisterAttached<FormFlowPanel, Control, int>("Span", 1);

    public static readonly StyledProperty<int> ColumnsProperty =
        AvaloniaProperty.Register<FormFlowPanel, int>(nameof(Columns), 4);

    public static readonly StyledProperty<double> ColumnGapProperty =
        AvaloniaProperty.Register<FormFlowPanel, double>(nameof(ColumnGap), 12);

    public static readonly StyledProperty<double> RowGapProperty =
        AvaloniaProperty.Register<FormFlowPanel, double>(nameof(RowGap), 12);

    public static readonly StyledProperty<double> MinColumnWidthProperty =
        AvaloniaProperty.Register<FormFlowPanel, double>(nameof(MinColumnWidth), 150);

    static FormFlowPanel()
    {
        AffectsMeasure<FormFlowPanel>(ColumnsProperty, ColumnGapProperty, RowGapProperty, MinColumnWidthProperty);
        SpanProperty.Changed.AddClassHandler<Control>((control, _) => (control.Parent as FormFlowPanel)?.InvalidateMeasure());
    }

    public static int GetSpan(Control control) => control.GetValue(SpanProperty);

    private static Control? Inner(Control control) => control is ContentPresenter { Child: Control inner } ? inner : null;

    private static int SpanOf(Control control) => GetSpan(Inner(control) ?? control);

    private static bool IsShown(Control control) => control.IsVisible && (Inner(control)?.IsVisible ?? true);

    public static void SetSpan(Control control, int value) => control.SetValue(SpanProperty, value);

    public int Columns
    {
        get => GetValue(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    public double ColumnGap
    {
        get => GetValue(ColumnGapProperty);
        set => SetValue(ColumnGapProperty, value);
    }

    public double RowGap
    {
        get => GetValue(RowGapProperty);
        set => SetValue(RowGapProperty, value);
    }

    public double MinColumnWidth
    {
        get => GetValue(MinColumnWidthProperty);
        set => SetValue(MinColumnWidthProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) || availableSize.Width <= 0 ? MinColumnWidth * Columns : availableSize.Width;
        int columns = ColumnsFor(width);
        double cell = CellWidth(width, columns);
        var visible = Children.Where(IsShown).ToList();
        foreach (var child in visible)
        {
            int span = Math.Clamp(SpanOf(child), 1, columns);
            child.Measure(new Size(cell * span + ColumnGap * (span - 1), double.PositiveInfinity));
        }

        return new Size(width, Place(visible, cell, columns, null));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        int columns = ColumnsFor(finalSize.Width);
        double cell = CellWidth(finalSize.Width, columns);
        var placements = new List<(Control Child, Rect Bounds)>();
        Place(Children.Where(IsShown).ToList(), cell, columns, placements);
        foreach (var (child, bounds) in placements)
        {
            child.Arrange(bounds);
        }

        return finalSize;
    }

    private int ColumnsFor(double width) =>
        Math.Clamp((int)Math.Floor((width + ColumnGap) / (MinColumnWidth + ColumnGap)), 1, Math.Max(1, Columns));

    private double CellWidth(double width, int columns) => Math.Max(0, (width - ColumnGap * (columns - 1)) / columns);

    private double Place(IReadOnlyList<Control> children, double cell, int columns, List<(Control Child, Rect Bounds)>? placements)
    {
        double y = 0;
        int column = 0;
        double rowHeight = 0;
        foreach (var child in children)
        {
            int span = Math.Clamp(SpanOf(child), 1, columns);
            if (column + span > columns)
            {
                y += rowHeight + RowGap;
                column = 0;
                rowHeight = 0;
            }

            double height = child.DesiredSize.Height;
            placements?.Add((child, new Rect(column * (cell + ColumnGap), y, cell * span + ColumnGap * (span - 1), height)));
            rowHeight = Math.Max(rowHeight, height);
            column += span;
            if (column >= columns)
            {
                y += rowHeight + RowGap;
                column = 0;
                rowHeight = 0;
            }
        }

        return column > 0 ? y + rowHeight : Math.Max(0, y - RowGap);
    }
}
