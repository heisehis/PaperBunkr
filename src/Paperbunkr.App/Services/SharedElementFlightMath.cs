using System;
using Avalonia;

namespace Paperbunkr.App.Services;

public static class SharedElementFlightMath
{
    public static SharedElementFlight ComputeFlight(Rect source, Rect destination, CornerRadius sourceRadius, CornerRadius destinationRadius)
    {
        if (!IsUsable(source) || !IsUsable(destination))
        {
            return new SharedElementFlight(0, 0, 1, 1, sourceRadius, destinationRadius, IsNoOp: true);
        }

        double translateX = destination.X - source.X;
        double translateY = destination.Y - source.Y;
        double scaleX = destination.Width / source.Width;
        double scaleY = destination.Height / source.Height;

        return new SharedElementFlight(translateX, translateY, scaleX, scaleY, sourceRadius, destinationRadius, IsNoOp: false);
    }

    private static bool IsUsable(Rect r) =>
        r.Width > 0 && r.Height > 0 &&
        double.IsFinite(r.X) && double.IsFinite(r.Y) && double.IsFinite(r.Width) && double.IsFinite(r.Height);
}

public readonly record struct SharedElementFlight(
    double TranslateX,
    double TranslateY,
    double ScaleX,
    double ScaleY,
    CornerRadius StartRadius,
    CornerRadius EndRadius,
    bool IsNoOp);
