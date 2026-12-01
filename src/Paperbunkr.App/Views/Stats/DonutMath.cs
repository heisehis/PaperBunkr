using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;

namespace Paperbunkr.App.Views.Stats;

public static class DonutMath
{
    public const double MinSweep = Math.PI / 60;

    public static double[] Sweeps(IReadOnlyList<int> counts)
    {
        var sweeps = new double[counts.Count];
        double total = counts.Sum(c => (double)c);
        if (counts.Count == 0 || total <= 0)
        {
            return sweeps;
        }

        double scale = Math.Max(0, (Math.PI * 2) - (counts.Count * MinSweep)) / total;
        for (int i = 0; i < counts.Count; i++)
        {
            sweeps[i] = (counts[i] * scale) + MinSweep;
        }

        return sweeps;
    }

    public static int HitTest(IReadOnlyList<double> sweeps, Point center, double outerRadius, double thickness, Point point)
    {
        double dx = point.X - center.X;
        double dy = point.Y - center.Y;
        double distance = Math.Sqrt((dx * dx) + (dy * dy));
        if (distance > outerRadius + 2 || distance < outerRadius - thickness - 2)
        {
            return -1;
        }

        double angle = Math.Atan2(dy, dx) - ArcGeometry.TopAngle;
        angle %= Math.PI * 2;
        if (angle < 0)
        {
            angle += Math.PI * 2;
        }

        double cursor = 0;
        for (int i = 0; i < sweeps.Count; i++)
        {
            cursor += sweeps[i];
            if (angle < cursor)
            {
                return i;
            }
        }

        return -1;
    }
}
