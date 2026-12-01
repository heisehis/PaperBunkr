using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Paperbunkr.App.Services.Reader;

public static class WarmShiftSchedule
{
    public const int MinutesPerDay = 24 * 60;

    public static bool IsActive(TimeOnly now, int startMinutes, int endMinutes)
    {
        int start = Normalize(startMinutes);
        int end = Normalize(endMinutes);
        if (start == end)
        {
            return false;
        }

        int minute = (now.Hour * 60) + now.Minute;
        return start < end
            ? minute >= start && minute < end
            : minute >= start || minute < end;
    }

    public static double WarmthFor(int strengthPercent) => Math.Clamp(strengthPercent, 0, 100) / 100.0;

    public static string Format(int minutes)
    {
        int m = Normalize(minutes);
        return $"{m / 60:00}:{m % 60:00}";
    }

    public static bool TryParse(string? text, out int minutes)
    {
        minutes = 0;
        if (string.IsNullOrWhiteSpace(text) || !TimeOnly.TryParseExact(text.Trim(), ["H:mm", "HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        {
            return false;
        }

        minutes = (time.Hour * 60) + time.Minute;
        return true;
    }

    public static IReadOnlyList<string> HalfHourChoices { get; } = Enumerable.Range(0, 48).Select(i => Format(i * 30)).ToArray();

    private static int Normalize(int minutes) => ((minutes % MinutesPerDay) + MinutesPerDay) % MinutesPerDay;
}
