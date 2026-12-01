using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services.EventMap;

public static class EventMapLayout
{
    public const int LaneColorCount = 6;

    public const int TrunkColor = -1;

    public const int MutedColor = -2;

    public static EventMapLayoutResult Compute(EventMapSource source, SpineChoice spine, EventMapFilter filter, EventMapDensity density, bool relayPacked = false,
        bool hideRead = false, int? keepReadIssueId = null, bool foldShortLanes = false, IReadOnlySet<int>? hiddenSeriesIds = null)
    {
        var metrics = EventMapDensityMetrics.For(density);
        var ordered = source.Rows.OrderBy(r => r.Position).ThenBy(r => r.MembershipId).ToList();
        int? spineId = spine.SeriesId;

        bool IsTrunkRow(EventMapRow r) =>
            spineId is int s && (r.SeriesId == s || r.Role is EventMembershipRole.Prologue or EventMembershipRole.Epilogue);

        IEnumerable<EventMapRow> kept = ordered;
        if (filter == EventMapFilter.HideOptional)
        {
            kept = kept.Where(r => r.Role != EventMembershipRole.Optional);
        }
        else if (filter == EventMapFilter.SpineOnly && spineId is not null)
        {
            kept = kept.Where(IsTrunkRow);
        }

        var rows = kept.Where(r => (!hideRead || r.ReadState != EventMapReadState.Read || r.IssueId == keepReadIssueId)
            && (hiddenSeriesIds is null || !hiddenSeriesIds.Contains(r.SeriesId))).ToList();
        bool spineMode = spineId is not null && rows.Any(IsTrunkRow);
        string spineName = spineId is int sid
            ? source.Rows.FirstOrDefault(r => r.SeriesId == sid)?.SeriesName ?? string.Empty
            : string.Empty;

        return spineMode
            ? ComputeSpine(rows, rows.Select(IsTrunkRow).ToArray(), spine, spineName, filter, density, metrics, foldShortLanes, source.SeriesRelations)
            : ComputeRelay(rows, spine, filter, density, metrics, relayPacked, foldShortLanes);
    }

    private static EventMapLayoutResult ComputeSpine(
        List<EventMapRow> rows, bool[] isTrunk, SpineChoice spine, string spineName,
        EventMapFilter filter, EventMapDensity density, EventMapDensityMetrics metrics, bool foldShortLanes, IReadOnlyList<MapSeriesRelation>? relations)
    {
        int spineId = spine.SeriesId!.Value;

        var firstIndex = new Dictionary<int, int>();
        for (int i = 0; i < rows.Count; i++)
        {
            firstIndex.TryAdd(rows[i].SeriesId, i);
        }

        var laneSeries = rows.Where((_, i) => !isTrunk[i]).Select(r => r.SeriesId).Distinct()
            .OrderBy(id => firstIndex[id]).ToList();
        var colors = laneSeries.Select((id, k) => (id, color: k % LaneColorCount)).ToDictionary(x => x.id, x => x.color);
        var seriesCounts = rows.GroupBy(r => r.SeriesId).ToDictionary(g => g.Key, g => g.Count());
        var folded = foldShortLanes && laneSeries.Count + 1 >= 8
            ? laneSeries.Where(id => seriesCounts[id] <= 2).ToHashSet() : new HashSet<int>();
        if (folded.Count < 3) folded.Clear();
        var visibleSeries = laneSeries.Where(id => !folded.Contains(id)).ToList();
        var laneTrack = new Dictionary<int, int>();
        for (int k = 0; k < visibleSeries.Count; k++)
        {
            laneTrack[visibleSeries[k]] = k + 1;
        }
        foreach (int id in folded) laneTrack[id] = visibleSeries.Count + 1;

        var cells = new List<EventMapCell>(rows.Count);
        var segments = new List<EventMapSegment> { new(0, null, 0) };
        var laneNext = new Dictionary<int, int>();
        int maxColumn = -1;
        int segmentStart = 0;
        int segment = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            int track;
            int column;
            if (isTrunk[i])
            {
                track = 0;
                column = maxColumn + 1;
                segment++;
                segmentStart = column + 1;
                segments.Add(new EventMapSegment(segment, i, segmentStart));
            }
            else
            {
                track = laneTrack[rows[i].SeriesId];
                column = Math.Max(segmentStart, laneNext.GetValueOrDefault(track));
                laneNext[track] = column + 1;
            }

            maxColumn = Math.Max(maxColumn, column);
            cells.Add(new EventMapCell(i, rows[i], track, column, segment, isTrunk[i],
                !isTrunk[i] && folded.Contains(rows[i].SeriesId) ? colors[rows[i].SeriesId] : null));
        }

