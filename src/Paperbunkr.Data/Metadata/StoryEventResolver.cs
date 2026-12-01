using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

internal static class StoryEventResolver
{
    public static StoryEvent GetOrCreate(PaperbunkrDbContext context, string name, IEnumerable<string>? memberSeriesNames = null)
    {
        string trimmed = name.Trim();
        var events = context.StoryEvents.Include(e => e.Aliases).ToList();
        var existing = events.FirstOrDefault(e => string.Equals(e.Name, trimmed, StringComparison.OrdinalIgnoreCase))
            ?? events.FirstOrDefault(e => TitleNormalizer.NamesMatch(e.Name, trimmed, ignoreVolume: false))
            ?? FindByKeys(context, events, trimmed, memberSeriesNames?.ToList() ?? new List<string>());
        if (existing is not null)
        {
            return existing;
        }

        var storyEvent = new StoryEvent
        {
            Name = trimmed,
            Origin = StoryEventOrigin.Provider,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
        context.StoryEvents.Add(storyEvent);
        context.SaveChanges();
        return storyEvent;
    }

    public static StoryEvent GetOrCreateForIssues(PaperbunkrDbContext context, string name, IEnumerable<int> issueIds)
    {
        var ids = issueIds.ToList();
        var series = context.Issues.Where(i => ids.Contains(i.Id)).Select(i => i.Series!.Name)
            .AsEnumerable().OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return GetOrCreate(context, name, series);
    }

    private static StoryEvent? FindByKeys(PaperbunkrDbContext context, List<StoryEvent> events, string name, List<string> incomingSeries)
    {
        if (events.Count == 0)
        {
            return null;
        }

        var seriesByEvent = context.EventMemberships
            .Select(m => new { m.StoryEventId, SeriesName = m.Issue!.Series!.Name })
            .AsEnumerable()
            .Where(x => !string.IsNullOrEmpty(x.SeriesName))
            .GroupBy(x => x.StoryEventId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.SeriesName).Distinct(StringComparer.OrdinalIgnoreCase).ToList());

        foreach (var e in events)
        {
            var series = seriesByEvent.TryGetValue(e.Id, out var s) ? s : new List<string>();
            var allSeries = series.Concat(incomingSeries).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var eventKeys = EventNameKeys.For(e.Name, allSeries, e.Aliases.Select(a => a.Key));
            if (EventNameKeys.For(name, allSeries).Overlaps(eventKeys))
            {
                return e;
            }
        }

        return null;
    }
}
