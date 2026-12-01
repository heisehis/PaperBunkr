using System;
using Avalonia;

namespace Paperbunkr.App.Views;

internal static class PageTurnGestureMath
{
    public static bool? ResolveZone(Point point, Size bounds, bool vertical, int divisions)
    {
        double pos = vertical ? point.Y : point.X;
        double extent = vertical ? bounds.Height : bounds.Width;
        if (extent <= 0)
        {
            return null;
        }

        if (divisions == 2)
        {
            return pos >= extent / 2;
        }

        double third = extent / 3;
        if (pos < third)
        {
            return false;
        }

        if (pos > third * 2)
        {
            return true;
        }

        return null;
    }

    public static bool? ResolveFlick(Vector delta, bool vertical, double minDistance)
    {
        double primary = vertical ? delta.Y : delta.X;
        double secondary = vertical ? delta.X : delta.Y;

        if (Math.Abs(primary) < minDistance || Math.Abs(primary) <= Math.Abs(secondary))
        {
            return null;
        }

        return primary < 0;
    }
}
