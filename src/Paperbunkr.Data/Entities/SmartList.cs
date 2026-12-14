namespace Paperbunkr.Data.Entities;

public class SmartList
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public bool IsSystem { get; set; }

    public int SortOrder { get; set; }

    public bool IsPinned { get; set; }

    public SmartListTargetKind TargetKind { get; set; } = SmartListTargetKind.Issue;

    public SmartListConditionGroup RootGroup { get; set; } = new();
}
