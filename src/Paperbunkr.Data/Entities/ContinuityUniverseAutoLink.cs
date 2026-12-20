namespace Paperbunkr.Data.Entities;

public sealed class ContinuityUniverseAutoLink
{
    public int Id { get; set; }

    public string MetronUniverseId { get; set; } = string.Empty;

    public string VerseDbUniverseId { get; set; } = string.Empty;

    public int ContinuityId { get; set; }

    public bool CreatedContinuity { get; set; }

    public string AddedSeriesIds { get; set; } = string.Empty;

    public int IssueCount { get; set; }

    public DateTime AcceptedAt { get; set; }

    public bool NeedsReview { get; set; }
}
