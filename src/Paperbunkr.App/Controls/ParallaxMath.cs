using System;

namespace Paperbunkr.App.Controls;

public static class ParallaxMath
{
    public const double DefaultFactor = 0.35;
    public const double DefaultOverscan = 0.125;

    public static double Offset(double scrolledPast, double frameHeight, double factor = DefaultFactor, double overscanFraction = DefaultOverscan)
    {
        if (frameHeight <= 0 || scrolledPast <= 0)
        {
            return 0;
        }

        double limit = frameHeight * overscanFraction;
        return Math.Clamp(scrolledPast * factor, 0, limit);
    }
}
