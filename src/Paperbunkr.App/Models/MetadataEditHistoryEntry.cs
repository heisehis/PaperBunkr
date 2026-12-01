using System.Collections.Generic;

namespace Paperbunkr.App.Models;

public sealed class MetadataEditHistoryEntry
{
    public required string Description { get; init; }

    public MetadataEditTarget Target { get; init; } = MetadataEditTarget.Issue;

    public required Dictionary<int, Dictionary<string, string?>> Before { get; init; }

    public required Dictionary<int, Dictionary<string, string?>> After { get; init; }
}
