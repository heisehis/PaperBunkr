namespace Paperbunkr.App.Models;

public sealed class ConnectedEventCard
{
    public required int EventRelationId { get; init; }
    public required int OtherEventId { get; init; }
    public required string Name { get; init; }
    public required string RelationLabel { get; init; }

    public string? SourceLabel { get; init; }

    public bool HasSourceLabel => SourceLabel is not null;
}
