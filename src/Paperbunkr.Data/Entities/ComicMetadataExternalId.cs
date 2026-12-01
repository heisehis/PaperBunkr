namespace Paperbunkr.Data.Entities;

public class ComicMetadataExternalId
{
    public int Id { get; set; }

    public ComicMetadataEntityKind EntityKind { get; set; }

    public int EntityId { get; set; }

    public ComicProvider Provider { get; set; }

    public string ExternalId { get; set; } = string.Empty;
}