        var tracks = new List<EventMapTrack> { new(0, spineId, spineName, IsTrunk: true, TrunkColor, cells.Count(c => c.IsTrunk), RelationLabel: "main") };
        for (int k = 0; k < visibleSeries.Count; k++)
        {
            int seriesId = visibleSeries[k];
            var laneCells = cells.Where(c => c.Track == k + 1).ToList();
            tracks.Add(new EventMapTrack(k + 1, seriesId, laneCells[0].Row.SeriesName, IsTrunk: false, colors[seriesId], laneCells.Count,
                RelationLabel: LaneRelationLabel(seriesId, relations, spineId)));
        }
        if (folded.Count > 0)
            tracks.Add(new EventMapTrack(visibleSeries.Count + 1, 0, $"Short tie-ins · {folded.Count} series", false, MutedColor,
                cells.Count(c => !c.IsTrunk && folded.Contains(c.Row.SeriesId)), IsFolded: true));

        var byTrack = GroupByTrack(cells, tracks.Count);
        var edges = new List<EventMapEdge>();

        foreach (var track in tracks)
        {
            var list = byTrack[track.Index];
            foreach (var seriesCells in list.GroupBy(i => track.IsTrunk ? spineId : cells[i].Row.SeriesId))
            {
                var sequence = seriesCells.ToList();
                for (int j = 1; j < sequence.Count; j++)
                    edges.Add(MakeEdge(EventMapEdgeKind.Sequence, cells[sequence[j - 1]], cells[sequence[j]],
                        cells[sequence[j - 1]].ColorIndexOverride ?? track.ColorIndex));
            }
        }

        foreach (var seg in segments.Where(s => s.TrunkCell is not null))
        {
            var trunk = cells[seg.TrunkCell!.Value];
            foreach (int seriesId in laneSeries)
            {
                int first = byTrack[laneTrack[seriesId]].FirstOrDefault(ci => cells[ci].Segment == seg.Index && cells[ci].Row.SeriesId == seriesId, -1);
                if (first >= 0)
                {
                    edges.Add(MakeEdge(EventMapEdgeKind.TieIn, trunk, cells[first], TrunkColor));
                }
            }
        }

        foreach (var promoted in cells.Where(c => c.IsTrunk && c.Row.SeriesId != spineId))
        {
            var next = cells.Skip(promoted.Index + 1).FirstOrDefault(c => !c.IsTrunk && c.Row.SeriesId == promoted.Row.SeriesId);
            if (next is not null)
            {
                edges.Add(MakeEdge(EventMapEdgeKind.Continuity, promoted, next, tracks[next.Track].ColorIndex));
            }
        }

