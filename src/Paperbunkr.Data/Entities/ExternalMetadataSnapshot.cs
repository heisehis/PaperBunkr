namespace Paperbunkr.Data.Entities;

public class ExternalMetadataSnapshot
{
    public int Id { get; set; }

    public int SeriesId { get; set; }

    public Series? Series { get; set; }

    public ExternalMetadataProvider Provider { get; set; }

    public string ExternalId { get; set; } = string.Empty;

    public DateTime RetrievedAt { get; set; }

    public string Payload { get; set; } = string.Empty;

    public string SchemaVersion { get; set; } = string.Empty;
}
