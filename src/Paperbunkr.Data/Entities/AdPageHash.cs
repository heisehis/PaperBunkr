namespace Paperbunkr.Data.Entities;

public class AdPageHash
{
    public int Id { get; set; }

    public long Hash { get; set; }

    public int? SourceIssueId { get; set; }

    public int? SourcePageNumber { get; set; }

    public DateTime CreatedAt { get; set; }
}