        return new EventMapLayoutResult(true, spine, filter, density, metrics, cells, tracks, edges, segments, maxColumn + 1);
    }

    private static EventMapLayoutResult ComputeRelay(
        List<EventMapRow> rows, SpineChoice spine, EventMapFilter filter, EventMapDensity density, EventMapDensityMetrics metrics, bool packed, bool foldShortLanes)
    {
        var laneSeries = rows.Select(r => r.SeriesId).Distinct().ToList();
        var colors = laneSeries.Select((id, k) => (id, color: k % LaneColorCount)).ToDictionary(x => x.id, x => x.color);
        var seriesCounts = rows.GroupBy(r => r.SeriesId).ToDictionary(g => g.Key, g => g.Count());
        var folded = foldShortLanes && laneSeries.Count >= 8
            ? laneSeries.Where(id => seriesCounts[id] <= 2).ToHashSet() : new HashSet<int>();
        if (folded.Count < 3) folded.Clear();
        var visibleSeries = laneSeries.Where(id => !folded.Contains(id)).ToList();
        var laneTrack = visibleSeries.Select((id, k) => (id, k)).ToDictionary(x => x.id, x => x.k);
        foreach (int id in folded) laneTrack[id] = visibleSeries.Count;

        var columns = WaveColumns(rows.Select(r => laneTrack[r.SeriesId]), packed);
        var cells = rows.Select((row, i) => new EventMapCell(i, row, laneTrack[row.SeriesId], columns[i], 0, IsTrunk: false,
            ColorIndexOverride: folded.Contains(row.SeriesId) ? colors[row.SeriesId] : null)).ToList();
        var tracks = visibleSeries.Select((id, k) =>
        {
            var laneCells = cells.Where(c => c.Track == k).ToList();
            return new EventMapTrack(k, id, laneCells[0].Row.SeriesName, IsTrunk: false, colors[id], laneCells.Count);
        }).ToList();
        if (folded.Count > 0)
            tracks.Add(new EventMapTrack(visibleSeries.Count, 0, $"Short tie-ins · {folded.Count} series", false, MutedColor,
                cells.Count(c => folded.Contains(c.Row.SeriesId)), IsFolded: true));

        var edges = new List<EventMapEdge>();
        for (int i = 1; i < cells.Count; i++)
        {
            var from = cells[i - 1];
            var to = cells[i];
            edges.Add(MakeEdge(EventMapEdgeKind.Chain, from, to, from.Track == to.Track ? tracks[from.Track].ColorIndex : MutedColor));
        }

        return new EventMapLayoutResult(false, spine, filter, density, metrics, cells, tracks, edges,
            new List<EventMapSegment> { new(0, null, 0) }, cells.Count == 0 ? 0 : columns[^1] + 1,
            columnLabels: packed ? PositionLabels(cells, cells.Count == 0 ? 0 : columns[^1] + 1) : null);
    }

    private static int[] WaveColumns(IEnumerable<int> lanes, bool packed)
    {
        var used = new HashSet<int>();
        var columns = new List<int>();
        int column = 0;
        foreach (int lane in lanes)
        {
            if (columns.Count > 0 && (!packed || used.Contains(lane))) { column++; used.Clear(); }
            columns.Add(column);
            used.Add(lane);
        }
        return columns.ToArray();
    }

    private static string? LaneRelationLabel(int id, IReadOnlyList<MapSeriesRelation>? relations, int? spineId = null)
    {
        if (id < 0) return "none owned";
        if (relations is null) return null;
        var applicable = relations.Where(r => (r.Source == id || r.Target == id)
            && (spineId is null || r.Source == spineId || r.Target == spineId)).ToList();
        if (applicable.Any(r => r.Source == id && r.Type == RelationType.MainEventSeries && r.IsUser)) return "main";
        if (applicable.Any(r => r.Source == id && r.Type == RelationType.TieIn || r.Target == id && r.Type == RelationType.MainEventSeries)) return "tie-in";
        if (applicable.Any(r => r.Type == RelationType.SideStory)) return "side story";
        return null;
    }

    private static IReadOnlyList<string?> PositionLabels(IReadOnlyList<EventMapCell> cells, int count)
    {
        var labels = new string?[count];
        foreach (var group in cells.GroupBy(cell => cell.Column))
        {
            int first = group.First().Row.Position, last = group.Last().Row.Position;
            labels[group.Key] = first == last ? first.ToString(CultureInfo.CurrentCulture)
                : $"{first.ToString(CultureInfo.CurrentCulture)}–{last.ToString(CultureInfo.CurrentCulture)}";
        }
        return labels;
    }

    public static EventMapLayoutResult ComputeBlocks(ContinuityMapSource source, EventMapDensity density, bool relayPacked = false, bool foldShortLanes = false)
    {
        var metrics = EventMapDensityMetrics.For(density);
        var colors = source.Lanes.Select((l, k) => (l.SeriesId, color: k % LaneColorCount)).ToDictionary(x => x.SeriesId, x => x.color);
        var seriesCounts = source.Rows.GroupBy(r => r.SeriesId).ToDictionary(g => g.Key, g => g.Count());
        var folded = foldShortLanes && source.Lanes.Count >= 8
            ? source.Lanes.Where(l => seriesCounts.GetValueOrDefault(l.SeriesId) <= 2).Select(l => l.SeriesId).ToHashSet()
            : new HashSet<int>();
        if (folded.Count < 3) folded.Clear();
        var visibleLanes = source.Lanes.Where(l => !folded.Contains(l.SeriesId)).ToList();
        var laneTrack = visibleLanes.Select((l, k) => (l.SeriesId, k)).ToDictionary(x => x.SeriesId, x => x.k);
        foreach (int id in folded) laneTrack[id] = visibleLanes.Count;
        var columns = new int[source.Rows.Count];
        var columnLabels = new List<string?>();
        var blockColumns = new (int First, int Last)[source.Blocks.Count];
        foreach (var block in source.Blocks)
        {
            int first = columnLabels.Count;
            if (block.Kind is EventMapBlockKind.Event or EventMapBlockKind.Unplaced)
            {
                var wave = WaveColumns(source.Rows.Skip(block.FirstRow).Take(block.LastRow - block.FirstRow + 1)
                    .Select(row => laneTrack[row.SeriesId]), relayPacked);
                for (int r = block.FirstRow; r <= block.LastRow; r++)
                {
                    int local = r - block.FirstRow;
                    columns[r] = first + wave[local];
                    string position = (relayPacked ? source.Rows[r].Position : local + 1).ToString(CultureInfo.CurrentCulture);
                    if (columnLabels.Count <= columns[r]) columnLabels.Add(position);
                    else
                    {
                        string start = columnLabels[columns[r]]!.Split('–')[0];
                        columnLabels[columns[r]] = $"{start}–{position}";
                    }
                }
            }
            else
            {
                int r = block.FirstRow;
                while (r <= block.LastRow)
                {
                    int? date = ContinuityMapBuilder.SortKey(source.Rows[r]);
                    int runStart = columnLabels.Count;
                    var perLane = new Dictionary<int, int>();
                    for (; r <= block.LastRow && ContinuityMapBuilder.SortKey(source.Rows[r]) == date; r++)
                    {
                        int lane = laneTrack[source.Rows[r].SeriesId];
                        int n = perLane.GetValueOrDefault(lane);
                        perLane[lane] = n + 1;
                        columns[r] = runStart + n;
                    }

                    int width = perLane.Values.Max();
                    columnLabels.Add(DateLabel(date));
                    for (int k = 1; k < width; k++)
                    {
                        columnLabels.Add(null);
                    }
                }
            }

            blockColumns[block.Index] = (first, columnLabels.Count - 1);
        }

        var cells = source.Rows
            .Select((row, i) => new EventMapCell(i, row, laneTrack[row.SeriesId], columns[i], row.BlockIndex, IsTrunk: false,
                ColorIndexOverride: folded.Contains(row.SeriesId) ? colors[row.SeriesId] : null))
            .ToList();
        var tracks = visibleLanes.Select((l, k) => new EventMapTrack(
            k, l.SeriesId, l.Name, IsTrunk: false, colors[l.SeriesId], cells.Count(c => c.Track == k), l.Outside,
            RelationLabel: LaneRelationLabel(l.SeriesId, source.SeriesRelations))).ToList();
        if (folded.Count > 0)
            tracks.Add(new EventMapTrack(visibleLanes.Count, 0, $"Short tie-ins · {folded.Count} series", false, MutedColor,
                cells.Count(c => folded.Contains(c.Row.SeriesId)), IsFolded: true));

        var edges = new List<EventMapEdge>();
        foreach (var block in source.Blocks)
        {
            var inBlock = cells.Skip(block.FirstRow).Take(block.LastRow - block.FirstRow + 1).ToList();
            if (block.Kind is EventMapBlockKind.Event or EventMapBlockKind.Unplaced)
            {
                for (int i = 1; i < inBlock.Count; i++)
                {
                    var from = inBlock[i - 1];
                    var to = inBlock[i];
                    edges.Add(MakeEdge(EventMapEdgeKind.Chain, from, to, from.Track == to.Track ? tracks[from.Track].ColorIndex : MutedColor));
                }
            }
            else
            {
                foreach (var lane in inBlock.GroupBy(c => c.Row.SeriesId))
                {
                    var list = lane.ToList();
                    for (int i = 1; i < list.Count; i++)
                    {
                        edges.Add(MakeEdge(EventMapEdgeKind.Sequence, list[i - 1], list[i], list[i - 1].ColorIndexOverride ?? tracks[list[i - 1].Track].ColorIndex));
                    }
                }
            }
        }

        return new EventMapLayoutResult(false, SpineChoice.Relay, EventMapFilter.All, density, metrics, cells, tracks, edges,
            new List<EventMapSegment> { new(0, null, 0) }, columnLabels.Count, source.Blocks, blockColumns, columnLabels);
    }

    internal static string DateLabel(int? dateKey)
    {
        if (dateKey is not int key)
        {
            return "Undated";
        }

        int year = key / 100;
        int month = key % 100;
        return month is >= 1 and <= 12
            ? $"{CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName(month)} {year.ToString(CultureInfo.InvariantCulture)}"
            : year.ToString(CultureInfo.InvariantCulture);
    }

    private static EventMapEdge MakeEdge(EventMapEdgeKind kind, EventMapCell from, EventMapCell to, int color) =>
        new(kind, from.Index, to.Index, Math.Min(from.Column, to.Column), Math.Max(from.Column, to.Column), color);

    internal static List<int>[] GroupByTrack(IReadOnlyList<EventMapCell> cells, int trackCount)
    {
        var byTrack = new List<int>[trackCount];
        for (int t = 0; t < trackCount; t++)
        {
            byTrack[t] = new List<int>();
        }

        foreach (var cell in cells)
        {
            byTrack[cell.Track].Add(cell.Index);
        }

        return byTrack;
    }
}

