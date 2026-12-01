using System;

namespace Paperbunkr.App.Controls;

public static class WheelEasingMath
{
    public const double StockNotchPixels = 50;

    public const double TimeConstantSeconds = 0.06;

    public const double SnapDistancePixels = 0.5;

    public static bool IsMouseWheelNotch(double deltaX, double deltaY) =>
        deltaX == 0 && Math.Abs(deltaY) >= 1 && Math.Abs(deltaY - Math.Round(deltaY)) < 0.01;

    public static double Retarget(double basis, double notches, double maxOffset) =>
        Math.Clamp(basis - (notches * StockNotchPixels), 0, Math.Max(0, maxOffset));

    public static double Advance(double current, double target, double dtSeconds)
    {
        if (Math.Abs(target - current) <= SnapDistancePixels)
        {
            return target;
        }

        double k = 1 - Math.Exp(-Math.Max(0, dtSeconds) / TimeConstantSeconds);
        double next = current + ((target - current) * k);
        return Math.Abs(target - next) <= SnapDistancePixels ? target : next;
    }

    public static bool MovedExternally(double lastSetByAnimation, double actualOffset) =>
        Math.Abs(actualOffset - lastSetByAnimation) > 1.0;
}
