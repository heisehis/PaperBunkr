namespace Paperbunkr.Data.Entities;

public class IssueFieldOverride
{
    public int Id { get; set; }

    public int IssueId { get; set; }

    public Issue? Issue { get; set; }

    public string FieldKey { get; set; } = string.Empty;
}