public sealed class EventMapLayoutResult
{
    public const double EdgeCornerRadius = 7;

    private readonly List<int>[] _byTrack;
    private readonly List<int>[] _byColumn;
    private readonly IReadOnlyList<(int First, int Last)>? _blockColumns;
    private readonly IReadOnlyList<string?>? _columnLabels;

    internal EventMapLayoutResult(
        bool isSpineMode, SpineChoice spine, EventMapFilter filter, EventMapDensity density, EventMapDensityMetrics metrics,
        IReadOnlyList<EventMapCell> cells, IReadOnlyList<EventMapTrack> tracks, IReadOnlyList<EventMapEdge> edges,
        IReadOnlyList<EventMapSegment> segments, int columnCount, IReadOnlyList<EventMapBlock>? blocks = null,
        IReadOnlyList<(int First, int Last)>? blockColumns = null, IReadOnlyList<string?>? columnLabels = null)
    {
        Blocks = blocks ?? Array.Empty<EventMapBlock>();
        _blockColumns = blockColumns;
        _columnLabels = columnLabels;
        IsSpineMode = isSpineMode;
        Spine = spine;
        Filter = filter;
        Density = density;
        Metrics = metrics;
        Cells = cells;
        Tracks = tracks;
        Edges = edges;
        Segments = segments;
        ColumnCount = columnCount;

        _byTrack = EventMapLayout.GroupByTrack(cells, tracks.Count);
        _byColumn = new List<int>[columnCount];
        for (int c = 0; c < columnCount; c++)
        {
            _byColumn[c] = new List<int>();
        }

        foreach (var cell in cells)
        {
            _byColumn[cell.Column].Add(cell.Index);
        }
    }

