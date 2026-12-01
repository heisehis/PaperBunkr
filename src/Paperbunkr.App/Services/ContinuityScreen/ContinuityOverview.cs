using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Paperbunkr.App.Services.EventMap;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Gcd;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Services.ContinuityScreen;

public sealed record OverviewPlaceholder(int GcdSeriesId, string Name, int? YearBegan, int OwnedSeriesId, bool OwnedIsOlder);

public sealed record OverviewConnection(int SourceEventId, int TargetEventId, RelationType Type, string Headline, string Reason);

public sealed record ContinuityOverviewInput(
    ContinuityMapData Map,
    IReadOnlyList<(int Newer, int Older)> Continuations,
    IReadOnlyList<OverviewPlaceholder> Placeholders,
    IReadOnlyList<OverviewConnection> Connections,
    bool HasGcdMatch,
    IReadOnlyList<OverviewEntity>? KeyCharacters = null,
    IReadOnlyList<OverviewEntity>? KeyTeams = null);

public sealed record OverviewEntity(ComicMetadataEntityKind Kind, int Id, string Name, int Count, string? ImagePath, string? CoverKey)
{
    public string Initials => EntityImageResolver.Initials(Name);
    public bool HasImage => ImagePath is not null;
    public bool HasCover => CoverKey is not null;
    public bool ShowInitials => !HasImage && !HasCover;
    public string CountLabel => Paperbunkr.App.ViewModels.EntityPages.EntityPageText.Count(Count, "appearance", "appearances");

    public Paperbunkr.App.ViewModels.EntityPages.EntityTileItem Tile => new(Kind, Id, Name, CountLabel, ImagePath, CoverKey, Initials);
}

public sealed record OverviewRunItem(int? SeriesId, string Name, string Years, bool IsPlaceholder, string? Url, bool ArrowBefore);

public sealed record OverviewRun(string Label, IReadOnlyList<OverviewRunItem> Items);

public sealed record OverviewSeriesStats(int SeriesId, int? Start, int? End, int IssueCount, int ReadCount)
{
    public string Years => ContinuityOverviewBuilder.YearsLabel(Start, End);
}

public sealed record OverviewEventRow(int EventId, string Name, string Years, int IssueCount, int ReadCount, string? LinkBelow,
    string? Description = null, string? CoverImageUrl = null, StoryEventCoverSource CoverSource = StoryEventCoverSource.None,
    IReadOnlyList<ContinuityEventTagData>? Tags = null, IReadOnlyList<ContinuityRelatedEventData>? RelatedEvents = null, bool IsExpanded = false)
{
    public string CountLabel => $"{ContinuityOverviewBuilder.Plural(IssueCount, "issue", "issues")} · {ReadCount.ToString("N0", CultureInfo.CurrentCulture)} read";

    public double ReadFraction => IssueCount <= 0 ? 0 : (double)ReadCount / IssueCount;

    public bool HasLink => LinkBelow is not null;
    public bool HasDetails => !string.IsNullOrWhiteSpace(Description) || (Tags?.Count ?? 0) > 0 || (RelatedEvents?.Count ?? 0) > 0 || CoverImageUrl is not null;
    public string DetailsToggleLabel => IsExpanded ? "Hide event details" : "Show event details";
    public string? CoverPath { get; init; }
    public bool HasTags => Tags?.Count > 0;
    public bool HasRelatedEvents => RelatedEvents?.Count > 0;
    public bool ShowRemoteCover => CoverPath is null && CoverSource != StoryEventCoverSource.Manual && !string.IsNullOrWhiteSpace(CoverImageUrl);
}

public enum AttentionKind
{
    Duplicates,
    Connections,
    OutsideSeries,
    RoleSuggestions,
    IssueSuggestions,
    Duplicate,
}

public sealed record AttentionItem(AttentionKind Kind, string Text, int Count);

public sealed record OutsideSeriesInfo(int SeriesId, string Name, int IssueCount);

public sealed record ContinueTarget(int IssueId, string Label, int? EventId);

public sealed record ContinuityOverview(
    string StatsLine,
    bool ShowGcdChip,
    IReadOnlyList<OverviewRun> Runs,
    IReadOnlyList<int> Standalone,
    IReadOnlyDictionary<int, OverviewSeriesStats> SeriesStats,
    IReadOnlyList<OverviewEventRow> Events,
    IReadOnlyList<AttentionItem> Attention,
    IReadOnlyList<OutsideSeriesInfo> OutsideSeries,
    IReadOnlyList<OverviewConnection> Connections,
    ContinueTarget? Continue,
    IReadOnlyList<string> CollageKeys,
    IReadOnlyList<OverviewEntity>? KeyCharacters = null,
    IReadOnlyList<OverviewEntity>? KeyTeams = null);

