using System;
using System.Globalization;

namespace Paperbunkr.App.ViewModels;

public static class HistoryDayLabel
{
    public static string For(DateTime localDate, DateTime localToday)
    {
        int daysAgo = (localToday.Date - localDate.Date).Days;
        if (daysAgo <= 0)
        {
            return "TODAY";
        }

        if (daysAgo == 1)
        {
            return "YESTERDAY";
        }

        if (daysAgo < 7)
        {
            return localDate.ToString("dddd", CultureInfo.InvariantCulture).ToUpperInvariant();
        }

        string format = localDate.Year == localToday.Year ? "MMM d" : "MMM d, yyyy";
        return localDate.ToString(format, CultureInfo.InvariantCulture).ToUpperInvariant();
    }
}