    public static EventMapLayoutResult Empty { get; } = new(false, SpineChoice.Relay, EventMapFilter.All, EventMapDensity.Standard,
        EventMapDensityMetrics.Standard, Array.Empty<EventMapCell>(), Array.Empty<EventMapTrack>(), Array.Empty<EventMapEdge>(),
        new[] { new EventMapSegment(0, null, 0) }, 0);

    public bool IsSpineMode { get; }

    public IReadOnlyList<EventMapBlock> Blocks { get; }

    public bool IsBlockMode => Blocks.Count > 0;

    public (int First, int Last) BlockColumns(EventMapBlock block) =>
        _blockColumns is { } spans && block.Index < spans.Count ? spans[block.Index] : (block.FirstRow, block.LastRow);

    public string? ColumnLabel(int column) =>
        _columnLabels is { } labels
            ? column >= 0 && column < labels.Count ? labels[column] : null
            : (column + 1).ToString(CultureInfo.CurrentCulture);

    public SpineChoice Spine { get; }

    public EventMapFilter Filter { get; }

    public EventMapDensity Density { get; }

    public EventMapDensityMetrics Metrics { get; }

    public IReadOnlyList<EventMapCell> Cells { get; }

    public IReadOnlyList<EventMapTrack> Tracks { get; }

