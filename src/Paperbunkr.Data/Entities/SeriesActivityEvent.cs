using System;

namespace Paperbunkr.Data.Entities;

public class SeriesActivityEvent
{
    public int Id { get; set; }

    public int SeriesId { get; set; }

    public int? IssueId { get; set; }

    public SeriesActivityEventKind Kind { get; set; }

    public DateTime TimestampUtc { get; set; }

    public string Detail { get; set; } = string.Empty;
}

public enum SeriesActivityEventKind
{
    MetadataLinked = 0,
    MetadataUnlinked = 1,
    TrackerLinked = 2,
    TrackerUnlinked = 3,
    TrackerSynced = 4,
    RatingChanged = 5,

    StatusChanged = 6,
}
