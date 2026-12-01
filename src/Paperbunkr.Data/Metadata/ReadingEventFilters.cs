using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

internal static class ReadingEventFilters
{
    public static List<ReadingEvent> WithoutBackfill(IEnumerable<ReadingEvent> events)
    {
        var all = events as IList<ReadingEvent> ?? events.ToList();
        var backfilled = all
            .GroupBy(e => (e.ItemType, e.ItemId, e.TimestampUtc))
            .Where(g => g.Select(e => e.Kind).Distinct().Count() > 1)
            .Select(g => g.Key)
            .ToHashSet();
        return all.Where(e => !backfilled.Contains((e.ItemType, e.ItemId, e.TimestampUtc))).ToList();
    }

    public static DateTime ToLocal(DateTime utc, TimeZoneInfo zone)
        => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone);
}
