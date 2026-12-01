namespace Paperbunkr.Data.Entities;

public class TeamAppearance
{
    public int Id { get; set; }

    public int TeamId { get; set; }

    public Team? Team { get; set; }

    public int IssueId { get; set; }

    public Issue? Issue { get; set; }
}
