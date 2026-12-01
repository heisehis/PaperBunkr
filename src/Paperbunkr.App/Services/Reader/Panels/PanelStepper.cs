using System;
using System.Collections.Generic;

namespace Paperbunkr.App.Services.Reader.Panels;

public enum PanelStepOutcome
{
    Moved,

    PastEnd,

    PastStart,
}

public static class PanelStepper
{
    public static (PanelStepOutcome Outcome, int Index) Step(int count, int current, bool forward)
    {
        if (count <= 0)
        {
            return (forward ? PanelStepOutcome.PastEnd : PanelStepOutcome.PastStart, -1);
        }

        if (current < 0)
        {
            return (PanelStepOutcome.Moved, forward ? 0 : count - 1);
        }

        int next = forward ? current + 1 : current - 1;
        if (next >= count)
        {
            return (PanelStepOutcome.PastEnd, current);
        }

        return next < 0 ? (PanelStepOutcome.PastStart, current) : (PanelStepOutcome.Moved, next);
    }

    public static int Landing(int count, bool arrivedGoingForward) => count <= 0 ? -1 : arrivedGoingForward ? 0 : count - 1;

    public static int IndexAt(IReadOnlyList<PanelRect> panels, double x, double y)
    {
        int best = -1;
        double bestDistance = double.MaxValue;
        for (int i = 0; i < panels.Count; i++)
        {
            if (panels[i].Contains(x, y))
            {
                return i;
            }

            double dx = panels[i].CenterX - x;
            double dy = panels[i].CenterY - y;
            double distance = (dx * dx) + (dy * dy);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }

        return best;
    }

    public static int ContainingIndex(IReadOnlyList<PanelRect> panels, double x, double y)
    {
        for (int i = 0; i < panels.Count; i++)
        {
            if (panels[i].Contains(x, y))
            {
                return i;
            }
        }

        return -1;
    }

    public static string Label(int index, int count) => count <= 0 || index < 0 ? string.Empty : $"Panel {index + 1}/{count}";
}

public readonly record struct ZoomPanTween(double FromZoom, double FromPanX, double FromPanY, double ToZoom, double ToPanX, double ToPanY, double DurationMs)
{
    public const double DefaultDurationMs = 180;

    public static double EaseOutCubic(double t)
    {
        double u = 1 - Math.Clamp(t, 0, 1);
        return 1 - (u * u * u);
    }

    public bool IsComplete(double elapsedMs) => DurationMs <= 0 || elapsedMs >= DurationMs;

    public (double Zoom, double PanX, double PanY) Evaluate(double elapsedMs)
    {
        if (IsComplete(elapsedMs))
        {
            return (ToZoom, ToPanX, ToPanY);
        }

        double e = EaseOutCubic(elapsedMs / DurationMs);
        double zoom = FromZoom * Math.Pow(ToZoom / FromZoom, e);
        return (zoom, FromPanX + ((ToPanX - FromPanX) * e), FromPanY + ((ToPanY - FromPanY) * e));
    }
}
