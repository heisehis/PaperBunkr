namespace Paperbunkr.App.Models;

public sealed class ContinuitySearchResult
{
    public int ContinuityId { get; init; }
    public required string Name { get; init; }
    public bool IsNew { get; init; }
}
