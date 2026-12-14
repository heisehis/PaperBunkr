namespace Paperbunkr.Data.Entities;

public enum IssueTagField
{
    Genre,
    Tags,
}

public enum IssueTagWeight
{
    Unset,
    Incidental,
    Recurrent,
    Defining,
    Core,
}

public class IssueTag
{
    public int Id { get; set; }

    public int IssueId { get; set; }

    public Issue? Issue { get; set; }

    public IssueTagField Field { get; set; }

    public string Value { get; set; } = string.Empty;

    public string? Category { get; set; }

    public IssueTagWeight Weight { get; set; } = IssueTagWeight.Unset;

    public bool IsSpoiler { get; set; }
}
