using System;
using Avalonia.Animation.Easings;

namespace Paperbunkr.App.Theming.Motion;

public sealed class DampedSpringEasing : Easing
{
    public double Damping { get; set; } = 0.745;

    public double Frequency { get; set; } = 7.6;

    public override double Ease(double progress)
    {
        if (progress <= 0)
        {
            return 0;
        }

        if (progress >= 1)
        {
            return 1;
        }

        double zeta = Damping;
        double omega = Frequency;
        double omegaD = omega * Math.Sqrt(1 - (zeta * zeta));
        double envelope = Math.Exp(-zeta * omega * progress);
        return 1 - (envelope * (Math.Cos(omegaD * progress) + (zeta * omega / omegaD * Math.Sin(omegaD * progress))));
    }
}
