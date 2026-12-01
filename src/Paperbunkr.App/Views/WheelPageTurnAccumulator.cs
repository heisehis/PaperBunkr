using System;

namespace Paperbunkr.App.Views;

internal sealed class WheelPageTurnAccumulator
{
    private const double DetentThreshold = 1.0;

    private double _accumulated;

    public int Accumulate(double forwardDelta)
    {
        if (forwardDelta == 0 || double.IsNaN(forwardDelta))
        {
            return 0;
        }

        if (Math.Abs(forwardDelta) >= DetentThreshold)
        {
            _accumulated = 0;
            return forwardDelta > 0 ? 1 : -1;
        }

        if (_accumulated != 0 && Math.Sign(forwardDelta) != Math.Sign(_accumulated))
        {
            _accumulated = 0;
        }

        _accumulated += forwardDelta;

        if (_accumulated >= DetentThreshold)
        {
            _accumulated = 0;
            return 1;
        }

        if (_accumulated <= -DetentThreshold)
        {
            _accumulated = 0;
            return -1;
        }

        return 0;
    }

    public void Reset() => _accumulated = 0;

    public static double ForwardScalar(double deltaX, double deltaY) => deltaX - deltaY;
}
