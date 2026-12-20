using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record ContinuityUniverseStoryArcSupport(string ExternalId, string Name);

public sealed record ContinuityUniverseIssueSupport(
    int IssueId,
    string IssueLabel,
    int SeriesId,
    string SeriesName,
    string? MetronIssueId,
    string? VerseDbIssueId,
    IReadOnlyList<ContinuityUniverseStoryArcSupport> VerseDbStoryArcs);

public sealed record ContinuityUniverseSeriesSupport(int SeriesId, string SeriesName, int IssueCount);

public sealed record ContinuityUniverseLinkSuggestion(
    string MetronUniverseId,
    string MetronUniverseName,
    string VerseDbUniverseId,
    string VerseDbUniverseName,
    IReadOnlyList<ContinuityUniverseIssueSupport> Issues,
    IReadOnlyList<ContinuityUniverseSeriesSupport> Series)
{
    public int IssueCount => Issues.Count;
}

public static class ContinuityUniverseLinkSuggestionResolver
{
    private sealed record EvidenceRow(
        int IssueId,
        string IssueLabel,
        int SeriesId,
        string SeriesName,
        string MetronUniverseId,
        string MetronUniverseName,
        string VerseDbUniverseId,
        string VerseDbUniverseName);

    public static IReadOnlyList<ContinuityUniverseLinkSuggestion> GetSuggestions(PaperbunkrDbContext context)
    {
        var dismissals = context.ContinuityUniverseLinkDismissals.AsNoTracking()
            .Select(d => new { d.MetronUniverseId, d.VerseDbUniverseId })
            .ToList()
            .Select(d => (d.MetronUniverseId, d.VerseDbUniverseId))
            .ToHashSet();

        var rows = (from metron in context.IssueUniverseEvidence.AsNoTracking()
                    where metron.Provider == ComicProvider.Metron
                    join versedb in context.IssueUniverseEvidence.AsNoTracking().Where(e => e.Provider == ComicProvider.VerseDB)
                        on metron.IssueId equals versedb.IssueId
                    join issue in context.Issues.AsNoTracking() on metron.IssueId equals issue.Id
                    join series in context.Series.AsNoTracking() on issue.SeriesId equals series.Id
                    select new EvidenceRow(
                        issue.Id,
                        string.IsNullOrWhiteSpace(issue.Number) ? series.Name : $"{series.Name} #{issue.Number}",
                        series.Id,
                        series.Name,
                        metron.ExternalUniverseId,
                        metron.Name,
                        versedb.ExternalUniverseId,
                        versedb.Name))
            .ToList();

        var suggestions = new List<ContinuityUniverseLinkSuggestion>();
        foreach (var group in rows.GroupBy(r => (r.MetronUniverseId, r.VerseDbUniverseId)))
        {
            var issues = group.GroupBy(r => r.IssueId).Select(g => g.First()).OrderBy(r => r.SeriesName).ThenBy(r => r.IssueLabel).ToList();
            if (issues.Count < 2 || dismissals.Contains(group.Key)) continue;

            int? metronContinuity = ContinuityProviderIdentity.FindContinuityId(context, ComicProvider.Metron, group.Key.MetronUniverseId);
            int? verseDbContinuity = ContinuityProviderIdentity.FindContinuityId(context, ComicProvider.VerseDB, group.Key.VerseDbUniverseId);
            if (metronContinuity is not null && verseDbContinuity is not null && metronContinuity != verseDbContinuity) continue;

            var series = group.GroupBy(r => r.SeriesId)
                .Select(g => new ContinuityUniverseSeriesSupport(g.Key, g.First().SeriesName, g.Select(r => r.IssueId).Distinct().Count()))
                .Where(s => s.IssueCount >= 2)
                .OrderBy(s => s.SeriesName)
                .ToList();
            if (series.Count == 0) continue;

            var issueIds = issues.Select(issue => issue.IssueId).ToList();
            var issueProviderIds = context.ComicMetadataExternalIds.AsNoTracking()
                .Where(id => id.EntityKind == ComicMetadataEntityKind.Issue
                    && issueIds.Contains(id.EntityId)
                    && (id.Provider == ComicProvider.Metron || id.Provider == ComicProvider.VerseDB))
                .Select(id => new { id.EntityId, id.Provider, id.ExternalId })
                .ToList();
            var arcEvidence = context.IssueProviderStoryArcEvidence.AsNoTracking()
                .Where(arc => issueIds.Contains(arc.IssueId) && arc.Provider == ComicProvider.VerseDB)
                .Select(arc => new { arc.IssueId, arc.ExternalStoryArcId, arc.Name })
                .ToList();
            var issueSupport = issues.Select(issue => new ContinuityUniverseIssueSupport(
                issue.IssueId,
                issue.IssueLabel,
                issue.SeriesId,
                issue.SeriesName,
                issueProviderIds.FirstOrDefault(id => id.EntityId == issue.IssueId && id.Provider == ComicProvider.Metron)?.ExternalId,
                issueProviderIds.FirstOrDefault(id => id.EntityId == issue.IssueId && id.Provider == ComicProvider.VerseDB)?.ExternalId,
                arcEvidence.Where(arc => arc.IssueId == issue.IssueId)
                    .GroupBy(arc => arc.ExternalStoryArcId, StringComparer.Ordinal)
                    .Select(group => new ContinuityUniverseStoryArcSupport(group.Key, group.First().Name))
                    .OrderBy(arc => arc.Name)
                    .ToList())).ToList();

            suggestions.Add(new ContinuityUniverseLinkSuggestion(
                group.Key.MetronUniverseId,
                issues[0].MetronUniverseName,
                group.Key.VerseDbUniverseId,
                issues[0].VerseDbUniverseName,
                issueSupport,
                series));
        }

        return suggestions.OrderBy(s => s.MetronUniverseName).ThenBy(s => s.VerseDbUniverseName).ToList();
    }

