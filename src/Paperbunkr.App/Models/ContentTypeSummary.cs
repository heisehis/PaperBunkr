using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public class ContentTypeSummary
{
    public required ContentType ContentType { get; init; }

    public required string Name { get; init; }

    public int Count { get; init; }

    public bool IsActive { get; init; }
}
