namespace Paperbunkr.App.Models;

public class VirtualTagSummary
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public bool IsEnabled { get; init; }

    public bool IsSelected { get; init; }
}
