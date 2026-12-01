using System;

namespace Paperbunkr.App.Services;

public enum DayPhaseKind
{
    Morning,
    Afternoon,
    Evening,
    Night,
}

public static class DayPhase
{
    public static DayPhaseKind For(DateTime local) => local.Hour switch
    {
        >= 5 and < 12 => DayPhaseKind.Morning,
        >= 12 and < 17 => DayPhaseKind.Afternoon,
        >= 17 and < 21 => DayPhaseKind.Evening,
        _ => DayPhaseKind.Night,
    };

    public static string Greeting(DayPhaseKind phase) => phase switch
    {
        DayPhaseKind.Morning => "Good morning",
        DayPhaseKind.Afternoon => "Good afternoon",
        DayPhaseKind.Evening => "Good evening",
        _ => "Late-night reading?",
    };

    public static DateTime NextBoundary(DateTime local)
    {
        int[] boundaries = { 5, 12, 17, 21 };
        foreach (int hour in boundaries)
        {
            var candidate = local.Date.AddHours(hour);
            if (candidate > local)
            {
                return candidate;
            }
        }

        return local.Date.AddDays(1).AddHours(5);
    }
}