public static class ContinuityOverviewBuilder
{
    public const int CollageSize = 8;

    private static readonly Regex YearSuffix = new(@"\s*\((?:19|20)\d{2}\)\s*$", RegexOptions.Compiled);

    public static ContinuityOverview Build(ContinuityOverviewInput input)
    {
        var map = input.Map;
        var memberIds = map.MemberLanes.Select(l => l.SeriesId).ToHashSet();
        var names = map.MemberLanes.ToDictionary(l => l.SeriesId, l => l.Name);

        var memberRows = map.LooseIssues
            .Concat(map.Events.SelectMany(e => e.Members))
            .Where(r => memberIds.Contains(r.SeriesId))
            .GroupBy(r => r.IssueId)
            .Select(g => g.First())
            .ToList();

        var stats = map.MemberLanes.ToDictionary(l => l.SeriesId, l =>
        {
            var rows = memberRows.Where(r => r.SeriesId == l.SeriesId).ToList();
            var years = rows.Select(YearOf).OfType<int>().ToList();
            return new OverviewSeriesStats(l.SeriesId, years.Count > 0 ? years.Min() : null, years.Count > 0 ? years.Max() : null,
                rows.Count, rows.Count(r => r.ReadState == EventMapReadState.Read));
        });

        var (runs, standalone) = BuildRuns(map.MemberLanes, names, stats, input.Continuations, input.Placeholders);
        var events = OrderEvents(map);
        var outside = map.Events.SelectMany(e => e.Members)
            .Where(r => !memberIds.Contains(r.SeriesId))
            .GroupBy(r => r.SeriesId)
            .Select(g => new OutsideSeriesInfo(g.Key, g.First().SeriesName, g.Select(r => r.IssueId).Distinct().Count()))
            .OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var attention = new List<AttentionItem>();
        if (map.PendingDuplicatePairs > 0)
        {
            attention.Add(new AttentionItem(AttentionKind.Duplicates,
                Plural(map.PendingDuplicatePairs, "possible duplicate event", "possible duplicate events"), map.PendingDuplicatePairs));
        }

        if (input.Connections.Count > 0)
        {
            attention.Add(new AttentionItem(AttentionKind.Connections,
                Plural(input.Connections.Count, "event connection to review", "event connections to review"), input.Connections.Count));
        }

        if (outside.Count > 0)
        {
            attention.Add(new AttentionItem(AttentionKind.OutsideSeries,
                outside.Count == 1 ? "1 series from its events isn't in this continuity"
                    : $"{outside.Count} series from its events aren't in this continuity", outside.Count));
        }

        var allYears = memberRows.Select(YearOf).OfType<int>().ToList();
        int read = memberRows.Count(r => r.ReadState == EventMapReadState.Read);
        var parts = new List<string>();
        if (allYears.Count > 0)
        {
            parts.Add(YearsLabel(allYears.Min(), allYears.Max()));
        }

        parts.Add(Plural(map.MemberLanes.Count, "series", "series"));
        parts.Add(Plural(memberRows.Count, "issue", "issues"));
        if (map.Events.Count > 0)
        {
            parts.Add(Plural(map.Events.Count, "event", "events"));
        }

        if (memberRows.Count > 0)
        {
            parts.Add($"{Percent(read, memberRows.Count)}% read");
        }

        var collage = map.MemberLanes
            .Select(l => memberRows.Where(r => r.SeriesId == l.SeriesId && r.CoverKey is not null)
                .OrderBy(r => ContinuityMapBuilder.SortKey(r) ?? int.MaxValue).Select(r => r.CoverKey!).FirstOrDefault())
            .OfType<string>()
            .Take(CollageSize)
            .ToList();

        return new ContinuityOverview(string.Join(" · ", parts), input.HasGcdMatch, runs, standalone, stats, events, attention, outside,
            input.Connections, ContinueFor(map), collage, input.KeyCharacters, input.KeyTeams);
    }

