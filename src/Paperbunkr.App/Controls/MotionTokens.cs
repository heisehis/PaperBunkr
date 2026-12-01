using System;
using Avalonia;
using Paperbunkr.App.Theming.Motion;

namespace Paperbunkr.App.Controls;

public static class MotionTokens
{
    public static TimeSpan GetFast() => MotionPolicy.Resolve(MotionRole.Hover).Fade;

    public static TimeSpan GetStandard() => MotionPolicy.Resolve(MotionRole.Reveal).Fade;

    public static TimeSpan GetLarge() => MotionPolicy.FlightDuration();

    public static MotionSpec Get(MotionRole role) => MotionPolicy.Resolve(role);

    public static TimeSpan GetRevealExit() => MotionPolicy.Resolve(MotionRole.Reveal).Exit;

    public static bool IsReducedMotion() => MotionPolicy.IsReducedMotion(MotionPolicy.Preference);
}