    public static int Accept(PaperbunkrDbContext context, ContinuityUniverseLinkSuggestion suggestion)
    {
        int? metronContinuityId = ContinuityProviderIdentity.FindContinuityId(context, ComicProvider.Metron, suggestion.MetronUniverseId);
        int? verseDbContinuityId = ContinuityProviderIdentity.FindContinuityId(context, ComicProvider.VerseDB, suggestion.VerseDbUniverseId);
        if (metronContinuityId is not null && verseDbContinuityId is not null && metronContinuityId != verseDbContinuityId)
            throw new InvalidOperationException("These provider universes are already linked to different continuities.");
        if (metronContinuityId is null && (context.Continuities.Any(c => c.MetronId == suggestion.MetronUniverseId)
            || context.ComicMetadataExternalIds.Any(e => e.EntityKind == ComicMetadataEntityKind.Continuity
                && e.Provider == ComicProvider.Metron && e.ExternalId == suggestion.MetronUniverseId)))
            throw new InvalidOperationException("The Metron universe ID is present on conflicting continuity records and needs review.");

        int? continuityId = metronContinuityId ?? verseDbContinuityId;
        Continuity continuity;
        if (continuityId is int existingId)
        {
            continuity = context.Continuities.First(c => c.Id == existingId);
        }
        else
        {
            continuity = new Continuity
            {
                Name = suggestion.MetronUniverseName,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            };
            context.Continuities.Add(continuity);
            context.SaveChanges();
        }

        if (!ContinuityProviderIdentity.TryAttach(context, continuity, ComicProvider.Metron, suggestion.MetronUniverseId)
            || !ContinuityProviderIdentity.TryAttach(context, continuity, ComicProvider.VerseDB, suggestion.VerseDbUniverseId))
            throw new InvalidOperationException("A provider universe ID is already linked to another continuity or conflicts with a saved identity.");

        foreach (int seriesId in suggestion.Series.Select(s => s.SeriesId).Distinct())
            ContinuityResolver.AddSeriesToContinuity(context, seriesId, continuity.Id);

        continuity.Publisher ??= ContinuityResolver.InferPublisher(context, continuity.Id);
        continuity.UpdatedAt = DateTime.UtcNow;
        context.SaveChanges();
        return continuity.Id;
    }

    public static void Dismiss(PaperbunkrDbContext context, string metronUniverseId, string verseDbUniverseId)
    {
        string? metronId = ContinuityProviderIdentity.Normalize(metronUniverseId);
        string? verseDbId = ContinuityProviderIdentity.Normalize(verseDbUniverseId);
        if (metronId is null || verseDbId is null) return;

        bool exists = context.ContinuityUniverseLinkDismissals.Any(d =>
            d.MetronUniverseId == metronId && d.VerseDbUniverseId == verseDbId);
        if (exists) return;

        context.ContinuityUniverseLinkDismissals.Add(new ContinuityUniverseLinkDismissal
        {
            MetronUniverseId = metronId,
            VerseDbUniverseId = verseDbId,
            DismissedAt = DateTime.UtcNow,
        });
        context.SaveChanges();
    }
}
