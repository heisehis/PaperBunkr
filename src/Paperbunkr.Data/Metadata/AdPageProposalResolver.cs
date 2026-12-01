using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class AdPageProposalResolver
{
    public static bool Accept(PaperbunkrDbContext context, int proposalId)
    {
        var proposal = context.AdPageProposals.Find(proposalId);
        if (proposal is not { Status: AdPageProposalStatus.Pending })
        {
            return false;
        }

        IssuePageTagger.SetPageType(context, proposal.IssueId, proposal.PageNumber, PageType.Advertisement);
        proposal.Status = AdPageProposalStatus.Accepted;
        proposal.ResolvedAt = DateTime.UtcNow;
        context.SaveChanges();
        return true;
    }

    public static bool Reject(PaperbunkrDbContext context, int proposalId)
    {
        var proposal = context.AdPageProposals.Find(proposalId);
        if (proposal is not { Status: AdPageProposalStatus.Pending })
        {
            return false;
        }

        proposal.Status = AdPageProposalStatus.Rejected;
        proposal.ResolvedAt = DateTime.UtcNow;
        context.SaveChanges();
        return true;
    }

    public static int AcceptAll(PaperbunkrDbContext context, IEnumerable<int> proposalIds) =>
        proposalIds.ToList().Count(id => Accept(context, id));

    public static int RejectAll(PaperbunkrDbContext context, IEnumerable<int> proposalIds) =>
        proposalIds.ToList().Count(id => Reject(context, id));
}
