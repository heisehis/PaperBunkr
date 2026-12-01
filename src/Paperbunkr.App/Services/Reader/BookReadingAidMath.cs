using System;

namespace Paperbunkr.App.Services.Reader;

public static class BookRulerMath
{
    public const int LinesInBand = 2;

    public static (double Top, double Height) Band(double pointerY, double lineHeightPx, double viewportHeight)
    {
        double height = Math.Max(0, lineHeightPx) * LinesInBand;
        if (height >= viewportHeight)
        {
            return (0, Math.Max(0, viewportHeight));
        }

        double top = Math.Clamp(pointerY - height / 2, 0, viewportHeight - height);
        return (top, height);
    }

    public static double Step(double top, double lineHeightPx, int lines, double viewportHeight)
    {
        double height = Math.Max(0, lineHeightPx) * LinesInBand;
        return Math.Clamp(top + lines * Math.Max(0, lineHeightPx), 0, Math.Max(0, viewportHeight - height));
    }
}

public static class BookAutoScrollMath
{
    public const int MinSpeed = 1;
    public const int MaxSpeed = 8;
    public const int DefaultSpeed = 3;

    private const double LinesPerSecondPerStep = 0.15;

    public static int ClampSpeed(int speed) => Math.Clamp(speed, MinSpeed, MaxSpeed);

    public static double PixelsPerSecond(int speed, double lineHeightPx) =>
        Math.Max(0, lineHeightPx) * LinesPerSecondPerStep * ClampSpeed(speed);
}
