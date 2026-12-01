using System;
using System.Collections.Generic;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services.EventMap;

public enum EventMapReadState
{
    Unread,
    InProgress,
    Read,
}

public sealed record EventMapRow(
    int MembershipId,
    int IssueId,
    int Position,
    EventMembershipRole Role,
    int SeriesId,
    string SeriesName,
    string Number,
    int? Year,
    int? Month,
    bool FileIsMissing,
    EventMapReadState ReadState,
    string? CoverKey = null,
    string? Summary = null,
    int? OwnerEventId = null,
    string? OwnerEventName = null,
    IReadOnlyList<EventMapEventRef>? AlsoIn = null,
    bool OutsideContinuity = false,
    int BlockIndex = 0,
    int? SortDate = null,
    IReadOnlyList<string>? OwnerEventCbroNotes = null,
    Paperbunkr.Data.Metadata.EventGhost? Ghost = null)
{
    public bool IsGhost => Ghost is not null;
}

public sealed record EventMapEventRef(int Id, string Name);

public enum EventMapBlockKind
{
    Event,

    Between,

    Year,

    Unplaced,
}

public sealed record EventMapBlock(int Index, EventMapBlockKind Kind, string Label, int? EventId, int FirstRow, int LastRow);

public enum EventMapConnectorKind
{
    Relation,
    Overlap,
}

public sealed record EventMapConnector(int FromBlock, int ToBlock, string Label, bool IsOrdered, bool IsYours, string Tooltip,
    EventMapConnectorKind Kind = EventMapConnectorKind.Relation);

public sealed record CbroOverlapNoteData(string OriginalText, string TargetName, int? TargetYear = null);

public sealed record ContinuityLane(int SeriesId, string Name, bool Outside, string? ContinuesAs = null);

public sealed record ContinuityMapOptions(IReadOnlySet<int> HiddenEventIds, bool HideOptional, bool EventsOnly, bool HideRead = false, int? KeepReadIssueId = null,
    IReadOnlySet<int>? HiddenSeriesIds = null)
{
    public static ContinuityMapOptions Default { get; } = new(new HashSet<int>(), false, false);
}

public sealed record ContinuityMapSource(
    int ContinuityId,
    string Name,
    bool IsPublicationOrder,
    IReadOnlyList<EventMapRow> Rows,
    IReadOnlyList<EventMapBlock> Blocks,
    IReadOnlyList<ContinuityLane> Lanes,
    IReadOnlyList<EventMapConnector> Connectors,
    IReadOnlyList<EventMapEventRef> Events,
    int EventIssueCount,
    int LooseIssueCount,
    int PendingDuplicatePairs,
    IReadOnlyList<MapSeriesRelation>? SeriesRelations = null);

public sealed record EventMapSource(int StoryEventId, string EventName, int? SpineSeriesId, IReadOnlyList<EventMapRow> Rows,
    IReadOnlyList<(int Source, int Target, RelationType Type)>? UserRelations = null,
    IReadOnlyList<MapSeriesRelation>? SeriesRelations = null,
    EventMissingData? Missing = null,
    EventMapStructure? Structure = null);

public sealed record EventMissingData(IReadOnlyList<Paperbunkr.Data.Metadata.EventGhost> Ghosts, DateTime? CheckedAt, bool HasArcIdentity,
    IReadOnlyDictionary<int, IReadOnlyList<string>> OwnedNumbers)
{
    public static EventMissingData None { get; } = new(Array.Empty<Paperbunkr.Data.Metadata.EventGhost>(), null, false, new Dictionary<int, IReadOnlyList<string>>());

    public bool HasSnapshot => CheckedAt is not null;
}

public sealed record MapSeriesRelation(int Source, int Target, RelationType Type, bool IsUser);

public enum SpineSource
{
    None,

    User,

    Relation,

    Auto,
}

public sealed record SpineChoice(int? SeriesId, SpineSource Source, int? AutoMatchSeriesId)
{
    public static SpineChoice Relay { get; } = new(null, SpineSource.None, null);

    public bool HasSpine => SeriesId is not null;
}

public enum EventMapFilter
{
    All,

    SpineOnly,

    HideOptional,

    EventsOnly,
}

public enum EventMapDensity
{
    Compact,
    Standard,
    Covers,
}

public sealed record EventMapDensityMetrics(double SlotWidth, double TrackHeight, double CardWidth, double CardHeight)
{
    public static EventMapDensityMetrics Compact { get; } = new(118, 44, 100, 30);

    public static EventMapDensityMetrics Standard { get; } = new(170, 84, 150, 64);

    public static EventMapDensityMetrics Covers { get; } = new(150, 220, 124, 196);

    public static EventMapDensityMetrics For(EventMapDensity density) => density switch
    {
        EventMapDensity.Compact => Compact,
        EventMapDensity.Covers => Covers,
        _ => Standard,
    };
}

public enum EventMapEdgeKind
{
    Sequence,

    TieIn,

    Continuity,

    Chain,
}

public sealed record EventMapCell(int Index, EventMapRow Row, int Track, int Column, int Segment, bool IsTrunk, int? ColorIndexOverride = null);

public sealed record EventMapTrack(int Index, int SeriesId, string SeriesName, bool IsTrunk, int ColorIndex, int Count, bool IsOutside = false, bool IsFolded = false, string? RelationLabel = null);

public sealed record EventMapEdge(EventMapEdgeKind Kind, int From, int To, int MinColumn, int MaxColumn, int ColorIndex);

public sealed record EventMapSegment(int Index, int? TrunkCell, int StartColumn);

public sealed record EventMapLinks(int? Follows, int? LeadsTo, int? TiesInto, int? PreviousInSeries, IReadOnlyList<int> SegmentOrder);

public readonly record struct EventMapVisibleRange(int FirstColumn, int LastColumn, int FirstTrack, int LastTrack)
{
    public static EventMapVisibleRange Empty { get; } = new(0, -1, 0, -1);

    public bool IsEmpty => LastColumn < FirstColumn || LastTrack < FirstTrack;

    public bool Contains(int column, int track) =>
        column >= FirstColumn && column <= LastColumn && track >= FirstTrack && track <= LastTrack;
}
