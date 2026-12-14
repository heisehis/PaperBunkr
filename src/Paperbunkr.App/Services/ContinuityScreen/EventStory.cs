using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.App.Services.EventMap;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Services.ContinuityScreen;

public sealed record StoryNode(
    int MembershipId,
    int IssueId,
    int SeriesId,
    string SeriesName,
    string Number,
    EventMembershipRole Role,
    bool IsRead,
    bool IsInProgress,
    bool IsFileMissing,
    string? CoverKey,
    int? Year,
    EventGhost? Ghost = null,
    bool IsWanted = false)
{
    public bool IsGhost => Ghost is not null;

    public bool IsOwned => !IsGhost;

    public bool IsMissing => Ghost is { Kind: EventGhostKind.Missing };

    public bool IsOwnedElsewhere => Ghost is { Kind: EventGhostKind.OwnedNotMember };

    public bool IsMain => Role is EventMembershipRole.Prologue or EventMembershipRole.Core or EventMembershipRole.Epilogue;

    public string Label => string.IsNullOrWhiteSpace(Number) || Number == "?" ? SeriesName : $"{SeriesName} #{Number}";

    public static StoryNode From(EventMapRow row) => new(
        row.MembershipId,
        row.IssueId,
        row.SeriesId,
        row.SeriesName,
        row.Number,
        row.Role,
        !row.IsGhost && row.ReadState == EventMapReadState.Read,
        !row.IsGhost && row.ReadState == EventMapReadState.InProgress,
        row.FileIsMissing,
        row.CoverKey,
        row.Year,
        row.Ghost);
}

public sealed record StoryLane(int SeriesId, string Name);

public sealed record StoryBeat(int Number, StoryNode Lead, IReadOnlyList<StoryNode> Others)
{
    public IEnumerable<StoryNode> All => new[] { Lead }.Concat(Others);
}

public sealed record StoryAct(string Name, IReadOnlyList<StoryNode> Nodes);

public static class EventStory
{
    public const double MinutesPerIssue = 13;

    public static IReadOnlyList<StoryLane> Lanes(IReadOnlyList<StoryNode> nodes)
    {
        var ranked = nodes
            .Select((node, index) => (node, index))
            .GroupBy(x => x.node.SeriesId)
            .Select(g => new
            {
                Lane = new StoryLane(g.Key, g.First().node.SeriesName),
                Weight = g.Sum(x => x.node.IsMain ? 100 : 1),
                First = g.Min(x => x.index),
            })
            .OrderByDescending(x => x.Weight)
            .ThenBy(x => x.First)
            .Select(x => x.Lane)
            .ToList();

        var lanes = new List<StoryLane>(ranked.Count);
        for (int i = 0; i < ranked.Count; i++)
        {
            if (i % 2 == 1)
            {
                lanes.Add(ranked[i]);
            }
            else
            {
                lanes.Insert(0, ranked[i]);
            }
        }

        return lanes;
    }

    public static int NextUp(IReadOnlyList<StoryNode> nodes)
    {
        for (int i = 0; i < nodes.Count; i++)
        {
            if (nodes[i] is { IsOwned: true, IsRead: false, IsFileMissing: false })
            {
                return i;
            }
        }

        return -1;
    }

    public static int ReadCount(IEnumerable<StoryNode> nodes) => nodes.Count(n => n.IsOwned && n.IsRead);

    public static int OwnedCount(IEnumerable<StoryNode> nodes) => nodes.Count(n => n.IsOwned);

    public static double HoursLeft(IReadOnlyList<StoryNode> nodes) =>
        Math.Round((OwnedCount(nodes) - ReadCount(nodes)) * MinutesPerIssue / 60, 1);

    public static IReadOnlyList<StoryBeat> Beats(IReadOnlyList<StoryNode> nodes)
    {
        var beats = new List<StoryBeat>();
        StoryNode? lead = null;
        var others = new List<StoryNode>();
        void Close()
        {
            if (lead is not null)
            {
                beats.Add(new StoryBeat(beats.Count + 1, lead, others.ToList()));
                others.Clear();
            }
        }

        foreach (var node in nodes)
        {
            if (lead is null || node.IsMain)
            {
                Close();
                lead = node;
            }
            else
            {
                others.Add(node);
            }
        }

        Close();
        return beats;
    }

    public static IReadOnlyList<StoryAct> Acts(IReadOnlyList<StoryNode> nodes)
    {
        int n = nodes.Count;
        var names = new[] { "Opening", "The middle", "Endgame" };
        return Enumerable.Range(0, 3)
            .Select(a => new StoryAct(names[a], nodes.Where((_, i) => i * 3 / Math.Max(1, n) == a).ToList()))
            .Where(a => a.Nodes.Count > 0)
            .ToList();
    }

    public static double[] LaneCentres(int lanes, double top, double bottom)
    {
        var y = new double[lanes];
        for (int i = 0; i < lanes; i++)
        {
            y[i] = lanes > 1 ? top + i * (bottom - top) / (lanes - 1) : (top + bottom) / 2;
        }

        return y;
    }

    public static (double X, double Y)[] Points(IReadOnlyList<StoryNode> nodes, IReadOnlyList<StoryLane> lanes,
        double left, double right, double top, double bottom)
    {
        var centres = LaneCentres(lanes.Count, top, bottom);
        var lane = lanes.Select((l, i) => (l.SeriesId, i)).ToDictionary(x => x.SeriesId, x => x.i);
        var points = new (double X, double Y)[nodes.Count];
        for (int i = 0; i < nodes.Count; i++)
        {
            double x = nodes.Count > 1 ? left + i * (right - left) / (nodes.Count - 1) : (left + right) / 2;
            points[i] = (x, centres[lane[nodes[i].SeriesId]]);
        }

        return points;
    }

    public static int Nearest(IReadOnlyList<(double X, double Y)> points, double x)
    {
        int best = 0;
        for (int i = 1; i < points.Count; i++)
        {
            if (Math.Abs(points[i].X - x) < Math.Abs(points[best].X - x))
            {
                best = i;
            }
        }

        return best;
    }
}
