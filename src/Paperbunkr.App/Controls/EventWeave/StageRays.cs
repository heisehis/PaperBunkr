using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Paperbunkr.App.Controls.EventMap;

namespace Paperbunkr.App.Controls.EventWeave;

public sealed class StageRays : Control
{
    public static readonly StyledProperty<Point> OriginProperty = AvaloniaProperty.Register<StageRays, Point>(nameof(Origin));

    private const int Count = 72;
    private const double Reach = 360;

    static StageRays() => AffectsRender<StageRays>(OriginProperty);

    public StageRays()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
        ResourcesChanged += (_, _) => InvalidateVisual();
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    public Point Origin
    {
        get => GetValue(OriginProperty);
        set => SetValue(OriginProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var color = EventMapPalette.ResolveColor(this, "PbTextColor");
        var fade = new RadialGradientBrush
        {
            Center = new RelativePoint(Origin, RelativeUnit.Absolute),
            GradientOrigin = new RelativePoint(Origin, RelativeUnit.Absolute),
            RadiusX = new RelativeScalar(Reach, RelativeUnit.Absolute),
            RadiusY = new RelativeScalar(Reach, RelativeUnit.Absolute),
        };
        fade.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 0.08));
        fade.GradientStops.Add(new GradientStop(Color.FromArgb(10, color.R, color.G, color.B), 0.35));
        fade.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1));

        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            for (int i = 0; i < Count; i++)
            {
                double a = i * Math.Tau / Count;
                double b = a + Math.Tau / Count / 6;
                g.BeginFigure(Origin, true);
                g.LineTo(Origin + new Vector(Math.Cos(a) * Reach, Math.Sin(a) * Reach));
                g.LineTo(Origin + new Vector(Math.Cos(b) * Reach, Math.Sin(b) * Reach));
                g.EndFigure(true);
            }
        }

        context.DrawGeometry(fade, null, geometry);
    }
}
