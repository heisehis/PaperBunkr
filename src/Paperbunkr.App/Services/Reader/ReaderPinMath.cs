using System;
using Avalonia;

namespace Paperbunkr.App.Services.Reader;

public enum PinSize
{
    Small,
    Medium,
    Large,
}

public enum PinCorner
{
    TopLeft,
    TopRight,
    BottomLeft,
    BottomRight,
}

public static class ReaderPinMath
{
    public const int CopyLongSide = 600;

    public static double WidthFor(PinSize size) => size switch
    {
        PinSize.Small => 160,
        PinSize.Medium => 260,
        _ => 400,
    };

    public static PinSize Next(PinSize size) => size == PinSize.Large ? PinSize.Small : size + 1;

    public static PinSize Step(PinSize size, bool up) => up ? (PinSize)Math.Min((int)size + 1, (int)PinSize.Large) : (PinSize)Math.Max((int)size - 1, (int)PinSize.Small);

    public static PinCorner NearestCorner(Point point, Size bounds)
    {
        bool right = point.X >= bounds.Width / 2;
        bool bottom = point.Y >= bounds.Height / 2;
        return (right, bottom) switch
        {
            (false, false) => PinCorner.TopLeft,
            (true, false) => PinCorner.TopRight,
            (false, true) => PinCorner.BottomLeft,
            _ => PinCorner.BottomRight,
        };
    }

    public static PixelSize CopySize(PixelSize source)
    {
        int longest = Math.Max(source.Width, source.Height);
        if (longest <= 0)
        {
            return new PixelSize(1, 1);
        }

        double scale = Math.Min(1.0, CopyLongSide / (double)longest);
        return new PixelSize(Math.Max(1, (int)Math.Round(source.Width * scale)), Math.Max(1, (int)Math.Round(source.Height * scale)));
    }

    public static Thickness MarginFor(PinCorner corner) => corner switch
    {
        PinCorner.TopLeft => new Thickness(16, 64, 0, 0),
        PinCorner.TopRight => new Thickness(0, 64, 16, 0),
        PinCorner.BottomLeft => new Thickness(16, 0, 0, 90),
        _ => new Thickness(0, 0, 16, 90),
    };
}
