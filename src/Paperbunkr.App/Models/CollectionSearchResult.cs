namespace Paperbunkr.App.Models;

public sealed class CollectionSearchResult
{
    public int CollectionId { get; init; }
    public required string Name { get; init; }
    public bool IsNew { get; init; }
}
