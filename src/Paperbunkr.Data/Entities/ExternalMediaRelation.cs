namespace Paperbunkr.Data.Entities;

public class ExternalMediaRelation
{
    public int Id { get; set; }

    public int SourceSeriesId { get; set; }

    public Series? SourceSeries { get; set; }

    public ExternalMetadataProvider Provider { get; set; }

    public string TargetExternalId { get; set; } = string.Empty;

    public string TargetTitle { get; set; } = string.Empty;

    public string? TargetUrl { get; set; }

    public RelationType RelationType { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
