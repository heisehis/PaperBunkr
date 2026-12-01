namespace Paperbunkr.Data.Entities;

public class WatchedFolder
{
    public int Id { get; set; }

    public string Path { get; set; } = string.Empty;

    public bool Watch { get; set; }
}
