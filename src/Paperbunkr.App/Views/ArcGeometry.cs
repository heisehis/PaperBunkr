using System;
using Avalonia;
using Avalonia.Media;

namespace Paperbunkr.App.Views;

public static class ArcGeometry
{
    public const double TopAngle = -Math.PI / 2;

    public static Point PointOnCircle(Point center, double radius, double angle)
        => new(center.X + radius * Math.Cos(angle), center.Y + radius * Math.Sin(angle));

    public static StreamGeometry CreateArc(Point center, double radius, double startAngle, double sweep)
    {
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(PointOnCircle(center, radius, startAngle), false);
            ctx.ArcTo(
                PointOnCircle(center, radius, startAngle + sweep), new Size(radius, radius),
                0, sweep > Math.PI, SweepDirection.Clockwise);
            ctx.EndFigure(false);
        }

        return geometry;
    }
}
