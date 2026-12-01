namespace Paperbunkr.App.Models;

public class WatchedFolderSummary
{
    public int Id { get; init; }

    public string Path { get; init; } = string.Empty;

    public bool Watch { get; set; }
}
