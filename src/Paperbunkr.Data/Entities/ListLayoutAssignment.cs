namespace Paperbunkr.Data.Entities;

public class ListLayoutAssignment
{
    public const string DefaultKey = "*";

    public int Id { get; set; }

    public WorkspaceScreen Screen { get; set; }

    public string SelectionKey { get; set; } = string.Empty;

    public string StateJson { get; set; } = "{}";
}
