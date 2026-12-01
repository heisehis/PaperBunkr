using System;
using System.Collections.Generic;
using Avalonia;

namespace Paperbunkr.App.Views;

internal static class PageTransitionMath
{
    public static (double OutgoingOffset, double IncomingOffset) SlideOffset(PageTransitionDirection direction, double progress, double mainAxisExtent)
    {
        double p = Math.Clamp(progress, 0, 1);
        double sign = direction is PageTransitionDirection.Right or PageTransitionDirection.Down ? 1 : -1;

        double outgoingOffset = -sign * p * mainAxisExtent;
        double incomingOffset = sign * (1 - p) * mainAxisExtent;
        return (outgoingOffset, incomingOffset);
    }

    public static (double OutgoingAlpha, double IncomingAlpha) CrossfadeAlpha(double progress)
    {
        double p = Math.Clamp(progress, 0, 1);
        return (1 - p, p);
    }

    public static double Smooth(double progress)
    {
        double p = Math.Clamp(progress, 0, 1);
        return p * p * (3 - (2 * p));
    }

    public static (bool NewMoves, double Offset) BookOffset(PageTransitionDirection direction, bool forwardReading, double progress, double mainAxisExtent)
    {
        double e = Smooth(progress);
        double sign = direction is PageTransitionDirection.Right or PageTransitionDirection.Down ? 1 : -1;
        return forwardReading ? (true, sign * (1 - e) * mainAxisExtent) : (false, -sign * e * mainAxisExtent);
    }

    public static bool IsForwardReading(PageTransitionDirection direction, bool isRightToLeft) => direction switch
    {
        PageTransitionDirection.Right => !isRightToLeft,
        PageTransitionDirection.Left => isRightToLeft,
        PageTransitionDirection.Down => true,
        _ => false,
    };

    public static (Point FoldPoint, Vector Normal, bool Active) CurlFold(Rect page, double progress, bool mirrored)
    {
        double e = Smooth(progress);
        double sign = mirrored ? 1 : -1;
        var corner = new Point(mirrored ? page.Left : page.Right, page.Bottom);
        var drag = new Point(corner.X + (sign * 2.05 * page.Width * Math.Pow(e, 1.5)), corner.Y - (0.36 * page.Height * Math.Sin(Math.PI * e)));
        var delta = corner - drag;
        double length = Math.Sqrt((delta.X * delta.X) + (delta.Y * delta.Y));
        if (length < 0.5)
        {
            return (corner, new Vector(-sign, 0), false);
        }

        return (new Point((corner.X + drag.X) / 2, (corner.Y + drag.Y) / 2), new Vector(delta.X / length, delta.Y / length), true);
    }

    public static List<Point> Corners(Rect r) => [r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft];

    public static List<Point> ClipToSide(IReadOnlyList<Point> polygon, Point on, Vector normal, bool normalSide)
    {
        double Side(Point p) => ((p.X - on.X) * normal.X) + ((p.Y - on.Y) * normal.Y);
        bool Inside(Point p) => normalSide ? Side(p) >= 0 : Side(p) <= 0;

        var result = new List<Point>();
        for (int i = 0; i < polygon.Count; i++)
        {
            var current = polygon[i];
            var next = polygon[(i + 1) % polygon.Count];
            bool currentIn = Inside(current);
            bool nextIn = Inside(next);
            if (currentIn)
            {
                result.Add(current);
            }

            if (currentIn != nextIn)
            {
                double a = Side(current);
                double b = Side(next);
                double t = a / (a - b);
                result.Add(new Point(current.X + ((next.X - current.X) * t), current.Y + ((next.Y - current.Y) * t)));
            }
        }

        return result;
    }

    public static Point Reflect(Point point, Point on, Vector normal)
    {
        double d = ((point.X - on.X) * normal.X) + ((point.Y - on.Y) * normal.Y);
        return new Point(point.X - (2 * d * normal.X), point.Y - (2 * d * normal.Y));
    }
}
