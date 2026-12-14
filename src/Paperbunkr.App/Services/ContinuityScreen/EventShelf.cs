using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services.EventMap;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Services.ContinuityScreen;

public sealed record EventShelfItem(
    int Id,
    string Name,
    IReadOnlyList<StoryEventType> Types,
    int? Year,
    bool IsPinned,
    IReadOnlyList<StoryNode> Nodes)
{
    public int Total => EventStory.OwnedCount(Nodes);

    public int Read => EventStory.ReadCount(Nodes);

    public bool IsFinished => Total > 0 && Read == Total;

    public bool IsReading => Read > 0 && Read < Total;

    public double Progress => Total == 0 ? 0 : (double)Read / Total;

    public string? CoverKey => Nodes.FirstOrDefault(n => n.IsMain && n.CoverKey is not null)?.CoverKey
        ?? Nodes.FirstOrDefault(n => n.CoverKey is not null)?.CoverKey;

    public string TypeLabel => Types.Count == 0 ? "Event" : string.Join(" · ", Types.Select(FormatType));

    public static string FormatType(StoryEventType type) => type switch
    {
        StoryEventType.LimitedSeries => "Limited Series",
        StoryEventType.StoryArc => "Story Arc",
        StoryEventType.OneShotOrSpecial => "One-shot / Special",
        _ => type.ToString(),
    };
}

public sealed record ContinuityRun(int SeriesId, string Name, int? StartYear, int? EndYear, string? CoverKey = null);

public sealed record ContinuityShelfItem(
    int Id,
    string Name,
    string? Publisher,
    string? Designation,
    string? Description,
    IReadOnlyList<ContinuityRun> Runs,
    IReadOnlyList<EventShelfItem> Events)
{
    public int Total => Events.Sum(e => e.Total);

    public int Read => Events.Sum(e => e.Read);
}

public static class EventShelf
{
    public static IReadOnlyList<EventShelfItem> LoadEvents(PaperbunkrDbContext context)
    {
        var events = context.StoryEvents.AsNoTracking()
            .Select(e => new { e.Id, e.Name, e.IsPinned, e.StartDate })
            .ToList();
        var endpoints = context.StoryEvents.AsNoTracking()
            .Include(e => e.DateEndpoints)
            .ToList()
            .ToDictionary(e => e.Id, e => e.DateEndpoints.FirstOrDefault(d => !d.IsEnd)?.Year);
        var types = context.StoryEventTypeAssignments.AsNoTracking()
            .Select(t => new { t.StoryEventId, t.Type })
            .ToList()
            .GroupBy(t => t.StoryEventId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<StoryEventType>)g.Select(t => t.Type).ToList());
        var members = context.EventMemberships.AsNoTracking()
            .Include(m => m.Issue).ThenInclude(i => i!.Series)
            .OrderBy(m => m.Position)
            .ToList()
            .Where(m => m.Issue is not null)
            .GroupBy(m => m.StoryEventId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<StoryNode>)g.Select(Node).ToList());

        return events.Select(e =>
        {
            var nodes = members.GetValueOrDefault(e.Id) ?? Array.Empty<StoryNode>();
            int? year = endpoints.GetValueOrDefault(e.Id) ?? e.StartDate?.Year ?? nodes.Select(n => n.Year).Where(y => y > 0).Min();
            return new EventShelfItem(e.Id, e.Name, types.GetValueOrDefault(e.Id) ?? Array.Empty<StoryEventType>(), year, e.IsPinned, nodes);
        }).ToList();
    }

    private static StoryNode Node(EventMembership member)
    {
        var issue = member.Issue!;
        return new StoryNode(
            member.Id,
            issue.Id,
            issue.SeriesId,
            issue.Series?.Name ?? issue.EffectiveTitle() ?? "Unknown",
            issue.EffectiveNumber() ?? string.Empty,
            member.Role,
            issue.HasBeenRead(),
            issue.IsInProgress(),
            issue.FileIsMissing,
            CoverFingerprint.Stem(issue.Id, issue.FilePath, issue.FileSize),
            issue.EffectiveYear());
    }

    public static IReadOnlyList<ContinuityShelfItem> LoadContinuities(PaperbunkrDbContext context, IReadOnlyList<EventShelfItem> events)
    {
        var continuities = context.Continuities.AsNoTracking().ToList();
        var memberships = context.ContinuityMemberships.AsNoTracking()
            .Select(m => new { m.ContinuityId, m.SeriesId, m.SortOrder, m.Series.Name })
            .ToList();
        var seriesIds = memberships.Select(m => m.SeriesId).Distinct().ToList();
        var years = context.Issues.AsNoTracking()
            .Where(i => seriesIds.Contains(i.SeriesId) && i.Year > 0)
            .Select(i => new { i.SeriesId, i.Year })
            .ToList()
            .GroupBy(i => i.SeriesId)
            .ToDictionary(g => g.Key, g => (Start: g.Min(x => x.Year), End: g.Max(x => x.Year)));

        var covers = context.Issues.AsNoTracking()
            .Where(i => seriesIds.Contains(i.SeriesId) && i.FilePath != null)
            .OrderBy(i => i.Year).ThenBy(i => i.Id)
            .Select(i => new { i.Id, i.SeriesId, i.FilePath, i.FileSize })
            .ToList()
            .GroupBy(i => i.SeriesId)
            .ToDictionary(g => g.Key, g => CoverFingerprint.Stem(g.First().Id, g.First().FilePath, g.First().FileSize));

        return continuities
            .OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(c =>
            {
                var runs = memberships.Where(m => m.ContinuityId == c.Id).OrderBy(m => m.SortOrder)
                    .Select(m => years.TryGetValue(m.SeriesId, out var y)
                        ? new ContinuityRun(m.SeriesId, m.Name ?? "Unknown", y.Start, y.End)
                        : new ContinuityRun(m.SeriesId, m.Name ?? "Unknown", null, null))
                    .Select(r => r with { CoverKey = covers.GetValueOrDefault(r.SeriesId) })
                    .ToList();
                var own = runs.Select(r => r.SeriesId).ToHashSet();
                var inside = events.Where(e => e.Nodes.Any(n => own.Contains(n.SeriesId)))
                    .OrderBy(e => e.Year ?? int.MaxValue).ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
                return new ContinuityShelfItem(c.Id, c.Name, c.Publisher, c.Designation, c.Description, runs, inside);
            })
            .ToList();
    }

    public static IReadOnlyList<StoryNode> LoadStory(PaperbunkrDbContext context, int storyEventId)
    {
        var source = EventMapLoader.Load(context, storyEventId);
        if (source is null)
        {
            return Array.Empty<StoryNode>();
        }

        var members = source.Rows.GroupBy(r => r.IssueId).Select(g => g.First()).ToList();
        var ghosts = new EventMissingLoader(context).Load(storyEventId, members).Ghosts;
        int nextId = 0;
        var rows = EventGhostPlacement.Inject(members, ghosts, ref nextId, new Dictionary<string, int>());
        var wantedIds = context.WantedIssues.AsNoTracking()
            .Select(w => new { w.Provider, w.ExternalIssueId })
            .ToList()
            .Select(w => (w.Provider, w.ExternalIssueId))
            .ToHashSet();
        bool Wanted(EventGhost? ghost) => ghost is not null && int.TryParse(ghost.ProviderIssueId, out int id)
            && wantedIds.Contains((ghost.Provider == EventArcSnapshots.Metron ? ComicProvider.Metron : ComicProvider.ComicVine, id));
        return rows.Select(row => StoryNode.From(row) with { IsWanted = Wanted(row.Ghost) }).ToList();
    }
}
