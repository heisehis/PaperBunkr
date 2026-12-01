using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services.Reader;

public sealed record ReadingOrderStep(Issue From, Issue To, int ToPosition, int Total, string SourceLabel);

public sealed record ReadingContext(ReadingContextKind Kind, string Label, int Position, int Total, int? PrevIssueId, int? NextIssueId);

public enum ReadingContextKind
{
    ReadingList,
    StoryEvent,
    Queue,
}

public sealed record ReadingQueue(IReadOnlyList<int> IssueIds, string Label);

public static class ReadingOrderResolver
{
    public static ReadingOrderStep? ResolveNeighbour(PaperbunkrDbContext context, int issueId, int? seriesId, int? readingListId, bool forward, int? storyEventId = null, ReadingQueue? queue = null)
    {
        int step = forward ? 1 : -1;

        if (queue is not null)
        {
            var ids = queue.IssueIds;
            int queueIndex = IndexOf(ids, issueId);
            if (queueIndex < 0)
            {
                return null;
            }

            var issues = context.Issues
                .Where(i => ids.Contains(i.Id))
                .Include(i => i.Series)
                .Include(i => i.MetadataProposals)
                .ToDictionary(i => i.Id);
            if (!issues.TryGetValue(issueId, out var from))
            {
                return null;
            }

            for (int i = queueIndex + step; i >= 0 && i < ids.Count; i += step)
            {
                if (issues.TryGetValue(ids[i], out var candidate) && candidate is { FileIsMissing: false, Series: not null })
                {
                    return new ReadingOrderStep(from, candidate, i + 1, ids.Count, queue.Label);
                }
            }

            return null;
        }

        if (readingListId is null && storyEventId is int eventId)
        {
            var members = context.EventMemberships
                .Where(m => m.StoryEventId == eventId)
                .Include(m => m.Issue).ThenInclude(i => i!.Series)
                .Include(m => m.Issue).ThenInclude(i => i!.MetadataProposals)
                .OrderBy(m => m.Position).ThenBy(m => m.Id)
                .ToList();
            int eventIndex = members.FindIndex(m => m.IssueId == issueId);
            if (eventIndex < 0)
            {
                return null;
            }

            for (int i = eventIndex + step; i >= 0 && i < members.Count; i += step)
            {
                if (members[i].Issue is { FileIsMissing: false, Series: not null } candidate)
                {
                    string name = context.StoryEvents.Where(e => e.Id == eventId).Select(e => e.Name).FirstOrDefault() ?? "Event";
                    return new ReadingOrderStep(members[eventIndex].Issue!, candidate, i + 1, members.Count, $"Event: {name}");
                }
            }

            return null;
        }

        if (readingListId is int listId)
        {
            var items = context.ReadingListItems
                .Where(i => i.ReadingListId == listId)
                .Include(i => i.Issue).ThenInclude(i => i!.Series)
                .Include(i => i.Issue).ThenInclude(i => i!.MetadataProposals)
                .OrderBy(i => i.SortOrder)
                .ToList();
            int listIndex = items.FindIndex(i => i.IssueId == issueId);
            if (listIndex < 0)
            {
                return null;
            }

            for (int i = listIndex + step; i >= 0 && i < items.Count; i += step)
            {
                if (items[i].Issue is { FileIsMissing: false, Series: not null } candidate)
                {
                    string name = context.ReadingLists.Where(l => l.Id == listId).Select(l => l.Name).FirstOrDefault() ?? "Reading list";
                    return new ReadingOrderStep(items[listIndex].Issue!, candidate, i + 1, items.Count, $"Reading list: {name}");
                }
            }

            return null;
        }

        if (seriesId is not int sid)
        {
            return null;
        }

        var series = context.Series.Include(s => s.Issues).ThenInclude(i => i.MetadataProposals).FirstOrDefault(s => s.Id == sid);
        var ordered = series?.Issues.OrderByNumber().ToList();
        int seriesIndex = ordered?.FindIndex(i => i.Id == issueId) ?? -1;
        if (series is null || ordered is null || seriesIndex < 0)
        {
            return null;
        }

        int adjacent = seriesIndex + step;
        if (adjacent < 0 || adjacent >= ordered.Count)
        {
            return null;
        }

        var to = ordered[adjacent];
        to.Series ??= series;
        return new ReadingOrderStep(ordered[seriesIndex], to, adjacent + 1, ordered.Count, $"Series: {series.Name}");
    }

    public static ReadingContext? ResolveContext(PaperbunkrDbContext context, int issueId, int? readingListId, int? storyEventId = null, ReadingQueue? queue = null)
    {
        if (queue is not null)
        {
            var ids = queue.IssueIds;
            var issues = context.Issues.Where(i => ids.Contains(i.Id)).ToDictionary(i => i.Id);
            return Build(ReadingContextKind.Queue, queue.Label, ids.Select(id => (id, issues.GetValueOrDefault(id))).ToList(), issueId);
        }

        if (readingListId is int listId)
        {
            var items = context.ReadingListItems
                .Where(i => i.ReadingListId == listId)
                .Include(i => i.Issue)
                .OrderBy(i => i.SortOrder)
                .ToList();
            string? name = context.ReadingLists.Where(l => l.Id == listId).Select(l => l.Name).FirstOrDefault();
            return Build(ReadingContextKind.ReadingList, name ?? "Reading list", items.Select(i => (i.IssueId, i.Issue)).ToList(), issueId);
        }

        var membership = context.EventMemberships
            .Where(m => m.IssueId == issueId && (storyEventId == null || m.StoryEventId == storyEventId))
            .OrderBy(m => m.StoryEventId)
            .FirstOrDefault();
        if (membership is null)
        {
            return null;
        }

        var members = context.EventMemberships
            .Where(m => m.StoryEventId == membership.StoryEventId)
            .Include(m => m.Issue)
            .OrderBy(m => m.Position).ThenBy(m => m.Id)
            .ToList();
        string eventName = context.StoryEvents.Where(e => e.Id == membership.StoryEventId).Select(e => e.Name).FirstOrDefault() ?? "Event";
        return Build(ReadingContextKind.StoryEvent, eventName, members.Select(m => (m.IssueId, m.Issue)).ToList(), issueId);
    }

    private static ReadingContext? Build(ReadingContextKind kind, string label, List<(int IssueId, Issue? Issue)> ordered, int issueId)
    {
        int index = ordered.FindIndex(m => m.IssueId == issueId);
        if (index < 0)
        {
            return null;
        }

        return new ReadingContext(kind, label, index + 1, ordered.Count, Adjacent(ordered, index, -1), Adjacent(ordered, index, 1));
    }

    private static int IndexOf(IReadOnlyList<int> ids, int issueId)
    {
        for (int i = 0; i < ids.Count; i++)
        {
            if (ids[i] == issueId)
            {
                return i;
            }
        }

        return -1;
    }

    private static int? Adjacent(List<(int IssueId, Issue? Issue)> ordered, int from, int step)
    {
        for (int i = from + step; i >= 0 && i < ordered.Count; i += step)
        {
            if (ordered[i].Issue is { FileIsMissing: false })
            {
                return ordered[i].IssueId;
            }
        }

        return null;
    }
}
