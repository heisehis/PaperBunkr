namespace Paperbunkr.Data.Entities;

public class IssueMetadataSnapshot
{
    public int IssueId { get; set; }

    public Issue? Issue { get; set; }

    public string FieldsJson { get; set; } = "{}";

    public DateTime TakenUtc { get; set; } = DateTime.UtcNow;
}
