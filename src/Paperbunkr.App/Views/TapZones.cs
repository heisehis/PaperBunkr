using System;
using Avalonia;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Views;

public enum TapAction
{
    None,

    Previous,

    Next,

    Left,

    Right,

    Menu,
}

public enum TapInput
{
    Mouse,
    Touch,
}

internal static class TapZoneResolver
{
    private readonly record struct Region(double Left, double Top, double Right, double Bottom, TapAction Action)
    {
        public bool Contains(double x, double y) => x >= Left && x < Right && y >= Top && y < Bottom;
    }

    private static readonly Region[] LShaped =
    [
        new(0, 0.33, 0.33, 0.66, TapAction.Previous),
        new(0, 0, 1, 0.33, TapAction.Previous),
        new(0.66, 0.33, 1, 0.66, TapAction.Next),
        new(0, 0.66, 1, 1, TapAction.Next),
    ];

    private static readonly Region[] Kindlish =
    [
        new(0.33, 0.33, 1, 1, TapAction.Next),
        new(0, 0.33, 0.33, 1, TapAction.Previous),
    ];

    private static readonly Region[] Edge =
    [
        new(0, 0, 0.33, 1, TapAction.Next),
        new(0.33, 0.66, 0.66, 1, TapAction.Previous),
        new(0.66, 0, 1, 1, TapAction.Next),
    ];

    private static readonly Region[] RightAndLeft =
    [
        new(0, 0, 0.33, 1, TapAction.Left),
        new(0.66, 0, 1, 1, TapAction.Right),
    ];

    public static TapAction Resolve(Point point, Size size, TapZoneLayout layout, TapZoneInvert invert, TapInput input, bool tapZonesForMouse,
        bool rightToLeft, bool vertical, bool continuous)
    {
        if (size.Width <= 0 || size.Height <= 0 || layout == TapZoneLayout.Disabled)
        {
            return TapAction.None;
        }

        bool useDefault = layout == TapZoneLayout.Default || (input == TapInput.Mouse && !tapZonesForMouse);
        if (useDefault)
        {
            return continuous ? TapAction.None : ResolveDefault(point, size, input, vertical);
        }

        double x = Math.Clamp(point.X / size.Width, 0, 0.999999);
        double y = Math.Clamp(point.Y / size.Height, 0, 0.999999);

        if (rightToLeft && layout != TapZoneLayout.RightAndLeft)
        {
            x = 1 - x;
        }

        if (invert is TapZoneInvert.Horizontal or TapZoneInvert.Both)
        {
            x = 1 - x;
        }

        if (invert is TapZoneInvert.Vertical or TapZoneInvert.Both)
        {
            y = 1 - y;
        }

        x = Math.Min(x, 0.999999);
        y = Math.Min(y, 0.999999);

        var regions = layout switch
        {
            TapZoneLayout.LShaped => LShaped,
            TapZoneLayout.Kindlish => Kindlish,
            TapZoneLayout.Edge => Edge,
            TapZoneLayout.RightAndLeft => RightAndLeft,
            _ => [],
        };

        foreach (var region in regions)
        {
            if (region.Contains(x, y))
            {
                return region.Action;
            }
        }

        return input == TapInput.Touch ? TapAction.Menu : TapAction.None;
    }

    private static TapAction ResolveDefault(Point point, Size size, TapInput input, bool vertical)
    {
        double pos = vertical ? point.Y : point.X;
        double extent = vertical ? size.Height : size.Width;

        if (input == TapInput.Mouse)
        {
            return pos >= extent / 2 ? TapAction.Right : TapAction.Left;
        }

        double third = extent / 3;
        if (pos < third)
        {
            return TapAction.Left;
        }

        return pos > third * 2 ? TapAction.Right : TapAction.Menu;
    }
}
