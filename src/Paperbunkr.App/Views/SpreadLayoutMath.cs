using System;
using Avalonia;

namespace Paperbunkr.App.Views;

internal static class SpreadLayoutMath
{
    public static bool IsPairEligible(PixelSize a, PixelSize b) =>
        a.Width <= a.Height && b.Width <= b.Height;

    public readonly record struct SpreadSize(PixelSize Combined, double LeftWidthFraction);

    public static SpreadSize ComputeCombinedSize(PixelSize a, PixelSize b)
    {
        double commonHeight = Math.Max(a.Height, b.Height);
        double widthA = a.Width * commonHeight / a.Height;
        double widthB = b.Width * commonHeight / b.Height;
        double totalWidth = widthA + widthB;

        var combined = new PixelSize(Math.Max(1, (int)Math.Round(totalWidth)), Math.Max(1, (int)Math.Round(commonHeight)));
        return new SpreadSize(combined, widthA / totalWidth);
    }

    public static (Rect Left, Rect Right) SplitSpread(Rect destRect, double leftWidthFraction)
    {
        double leftWidth = destRect.Width * leftWidthFraction;
        var left = new Rect(destRect.X, destRect.Y, leftWidth, destRect.Height);
        var right = new Rect(destRect.X + leftWidth, destRect.Y, destRect.Width - leftWidth, destRect.Height);
        return (left, right);
    }
}
