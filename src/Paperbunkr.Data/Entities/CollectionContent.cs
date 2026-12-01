namespace Paperbunkr.Data.Entities;

public enum CollectionContentSource
{
    Manual,

    MangaDexVolume,
}

public class CollectionContent
{
    public int Id { get; set; }

    public int IssueId { get; set; }

    public Issue? Issue { get; set; }

    public string FromNumber { get; set; } = string.Empty;

    public string ToNumber { get; set; } = string.Empty;

    public float FromKey { get; set; }

    public float ToKey { get; set; }

    public CollectionContentSource Source { get; set; }

    public DateTime CreatedAt { get; set; }
}
