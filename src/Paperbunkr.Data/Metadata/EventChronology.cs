using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record EventSpan(int EventId, string Name, int? Start, int? End, int? SortKey = null, int? Rank = null);

public static class EventChronology
{
    public static (int Earlier, int Later)? Direction(int sourceEventId, int targetEventId, RelationType type) => type switch
    {
        RelationType.Prequel => (sourceEventId, targetEventId),
        RelationType.Sequel => (targetEventId, sourceEventId),
        RelationType.Continuation => (targetEventId, sourceEventId),
        _ => null,
    };

    public static bool IsDirectional(RelationType type) => type is RelationType.Prequel or RelationType.Sequel or RelationType.Continuation;

    public static int? DateKey(int? year, int? month) => year is int y ? (y * 100) + (month is >= 1 and <= 12 ? month.Value : 0) : null;

    public static int? DateKey(DateTime? date) => date is DateTime d ? (d.Year * 100) + d.Month : null;

    public static IReadOnlyList<int> Order(IReadOnlyCollection<EventSpan> events, IEnumerable<(int Source, int Target, RelationType Type)> relations)
    {
        var byId = events.ToDictionary(e => e.EventId);
        var successors = byId.Keys.ToDictionary(id => id, _ => new HashSet<int>());
        var predecessors = byId.Keys.ToDictionary(id => id, _ => new HashSet<int>());
        foreach (var (source, target, type) in relations)
        {
            if (Direction(source, target, type) is not { } direction)
            {
                continue;
            }

            var (earlier, later) = direction;
            if (earlier == later || !byId.ContainsKey(earlier) || !byId.ContainsKey(later))
            {
                continue;
            }

            successors[earlier].Add(later);
            predecessors[later].Add(earlier);
        }

        var remaining = new HashSet<int>(byId.Keys);
        var order = new List<int>(byId.Count);
        IEnumerable<EventSpan> Sorted(IEnumerable<int> ids) => ids.Select(id => byId[id])
            .OrderBy(e => e.SortKey ?? e.Start ?? e.End ?? int.MaxValue)
            .ThenBy(e => e.Rank ?? int.MaxValue)
            .ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(e => e.EventId);

        while (remaining.Count > 0)
        {
            var next = Sorted(remaining.Where(id => predecessors[id].Count == 0)).FirstOrDefault()
                       ?? Sorted(remaining).First();
            remaining.Remove(next.EventId);
            order.Add(next.EventId);
            foreach (int later in successors[next.EventId])
            {
                predecessors[later].Remove(next.EventId);
            }

            foreach (int id in remaining)
            {
                predecessors[id].Remove(next.EventId);
            }
        }

        return order;
    }

    public static IReadOnlyList<IReadOnlyList<int>> FindCycles(IEnumerable<int> eventIds, IEnumerable<(int Source, int Target, RelationType Type)> relations)
    {
        var ids = eventIds.ToHashSet();
        var successors = ids.ToDictionary(id => id, _ => new HashSet<int>());
        foreach (var (source, target, type) in relations)
        {
            if (Direction(source, target, type) is { } d && d.Earlier != d.Later && ids.Contains(d.Earlier) && ids.Contains(d.Later))
            {
                successors[d.Earlier].Add(d.Later);
            }
        }

        var index = new Dictionary<int, int>();
        var low = new Dictionary<int, int>();
        var onStack = new HashSet<int>();
        var stack = new Stack<int>();
        var cycles = new List<IReadOnlyList<int>>();
        int next = 0;

        foreach (int root in ids.OrderBy(id => id))
        {
            if (index.ContainsKey(root))
            {
                continue;
            }

            var work = new Stack<(int Node, IEnumerator<int> Edges)>();
            index[root] = low[root] = next++;
            stack.Push(root);
            onStack.Add(root);
            work.Push((root, successors[root].OrderBy(id => id).GetEnumerator()));

            while (work.Count > 0)
            {
                var (node, edges) = work.Peek();
                if (edges.MoveNext())
                {
                    int to = edges.Current;
                    if (!index.ContainsKey(to))
                    {
                        index[to] = low[to] = next++;
                        stack.Push(to);
                        onStack.Add(to);
                        work.Push((to, successors[to].OrderBy(id => id).GetEnumerator()));
                    }
                    else if (onStack.Contains(to))
                    {
                        low[node] = Math.Min(low[node], index[to]);
                    }

                    continue;
                }

                work.Pop();
                if (work.Count > 0)
                {
                    int parent = work.Peek().Node;
                    low[parent] = Math.Min(low[parent], low[node]);
                }

                if (low[node] == index[node])
                {
                    var component = new List<int>();
                    int member;
                    do
                    {
                        member = stack.Pop();
                        onStack.Remove(member);
                        component.Add(member);
                    }
                    while (member != node);

                    if (component.Count > 1)
                    {
                        component.Sort();
                        cycles.Add(component);
                    }
                }
            }
        }

        return cycles.OrderBy(c => c[0]).ToList();
    }

    public static int? IssueDateKey(int? year, int? month, int? gcdIssueId, IReadOnlyDictionary<int, int>? gcdDates) =>
        gcdIssueId is int g && gcdDates is not null && gcdDates.TryGetValue(g, out int date) ? date : DateKey(year, month);

