using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Paperbunkr.App.Views.Stats;

public sealed class TrendSparkline : Control
{
    public static readonly StyledProperty<IReadOnlyList<double>> DataProperty =
        AvaloniaProperty.Register<TrendSparkline, IReadOnlyList<double>>(nameof(Data), Array.Empty<double>());

    static TrendSparkline()
    {
        AffectsRender<TrendSparkline>(DataProperty);
    }

    public IReadOnlyList<double> Data { get => GetValue(DataProperty); set => SetValue(DataProperty, value); }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? 80 : availableSize.Width;
        return new Size(width, 20);
    }

    public override void Render(DrawingContext context)
    {
        var points = Data;
        if (points.Count < 2 || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        double min = points.Min();
        double max = points.Max();
        double range = max - min;

        const double inset = 2;
        double drawableHeight = Math.Max(0, Bounds.Height - inset * 2);
        double stepX = Bounds.Width / (points.Count - 1);

        double Y(double value) => range <= 0
            ? Bounds.Height / 2
            : inset + drawableHeight - ((value - min) / range * drawableHeight);

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(0, Y(points[0])), isFilled: false);
            for (int i = 1; i < points.Count; i++)
            {
                ctx.LineTo(new Point(stepX * i, Y(points[i])));
            }

            ctx.EndFigure(isClosed: false);
        }

        var brush = ResolveBrush("PbAccentBrush", Color.FromRgb(0x5b, 0x8d, 0xef));
        context.DrawGeometry(null, new Pen(brush, 1.5), geometry);
    }

    private IBrush ResolveBrush(string key, Color fallback)
        => this.TryFindResource(key, out object? value) && value is IBrush brush ? brush : new SolidColorBrush(fallback);
}
