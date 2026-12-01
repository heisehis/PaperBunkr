namespace Paperbunkr.Data.Entities;

public class Workspace
{
    public int Id { get; set; }

    public WorkspaceScreen Screen { get; set; }

    public string Name { get; set; } = string.Empty;

    public int SortOrder { get; set; }

    public bool IsBuiltIn { get; set; }

    public string StateJson { get; set; } = "{}";
}