    public IReadOnlyList<EventMapEdge> Edges { get; }

    public IReadOnlyList<EventMapSegment> Segments { get; }

    public int ColumnCount { get; }

    public int TrackCount => Tracks.Count;

    public bool IsEmpty => Cells.Count == 0;

    public Size TotalSize => new(ColumnCount * Metrics.SlotWidth, TrackCount * Metrics.TrackHeight);

    public IReadOnlyList<int> CellsOnTrack(int track) => track >= 0 && track < _byTrack.Length ? _byTrack[track] : Array.Empty<int>();

    public int? IndexOfIssue(int issueId)
    {
        for (int i = 0; i < Cells.Count; i++)
        {
            if (Cells[i].Row.IssueId == issueId)
            {
                return i;
            }
        }

        return null;
    }

    public Rect CardRect(int index)
    {
        var cell = Cells[index];
        var m = Metrics;
        return new Rect(
            (cell.Column * m.SlotWidth) + ((m.SlotWidth - m.CardWidth) / 2),
            (cell.Track * m.TrackHeight) + ((m.TrackHeight - m.CardHeight) / 2),
            m.CardWidth,
            m.CardHeight);
    }

    public Rect CardRect(int index, EventMapMetrics metrics)
    {
        var cell = Cells[index];
        double width = EventMapCardLooks.For(metrics.CardWidth) == EventMapCardLook.Dots
            ? Math.Min(metrics.CardWidth, 12) : metrics.CardWidth;
        return new Rect(
            (cell.Column * metrics.SlotWidth) + ((metrics.SlotWidth - width) / 2),
            (cell.Track * metrics.TrackHeight) + ((metrics.TrackHeight - metrics.CardHeight) / 2),
            width, metrics.CardHeight);
    }

    public Size TotalSizeFor(EventMapMetrics metrics) => new(ColumnCount * metrics.SlotWidth, TrackCount * metrics.TrackHeight);

    public IReadOnlyList<Point> EdgePoints(EventMapEdge edge, EventMapMetrics metrics)
    {
        var a = CardRect(edge.From, metrics);
        var b = CardRect(edge.To, metrics);
        var from = Cells[edge.From];
        var to = Cells[edge.To];
        if (edge.Kind == EventMapEdgeKind.Chain && from.Column == to.Column && from.Track != to.Track)
            return from.Track < to.Track
                ? new[] { new Point(a.Center.X, a.Bottom), new Point(b.Center.X, b.Top) }
                : new[] { new Point(a.Center.X, a.Top), new Point(b.Center.X, b.Bottom) };
        if (edge.Kind is EventMapEdgeKind.TieIn or EventMapEdgeKind.Continuity)
        {
            double gutterY = (to.Track * metrics.TrackHeight) + ((metrics.TrackHeight - metrics.CardHeight) / 4);
            return new[] { new Point(a.Center.X, a.Bottom), new Point(a.Center.X, gutterY),
                new Point(b.Center.X, gutterY), new Point(b.Center.X, b.Top) };
        }
        if (edge.Kind == EventMapEdgeKind.Chain && from.Track != to.Track)
        {
            double midX = (a.Right + b.Left) / 2;
            return new[] { new Point(a.Right, a.Center.Y), new Point(midX, a.Center.Y),
                new Point(midX, b.Center.Y), new Point(b.Left, b.Center.Y) };
        }
        return new[] { new Point(a.Right, a.Center.Y), new Point(b.Left, b.Center.Y) };
    }

