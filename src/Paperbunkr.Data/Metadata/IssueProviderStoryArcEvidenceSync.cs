using System.Globalization;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class IssueProviderStoryArcEvidenceSync
{
    public static void SyncFromIssueDetails(
        PaperbunkrDbContext context,
        int issueId,
        ComicProvider provider,
        IReadOnlyCollection<ComicVineIdName> storyArcs)
    {
        if (provider is not (ComicProvider.Metron or ComicProvider.VerseDB)) return;

        var current = storyArcs
            .Where(arc => arc.ExternalId is > 0 && !string.IsNullOrWhiteSpace(arc.Name))
            .Select(arc => (Id: arc.ExternalId!.Value.ToString(CultureInfo.InvariantCulture), Name: arc.Name.Trim()))
            .GroupBy(arc => arc.Id, StringComparer.Ordinal)
            .Select(group => group.Last())
            .ToDictionary(arc => arc.Id, arc => arc.Name, StringComparer.Ordinal);

        var existing = context.IssueProviderStoryArcEvidence
            .Where(arc => arc.IssueId == issueId && arc.Provider == provider)
            .ToList();
        foreach (var arc in existing.Where(arc => !current.ContainsKey(arc.ExternalStoryArcId)))
            context.IssueProviderStoryArcEvidence.Remove(arc);

        foreach (var (id, name) in current)
        {
            var arc = existing.FirstOrDefault(arc => arc.ExternalStoryArcId == id);
            if (arc is null)
                context.IssueProviderStoryArcEvidence.Add(new IssueProviderStoryArcEvidence
                {
                    IssueId = issueId, Provider = provider, ExternalStoryArcId = id, Name = name,
                });
            else
                arc.Name = name;
        }

        context.SaveChanges();
    }
}
