namespace Paperbunkr.Data.Entities;

public class AdPageProposal
{
    public int Id { get; set; }

    public int IssueId { get; set; }

    public Issue? Issue { get; set; }

    public int PageNumber { get; set; }

    public int? MatchedAdHashId { get; set; }

    public AdPageHash? MatchedAdHash { get; set; }

    public int Distance { get; set; }

    public AdPageProposalStatus Status { get; set; } = AdPageProposalStatus.Pending;

    public DateTime CreatedAt { get; set; }

    public DateTime? ResolvedAt { get; set; }
}
