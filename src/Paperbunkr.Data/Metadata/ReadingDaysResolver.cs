using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record ReadingDay(DateOnly Date, int Pages, int Items, int Finished);

public sealed record ReadingDayItem(
    ReadingItemType ItemType,
    int ItemId,
    int? SeriesId,
    string Title,
    string? Label,
    int Pages,
    bool Finished,
    DateTime FirstLocal,
    bool IsImported = false);

public static class ReadingDaysResolver
{
    public const int DefaultSpan = 371;

    public static IReadOnlyList<ReadingDay> Build(PaperbunkrDbContext context, DateTime nowUtc, TimeZoneInfo? zone = null, int span = DefaultSpan)
    {
        var timeZone = zone ?? TimeZoneInfo.Local;
        var today = DateOnly.FromDateTime(ReadingEventFilters.ToLocal(nowUtc, timeZone));
        var first = today.AddDays(-(span - 1));
        var cutoff = nowUtc.AddDays(-(span + 1));

        var events = ReadingEventFilters.WithoutBackfill(
            context.ReadingEvents.AsNoTracking().Where(e => e.TimestampUtc >= cutoff).ToList());

        var byDay = events
            .GroupBy(e => DateOnly.FromDateTime(ReadingEventFilters.ToLocal(e.TimestampUtc, timeZone)))
            .ToDictionary(g => g.Key, g => g.GroupBy(e => (e.ItemType, e.ItemId)).ToList());

        var result = new List<ReadingDay>(span);
        for (var date = first; date <= today; date = date.AddDays(1))
        {
            if (!byDay.TryGetValue(date, out var items))
            {
                result.Add(new ReadingDay(date, 0, 0, 0));
                continue;
            }

            result.Add(new ReadingDay(
                date,
                items.Sum(PagesOf),
                items.Count,
                items.Count(i => i.Any(e => e.Kind == ReadingEventKind.Finished))));
        }

        return result;
    }

    public static IReadOnlyList<ReadingDayItem> Detail(PaperbunkrDbContext context, DateOnly date, TimeZoneInfo? zone = null)
    {
        var timeZone = zone ?? TimeZoneInfo.Local;
        var from = date.ToDateTime(TimeOnly.MinValue).AddDays(-1);
        var to = date.ToDateTime(TimeOnly.MinValue).AddDays(2);

        var all = context.ReadingEvents.AsNoTracking().Where(e => e.TimestampUtc >= from && e.TimestampUtc < to).ToList()
            .Where(e => DateOnly.FromDateTime(ReadingEventFilters.ToLocal(e.TimestampUtc, timeZone)) == date)
            .ToList();
        var events = ReadingEventFilters.WithoutBackfill(all);
        bool imported = events.Count == 0 && all.Count > 0;
        if (imported)
        {
            events = all;
        }

        return events
            .GroupBy(e => (e.ItemType, e.ItemId))
            .Select(g =>
            {
                var latest = g.OrderByDescending(e => e.TimestampUtc).First();
                return new ReadingDayItem(
                    g.Key.ItemType,
                    g.Key.ItemId,
                    latest.SeriesId,
                    g.Select(e => e.SeriesTitle).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t)) ?? string.Empty,
                    g.Select(e => e.ItemLabel).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t)),
                    PagesOf(g),
                    g.Any(e => e.Kind == ReadingEventKind.Finished),
                    ReadingEventFilters.ToLocal(g.Min(e => e.TimestampUtc), timeZone),
                    imported);
            })
            .OrderBy(i => i.FirstLocal)
            .ToList();
    }

    private static int PagesOf(IEnumerable<ReadingEvent> events)
    {
        int sessions = 0;
        int finished = 0;
        foreach (var e in events)
        {
            if (e.Kind == ReadingEventKind.Finished)
            {
                finished = Math.Max(finished, e.PagesRead ?? 0);
            }
            else
            {
                sessions += e.PagesRead ?? 0;
            }
        }

        return Math.Max(sessions, finished);
    }
}