    public static Dictionary<int, EventSpan> LoadSpans(PaperbunkrDbContext context, IReadOnlyCollection<int>? eventIds = null, Gcd.GcdDataStore? gcd = null)
    {
        var ranked = context.EventOrderEvidence.AsNoTracking()
            .Where(e => e.Provider == EventOrderProvider.Cbro && e.Rank != null && e.ListKey != null)
            .Select(e => new { e.StoryEventId, e.ListKey, e.Rank })
            .ToList();
        if (ranked.Count == 0)
        {
            return LoadOwnSpans(context, eventIds, gcd);
        }

        var wanted = eventIds?.Concat(ranked.Select(r => r.StoryEventId)).Distinct().ToList();
        var fitted = ApplyReadingOrder(LoadOwnSpans(context, wanted, gcd), ranked.Select(r => (r.ListKey!, r.StoryEventId, r.Rank!.Value)));
        if (eventIds is null)
        {
            return fitted;
        }

        var only = eventIds.ToHashSet();
        return fitted.Where(kv => only.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);
    }

    public static Dictionary<int, EventSpan> ApplyReadingOrder(IReadOnlyDictionary<int, EventSpan> spans, IEnumerable<(string ListKey, int EventId, int Rank)> ranks)
    {
        var result = new Dictionary<int, EventSpan>(spans);
        foreach (var list in ranks.Where(r => spans.ContainsKey(r.EventId)).GroupBy(r => r.ListKey))
        {
            var ordered = list.OrderBy(r => r.Rank).ThenBy(r => r.EventId).ToList();
            var blocks = new List<(List<int> Values, List<int> Items)>();
            for (int i = 0; i < ordered.Count; i++)
            {
                var span = spans[ordered[i].EventId];
                if ((span.Start ?? span.End) is not int own)
                {
                    continue;
                }

                blocks.Add((new List<int> { own }, new List<int> { i }));
                while (blocks.Count >= 2 && Median(blocks[^2].Values) > Median(blocks[^1].Values))
                {
                    var last = blocks[^1];
                    blocks.RemoveAt(blocks.Count - 1);
                    blocks[^1].Values.AddRange(last.Values);
                    blocks[^1].Items.AddRange(last.Items);
                }
            }

            var keys = new int?[ordered.Count];
            foreach (var (values, items) in blocks)
            {
                int median = Median(values);
                foreach (int item in items)
                {
                    keys[item] = median;
                }
            }

            int? previous = null;
            for (int i = 0; i < ordered.Count; i++)
            {
                keys[i] ??= previous;
                previous = keys[i];
                var span = spans[ordered[i].EventId];
                result[span.EventId] = span with { SortKey = keys[i], Rank = ordered[i].Rank };
            }
        }

        return result;
    }

    private static int Median(List<int> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        return sorted[(sorted.Count - 1) / 2];
    }

    private static Dictionary<int, EventSpan> LoadOwnSpans(PaperbunkrDbContext context, IReadOnlyCollection<int>? eventIds, Gcd.GcdDataStore? gcd)
    {
        var events = context.StoryEvents.AsNoTracking()
            .Where(e => eventIds == null || eventIds.Contains(e.Id))
            .Select(e => new
            {
                e.Id,
                e.Name,
                e.StartDate,
                e.EndDate,
                Endpoints = e.DateEndpoints,
                Dates = e.Members.Where(m => m.Issue!.Year != null || m.Issue.GcdIssueId != null)
                    .Select(m => new { m.Issue!.Year, m.Issue.Month, m.Issue.GcdIssueId }).ToList(),
            })
            .ToList();
        var gcdDates = gcd?.DateKeysFor(events.SelectMany(e => e.Dates).Select(d => d.GcdIssueId).OfType<int>());

        return events.ToDictionary(e => e.Id, e =>
        {
            var keys = e.Dates.Select(d => IssueDateKey(d.Year, d.Month, d.GcdIssueId, gcdDates)).OfType<int>().ToList();
            int? start = e.Endpoints.FirstOrDefault(d => !d.IsEnd) is { } first ? first.Year * 100 + (first.Month ?? 0) : DateKey(e.StartDate) ?? (keys.Count > 0 ? keys.Min() : null);
            int? end = e.Endpoints.FirstOrDefault(d => d.IsEnd) is { } last ? last.Year * 100 + (last.Month ?? 0) : DateKey(e.EndDate) ?? (keys.Count > 0 ? keys.Max() : null);
            return new EventSpan(e.Id, e.Name, start, end);
        });
    }

    public static List<(int Source, int Target, RelationType Type)> LoadRelations(PaperbunkrDbContext context, IReadOnlyCollection<int> eventIds) =>
        context.EventRelations.AsNoTracking()
            .Where(r => eventIds.Contains(r.SourceEventId) && eventIds.Contains(r.TargetEventId))
            .Select(r => new { r.SourceEventId, r.TargetEventId, r.RelationType })
            .AsEnumerable()
            .Select(r => (r.SourceEventId, r.TargetEventId, r.RelationType))
            .ToList();
}
