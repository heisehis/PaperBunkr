namespace Paperbunkr.Data.Entities;

public class CreatorCredit
{
    public int Id { get; set; }

    public int CreatorId { get; set; }

    public Creator? Creator { get; set; }

    public int IssueId { get; set; }

    public Issue? Issue { get; set; }

    public string? Role { get; set; }
}