    public static ContinueTarget? ContinueFor(ContinuityMapData map)
    {
        var rows = ContinuityMapBuilder.Build(map, ContinuityMapOptions.Default).Rows;
        var next = rows.FirstOrDefault(r => r.ReadState != EventMapReadState.Read && !r.FileIsMissing);
        return next is null ? null : new ContinueTarget(next.IssueId, IssueLabel(next.SeriesName, next.Number), next.OwnerEventId);
    }

    internal static string IssueLabel(string seriesName, string number) =>
        string.IsNullOrWhiteSpace(number) ? seriesName : $"{seriesName} #{number}";

    public static string YearsLabel(int? start, int? end) => (start, end) switch
    {
        (int s, int e) when s != e => $"{s.ToString(CultureInfo.InvariantCulture)}–{e.ToString(CultureInfo.InvariantCulture)}",
        (int s, _) => s.ToString(CultureInfo.InvariantCulture),
        (null, int e) => e.ToString(CultureInfo.InvariantCulture),
        _ => string.Empty,
    };

    internal static string Plural(int count, string one, string many) =>
        $"{count.ToString("N0", CultureInfo.CurrentCulture)} {(count == 1 ? one : many)}";

    internal static int Percent(int part, int whole) => whole <= 0 ? 0 : (int)Math.Round(100.0 * part / whole, MidpointRounding.AwayFromZero);

    private static int? YearOf(EventMapRow row) => ContinuityMapBuilder.SortKey(row) is int key ? key / 100 : null;

