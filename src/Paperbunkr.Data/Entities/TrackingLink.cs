namespace Paperbunkr.Data.Entities;

public class TrackingLink
{
    public int Id { get; set; }

    public int SeriesId { get; set; }

    public Series? Series { get; set; }

    public TrackingService Service { get; set; }

    public string ExternalId { get; set; } = string.Empty;

    public string? LastSyncedIssueNumber { get; set; }

    public DateTime? LastSyncedAt { get; set; }
}
