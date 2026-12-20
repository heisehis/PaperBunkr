using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class ContinuityUniverseAutoLinker
{
    public const int MinimumIssues = 3;

    public static IReadOnlyList<ContinuityUniverseAutoLink> Run(PaperbunkrDbContext context)
    {
        var created = new List<ContinuityUniverseAutoLink>();
        var pairIssues = PairIssueIds(context);

        var viaMetron = pairIssues.Keys.GroupBy(k => k.MetronUniverseId).ToDictionary(g => g.Key, g => g.Count());
        var viaVerseDb = pairIssues.Keys.GroupBy(k => k.VerseDbUniverseId).ToDictionary(g => g.Key, g => g.Count());

        var existing = context.ContinuityUniverseAutoLinks.ToList();
        foreach (var link in existing)
        {
            int count = pairIssues.TryGetValue((link.MetronUniverseId, link.VerseDbUniverseId), out var ids) ? ids.Count : 0;
            link.IssueCount = count;
            link.NeedsReview = count < MinimumIssues;
        }

        foreach (var suggestion in ContinuityUniverseLinkSuggestionResolver.GetSuggestions(context))
        {
            var key = (suggestion.MetronUniverseId, suggestion.VerseDbUniverseId);
            if (suggestion.IssueCount < MinimumIssues) continue;
            if (viaMetron.GetValueOrDefault(key.MetronUniverseId) != 1 || viaVerseDb.GetValueOrDefault(key.VerseDbUniverseId) != 1) continue;
            if (existing.Any(l => l.MetronUniverseId == key.MetronUniverseId && l.VerseDbUniverseId == key.VerseDbUniverseId)) continue;

            int? knownContinuity = ContinuityProviderIdentity.FindContinuityId(context, ComicProvider.Metron, key.MetronUniverseId)
                ?? ContinuityProviderIdentity.FindContinuityId(context, ComicProvider.VerseDB, key.VerseDbUniverseId);
            var alreadyMembers = knownContinuity is int known
                ? context.ContinuityMemberships.Where(m => m.ContinuityId == known).Select(m => m.SeriesId).ToHashSet()
                : new HashSet<int>();
            var addedSeries = suggestion.Series.Select(s => s.SeriesId).Distinct().Where(id => !alreadyMembers.Contains(id)).ToList();

            int continuityId;
            try
            {
                continuityId = ContinuityUniverseLinkSuggestionResolver.Accept(context, suggestion);
            }
            catch (InvalidOperationException)
            {
                continue;
            }

            var link = new ContinuityUniverseAutoLink
            {
                MetronUniverseId = key.MetronUniverseId,
                VerseDbUniverseId = key.VerseDbUniverseId,
                ContinuityId = continuityId,
                CreatedContinuity = knownContinuity is null,
                AddedSeriesIds = string.Join(',', addedSeries),
                IssueCount = suggestion.IssueCount,
                AcceptedAt = DateTime.UtcNow,
            };
            context.ContinuityUniverseAutoLinks.Add(link);
            created.Add(link);
        }

        context.SaveChanges();
        return created;
    }

    public static void Undo(PaperbunkrDbContext context, int linkId)
    {
        var link = context.ContinuityUniverseAutoLinks.FirstOrDefault(l => l.Id == linkId);
        if (link is null) return;

        var verseDbIdentity = context.ComicMetadataExternalIds.Where(e =>
            e.EntityKind == ComicMetadataEntityKind.Continuity
            && e.EntityId == link.ContinuityId
            && e.Provider == ComicProvider.VerseDB
            && e.ExternalId == link.VerseDbUniverseId).ToList();
        context.ComicMetadataExternalIds.RemoveRange(verseDbIdentity);
        context.SaveChanges();

        foreach (int seriesId in link.AddedSeriesIds.Split(',', StringSplitOptions.RemoveEmptyEntries)
                     .Select(id => int.TryParse(id, out int parsed) ? parsed : 0).Where(id => id > 0))
        {
            ContinuityResolver.RemoveSeriesFromContinuity(context, seriesId, link.ContinuityId);
        }

        if (link.CreatedContinuity && !context.ContinuityMemberships.Any(m => m.ContinuityId == link.ContinuityId))
        {
            var metronIdentity = context.ComicMetadataExternalIds.Where(e =>
                e.EntityKind == ComicMetadataEntityKind.Continuity && e.EntityId == link.ContinuityId).ToList();
            context.ComicMetadataExternalIds.RemoveRange(metronIdentity);
            var continuity = context.Continuities.FirstOrDefault(c => c.Id == link.ContinuityId);
            if (continuity is not null) context.Continuities.Remove(continuity);
        }

        ContinuityUniverseLinkSuggestionResolver.Dismiss(context, link.MetronUniverseId, link.VerseDbUniverseId);
        context.ContinuityUniverseAutoLinks.Remove(link);
        context.SaveChanges();
    }

    public static IReadOnlyList<ContinuityUniverseAutoLink> List(PaperbunkrDbContext context) =>
        context.ContinuityUniverseAutoLinks.AsNoTracking().OrderByDescending(l => l.NeedsReview).ThenBy(l => l.AcceptedAt).ToList();

    private static Dictionary<(string MetronUniverseId, string VerseDbUniverseId), HashSet<int>> PairIssueIds(PaperbunkrDbContext context)
    {
        var rows = (from metron in context.IssueUniverseEvidence.AsNoTracking()
                    where metron.Provider == ComicProvider.Metron
                    join versedb in context.IssueUniverseEvidence.AsNoTracking().Where(e => e.Provider == ComicProvider.VerseDB)
                        on metron.IssueId equals versedb.IssueId
                    select new { metron.IssueId, Metron = metron.ExternalUniverseId, VerseDb = versedb.ExternalUniverseId })
            .ToList();
        return rows.GroupBy(r => (r.Metron, r.VerseDb)).ToDictionary(g => g.Key, g => g.Select(r => r.IssueId).ToHashSet());
    }
}