    internal static (List<OverviewRun> Runs, List<int> Standalone) BuildRuns(
        IReadOnlyList<ContinuityLane> members,
        IReadOnlyDictionary<int, string> names,
        IReadOnlyDictionary<int, OverviewSeriesStats> stats,
        IReadOnlyList<(int Newer, int Older)> continuations,
        IReadOnlyList<OverviewPlaceholder> placeholders)
    {
        var memberIds = members.Select(m => m.SeriesId).ToHashSet();
        var edges = new HashSet<(int Older, int Newer)>();
        foreach (var (newer, older) in continuations)
        {
            if (newer != older && memberIds.Contains(newer) && memberIds.Contains(older))
            {
                edges.Add((older, newer));
            }
        }

        var placeholderById = new Dictionary<int, OverviewPlaceholder>();
        foreach (var p in placeholders.Where(p => memberIds.Contains(p.OwnedSeriesId)))
        {
            int node = -p.GcdSeriesId;
            placeholderById.TryAdd(node, p);
            edges.Add(p.OwnedIsOlder ? (p.OwnedSeriesId, node) : (node, p.OwnedSeriesId));
        }

        var nodes = memberIds.Concat(placeholderById.Keys).ToHashSet();
        var parent = nodes.ToDictionary(n => n, n => n);
        int Find(int n) => parent[n] == n ? n : parent[n] = Find(parent[n]);
        foreach (var (older, newer) in edges)
        {
            parent[Find(older)] = Find(newer);
        }

        int? StartOf(int node) => node > 0 ? stats.GetValueOrDefault(node)?.Start : placeholderById[node].YearBegan;
        int? EndOf(int node) => node > 0 ? stats.GetValueOrDefault(node)?.End : placeholderById[node].YearBegan;
        string NameOf(int node) => node > 0 ? names.GetValueOrDefault(node, "Series") : placeholderById[node].Name;
        (int, string) Rank(int node) => (StartOf(node) ?? int.MaxValue, NameOf(node));

        var runs = new List<(int Start, OverviewRun Run)>();
        var inRun = new HashSet<int>();
        foreach (var group in nodes.GroupBy(Find).Where(g => g.Count() >= 2 && g.Any(n => n > 0)))
        {
            var groupNodes = group.ToHashSet();
            var groupEdges = edges.Where(e => groupNodes.Contains(e.Older) && groupNodes.Contains(e.Newer)).ToList();
            var ordered = TopologicalByYear(groupNodes, groupEdges, Rank);

            var items = ordered.Select((node, i) => node > 0
                    ? new OverviewRunItem(node, NameOf(node), stats.GetValueOrDefault(node)?.Years ?? string.Empty, false, null, i > 0)
                    : new OverviewRunItem(null, placeholderById[node].YearBegan is int y ? $"{placeholderById[node].Name} ({y})" : placeholderById[node].Name,
                        placeholderById[node].YearBegan?.ToString(CultureInfo.InvariantCulture) ?? string.Empty, true,
                        GcdLinks.Series(placeholderById[node].GcdSeriesId), i > 0))
                .ToList();

            var starts = ordered.Select(StartOf).OfType<int>().ToList();
            var ends = ordered.Select(EndOf).OfType<int>().ToList();
            int firstOwned = ordered.First(n => n > 0);
            string label = string.Join(" · ", new[]
            {
                YearSuffix.Replace(NameOf(firstOwned), string.Empty),
                YearsLabel(starts.Count > 0 ? starts.Min() : null, ends.Count > 0 ? ends.Max() : null),
                Plural(items.Count, "series", "series"),
            }.Where(s => s.Length > 0));

            runs.Add((starts.Count > 0 ? starts.Min() : int.MaxValue, new OverviewRun(label, items)));
            inRun.UnionWith(groupNodes);
        }

        var standalone = members.Select(m => m.SeriesId).Where(id => !inRun.Contains(id))
            .OrderBy(id => stats.GetValueOrDefault(id)?.Start ?? int.MaxValue)
            .ThenBy(id => names.GetValueOrDefault(id, string.Empty), StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return (runs.OrderBy(r => r.Start).ThenBy(r => r.Run.Label, StringComparer.CurrentCultureIgnoreCase).Select(r => r.Run).ToList(), standalone);
    }

    private static List<int> TopologicalByYear(IReadOnlySet<int> nodes, IReadOnlyList<(int Older, int Newer)> edges, Func<int, (int, string)> rank)
    {
        var comparer = Comparer<(int, string)>.Create((a, b) =>
        {
            int c = a.Item1.CompareTo(b.Item1);
            return c != 0 ? c : StringComparer.CurrentCultureIgnoreCase.Compare(a.Item2, b.Item2);
        });
        var incoming = nodes.ToDictionary(n => n, n => edges.Count(e => e.Newer == n));
        var result = new List<int>();
        var remaining = nodes.ToHashSet();
        while (remaining.Count > 0)
        {
            var ready = remaining.Where(n => incoming[n] == 0).ToList();
            int next = (ready.Count > 0 ? ready : remaining.ToList()).OrderBy(rank, comparer).ThenBy(n => n).First();
            remaining.Remove(next);
            result.Add(next);
            foreach (var edge in edges.Where(e => e.Older == next && remaining.Contains(e.Newer)))
            {
                incoming[edge.Newer]--;
            }
        }

        return result;
    }

    private static List<OverviewEventRow> OrderEvents(ContinuityMapData map)
    {
        var relations = map.Relations.Select(r => (r.SourceId, r.TargetId, r.Type)).ToList();
        var order = EventChronology.Order(map.Events.Select(e => e.Span).ToList(), relations);
        var byId = map.Events.ToDictionary(e => e.Id);
        var rows = new List<OverviewEventRow>();
        for (int i = 0; i < order.Count; i++)
        {
            var e = byId[order[i]];
            string? link = null;
            if (i + 1 < order.Count)
            {
                int next = order[i + 1];
                foreach (var r in map.Relations)
                {
                    if (EventChronology.Direction(r.SourceId, r.TargetId, r.Type) is { } d && d.Earlier == e.Id && d.Later == next)
                    {
                        link = r.Type == RelationType.Continuation ? "↓ continued by" : "↓ prequel of";
                        break;
                    }
                }
            }

            var issues = e.Members.Select(m => m.IssueId).Distinct().Count();
            var read = e.Members.Where(m => m.ReadState == EventMapReadState.Read).Select(m => m.IssueId).Distinct().Count();
            var related = map.Relations.Where(r => r.SourceId == e.Id || r.TargetId == e.Id)
                .Select(r =>
                {
                    bool source = r.SourceId == e.Id;
                    int otherId = source ? r.TargetId : r.SourceId;
                    if (!byId.TryGetValue(otherId, out var other)) return null;
                    RelationType type = source ? r.Type : RelationTypeCatalog.All.GetValueOrDefault(r.Type)?.InverseType ?? r.Type;
                    return new ContinuityRelatedEventData(otherId, other.Name, type.ToString());
                }).OfType<ContinuityRelatedEventData>().DistinctBy(r => (r.EventId, r.Relation)).ToList();
            rows.Add(new OverviewEventRow(e.Id, e.Name, YearsLabel(e.Start / 100, e.End / 100), issues, read, link,
                e.Description, e.CoverImageUrl, e.CoverSource, e.Tags, related));
        }

        return rows;
    }
}
