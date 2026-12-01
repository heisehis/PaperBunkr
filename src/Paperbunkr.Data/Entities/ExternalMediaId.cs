namespace Paperbunkr.Data.Entities;

public class ExternalMediaId
{
    public int Id { get; set; }

    public int SeriesId { get; set; }

    public Series? Series { get; set; }

    public ExternalMetadataProvider Provider { get; set; }

    public string ExternalId { get; set; } = string.Empty;

    public string? Url { get; set; }

    public DateTime? LastFetchedAt { get; set; }
}