    public EventMapVisibleRange VisibleRange(Rect viewport, EventMapMetrics metrics)
    {
        if (IsEmpty || viewport.Width <= 0 || viewport.Height <= 0)
            return EventMapVisibleRange.Empty;
        static (int First, int Last) Span(double start, double length, double size, int count) =>
            (Math.Clamp((int)Math.Floor(start / size) - 1, 0, count - 1),
             Math.Clamp((int)Math.Ceiling((start + length) / size), 0, count - 1));
        var columns = Span(viewport.X, viewport.Width, metrics.SlotWidth, ColumnCount);
        var tracks = Span(viewport.Y, viewport.Height, metrics.TrackHeight, TrackCount);
        return new EventMapVisibleRange(columns.First, columns.Last, tracks.First, tracks.Last);
    }

    public IReadOnlyList<Point> EdgePoints(EventMapEdge edge)
    {
        var a = CardRect(edge.From);
        var b = CardRect(edge.To);
        var from = Cells[edge.From];
        var to = Cells[edge.To];

        if (edge.Kind == EventMapEdgeKind.Chain && from.Column == to.Column && from.Track != to.Track)
            return from.Track < to.Track
                ? new[] { new Point(a.Center.X, a.Bottom), new Point(b.Center.X, b.Top) }
                : new[] { new Point(a.Center.X, a.Top), new Point(b.Center.X, b.Bottom) };

        switch (edge.Kind)
        {
            case EventMapEdgeKind.TieIn:
            case EventMapEdgeKind.Continuity:
                double gutterY = (to.Track * Metrics.TrackHeight) + ((Metrics.TrackHeight - Metrics.CardHeight) / 4);
                return new[]
                {
                    new Point(a.Center.X, a.Bottom),
                    new Point(a.Center.X, gutterY),
                    new Point(b.Center.X, gutterY),
                    new Point(b.Center.X, b.Top),
                };

            case EventMapEdgeKind.Chain when from.Track != to.Track:
                double midX = (a.Right + b.Left) / 2;
                return new[]
                {
                    new Point(a.Right, a.Center.Y),
                    new Point(midX, a.Center.Y),
                    new Point(midX, b.Center.Y),
                    new Point(b.Left, b.Center.Y),
                };

            default:
                return new[] { new Point(a.Right, a.Center.Y), new Point(b.Left, b.Center.Y) };
        }
    }

    public EventMapVisibleRange VisibleRange(Rect viewport)
    {
        if (IsEmpty || viewport.Width <= 0 || viewport.Height <= 0)
        {
            return EventMapVisibleRange.Empty;
        }

        (int firstColumn, int lastColumn) = Span(viewport.X, viewport.Width, Metrics.SlotWidth, ColumnCount);
        (int firstTrack, int lastTrack) = Span(viewport.Y, viewport.Height, Metrics.TrackHeight, TrackCount);
        return new EventMapVisibleRange(firstColumn, lastColumn, firstTrack, lastTrack);

        static (int First, int Last) Span(double start, double length, double size, int count)
        {
            int first = (int)Math.Floor(start / size) - 1;
            int last = (int)Math.Ceiling((start + length) / size);
            return (Math.Clamp(first, 0, count - 1), Math.Clamp(last, 0, count - 1));
        }
    }

    public IEnumerable<int> CellsIn(EventMapVisibleRange range)
    {
        if (range.IsEmpty)
        {
            yield break;
        }

        for (int c = range.FirstColumn; c <= range.LastColumn && c < _byColumn.Length; c++)
        {
            foreach (int index in _byColumn[c])
            {
                int track = Cells[index].Track;
                if (track >= range.FirstTrack && track <= range.LastTrack)
                {
                    yield return index;
                }
            }
        }
    }

