using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Paperbunkr.App.Views;

namespace Paperbunkr.App.Controls;

public sealed class ProgressArcRing : Control
{
    public static readonly StyledProperty<double> FractionProperty =
        AvaloniaProperty.Register<ProgressArcRing, double>(nameof(Fraction));

    public static readonly StyledProperty<bool> IsIndeterminateProperty =
        AvaloniaProperty.Register<ProgressArcRing, bool>(nameof(IsIndeterminate));

    public const double Size = 26;
    private const double Stroke = 2.5;

    static ProgressArcRing()
    {
        AffectsRender<ProgressArcRing>(FractionProperty, IsIndeterminateProperty);
    }

    public ProgressArcRing()
    {
        IsHitTestVisible = false;
        Focusable = false;
    }

    public double Fraction { get => GetValue(FractionProperty); set => SetValue(FractionProperty, value); }

    public bool IsIndeterminate { get => GetValue(IsIndeterminateProperty); set => SetValue(IsIndeterminateProperty, value); }

    protected override Size MeasureOverride(Size availableSize) => new(Size, Size);

    public override void Render(DrawingContext context)
    {
        var track = ResolveBrush("PbBorderBrush", Color.FromRgb(0x33, 0x35, 0x3D));
        var value = ResolveBrush("PbAccentBrush", Color.FromRgb(0x5B, 0x8D, 0xEF));
        var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
        double radius = (Math.Min(Bounds.Width, Bounds.Height) - Stroke) / 2;
        if (radius <= 0)
        {
            return;
        }

        context.DrawEllipse(null, new Pen(track, Stroke), center, radius, radius);

        double sweepFraction = IsIndeterminate ? 0.25 : Math.Clamp(Fraction, 0, 1);
        if (sweepFraction <= 0.004)
        {
            return;
        }

        var pen = new Pen(value, Stroke, lineCap: PenLineCap.Round);
        if (sweepFraction >= 0.999)
        {
            context.DrawEllipse(null, pen, center, radius, radius);
        }
        else
        {
            context.DrawGeometry(null, pen, ArcGeometry.CreateArc(center, radius, ArcGeometry.TopAngle, sweepFraction * Math.PI * 2));
        }
    }

    private IBrush ResolveBrush(string key, Color fallback)
        => this.TryFindResource(key, out object? found) && found is IBrush brush ? brush : new SolidColorBrush(fallback);
}
