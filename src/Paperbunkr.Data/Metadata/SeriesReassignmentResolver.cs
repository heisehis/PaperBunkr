using System.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class SeriesReassignmentResolver
{
    public static void Apply(PaperbunkrDbContext context, MetadataProposal proposal)
    {
        var issue = proposal.Issue ?? context.Issues.Find(proposal.IssueId);
        if (issue is null || string.IsNullOrWhiteSpace(proposal.ProposedValue))
        {
            return;
        }

        var sourceSeries = context.Series.Find(issue.SeriesId);

        var targetSeries = context.Series.FirstOrDefault(s => s.Name.ToLower() == proposal.ProposedValue.ToLower());
        if (targetSeries is null)
        {
            targetSeries = new Series { Name = proposal.ProposedValue };
            context.Series.Add(targetSeries);
        }

        sourceSeries?.Issues.Remove(issue);
        targetSeries.Issues.Add(issue);
        issue.Series = targetSeries;

        context.SaveChanges();

        if (sourceSeries is not null && sourceSeries.Id != targetSeries.Id)
        {
            bool sourceHasOtherIssues = context.Issues.Any(i => i.SeriesId == sourceSeries.Id);
            if (!sourceHasOtherIssues)
            {
                context.Series.Remove(sourceSeries);
                context.SaveChanges();
            }
        }
    }
}