    public int? Next(int index) => index + 1 < Cells.Count ? index + 1 : null;

    public int? Prev(int index) => index > 0 && index - 1 < Cells.Count ? index - 1 : null;

    public int? First() => Cells.Count > 0 ? 0 : null;

    public int? Last() => Cells.Count > 0 ? Cells.Count - 1 : null;

    public int? NearestInLane(int index, int direction)
    {
        int track = Cells[index].Track + Math.Sign(direction);
        if (track < 0 || track >= TrackCount)
        {
            return null;
        }

        int column = Cells[index].Column;
        int? best = null;
        foreach (int candidate in _byTrack[track])
        {
            if (best is null)
            {
                best = candidate;
                continue;
            }

            int d = Math.Abs(Cells[candidate].Column - column);
            int bestD = Math.Abs(Cells[best.Value].Column - column);
            if (d < bestD || (d == bestD && Cells[candidate].Column < Cells[best.Value].Column))
            {
                best = candidate;
            }
        }

        return best;
    }

    public int? NearestAlongLane(int index, int direction)
    {
        var cell = Cells[index];
        int sign = Math.Sign(direction);
        int? best = null;
        foreach (int candidate in _byTrack[cell.Track])
        {
            int distance = (Cells[candidate].Column - cell.Column) * sign;
            if (distance > 0 && (best is null || distance < (Cells[best.Value].Column - cell.Column) * sign))
            {
                best = candidate;
            }
        }

        if (best is not null)
        {
            return best;
        }

        for (int column = cell.Column + sign; column >= 0 && column < _byColumn.Length; column += sign)
        {
            int? closest = null;
            foreach (int candidate in _byColumn[column])
            {
                if (closest is null || Math.Abs(Cells[candidate].Track - cell.Track) < Math.Abs(Cells[closest.Value].Track - cell.Track))
                {
                    closest = candidate;
                }
            }

            if (closest is not null)
            {
                return closest;
            }
        }

        return null;
    }

    public int? FirstUnread()
    {
        foreach (var cell in Cells)
        {
            if (cell.Row.ReadState != EventMapReadState.Read && !cell.Row.IsGhost && (!IsSpineMode || cell.IsTrunk))
            {
                return cell.Index;
            }
        }

        return First();
    }

    public EventMapLinks LinksFor(int index)
    {
        var cell = Cells[index];
        if (!IsSpineMode)
        {
            int? previousInSeries = null;
            for (int i = index - 1; i >= 0; i--)
            {
                if (Cells[i].Row.SeriesId == cell.Row.SeriesId)
                {
                    previousInSeries = i;
                    break;
                }
            }

            return new EventMapLinks(Prev(index), Next(index), null, previousInSeries, Array.Empty<int>());
        }

        var lane = _byTrack[cell.Track];
        int at = lane.IndexOf(index);
        int? follows = at > 0 ? lane[at - 1] : null;
        int? leadsTo = at + 1 < lane.Count ? lane[at + 1] : null;
        int? tiesInto = !cell.IsTrunk ? Segments[cell.Segment].TrunkCell : null;
        var segmentOrder = Cells.Where(c => c.Segment == cell.Segment).Select(c => c.Index).ToList();
        return new EventMapLinks(follows, leadsTo, tiesInto, null, segmentOrder);
    }

    public HashSet<int> RelatedSet(int index)
    {
        var cell = Cells[index];
        var set = new HashSet<int>(_byTrack[cell.Track]) { index };
        if (IsSpineMode)
        {
            if (Segments[cell.Segment].TrunkCell is int trunk)
            {
                set.Add(trunk);
                var trunkLane = _byTrack[0];
                int at = trunkLane.IndexOf(trunk);
                if (at > 0) set.Add(trunkLane[at - 1]);
                if (at + 1 < trunkLane.Count) set.Add(trunkLane[at + 1]);
            }
        }
        else
        {
            if (Prev(index) is int p) set.Add(p);
            if (Next(index) is int n) set.Add(n);
        }

        return set;
    }
}
