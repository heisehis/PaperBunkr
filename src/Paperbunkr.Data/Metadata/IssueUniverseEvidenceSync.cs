using System.Globalization;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class IssueUniverseEvidenceSync
{
    public static void SyncFromIssueDetails(
        PaperbunkrDbContext context,
        int issueId,
        ComicProvider provider,
        IReadOnlyCollection<ComicVineIdName> universes)
    {
        if (provider is not (ComicProvider.Metron or ComicProvider.VerseDB))
        {
            return;
        }

        var current = universes
            .Where(universe => universe.ExternalId is > 0 && !string.IsNullOrWhiteSpace(universe.Name))
            .Select(universe => (Id: universe.ExternalId!.Value.ToString(CultureInfo.InvariantCulture), Name: universe.Name.Trim()))
            .GroupBy(universe => universe.Id, StringComparer.Ordinal)
            .Select(group => group.Last())
            .ToDictionary(universe => universe.Id, universe => universe.Name, StringComparer.Ordinal);

        var stale = context.IssueUniverseEvidence
            .Where(evidence => evidence.IssueId == issueId && evidence.Provider == provider)
            .ToList();
        foreach (var evidence in stale.Where(evidence => !current.ContainsKey(evidence.ExternalUniverseId)))
        {
            context.IssueUniverseEvidence.Remove(evidence);
        }

        foreach (var (id, name) in current)
        {
            var existing = context.IssueUniverseEvidence.FirstOrDefault(e =>
                e.IssueId == issueId && e.Provider == provider && e.ExternalUniverseId == id);
            if (existing is null)
            {
                context.IssueUniverseEvidence.Add(new IssueUniverseEvidence
                {
                    IssueId = issueId,
                    Provider = provider,
                    ExternalUniverseId = id,
                    Name = name,
                });
            }
            else if (!string.Equals(existing.Name, name, StringComparison.Ordinal))
            {
                existing.Name = name;
            }
        }

        context.SaveChanges();
    }
}
