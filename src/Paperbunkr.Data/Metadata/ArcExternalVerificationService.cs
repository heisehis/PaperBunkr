using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.ReadingLists.Sources;

namespace Paperbunkr.Data.Metadata;

internal static class ArcExternalVerificationService
{
    private const int MaxCandidatesPerRun = 15;

    private static readonly TimeSpan NegativeCacheTtl = TimeSpan.FromDays(30);

    public static Task<IReadOnlyList<StoryEventCandidate>> VerifyAsync(
        PaperbunkrDbContext context,
        IReadOnlyList<StoryEventCandidate> candidates,
        CancellationToken cancellationToken) =>
        VerifyAsync(context, candidates, ReadingListSourceRegistry.Get(context, "ComicVine"), ReadingListSourceRegistry.Get(context, "Metron"), cancellationToken);

    internal static async Task<IReadOnlyList<StoryEventCandidate>> VerifyAsync(
        PaperbunkrDbContext context,
        IReadOnlyList<StoryEventCandidate> candidates,
        IReadingListSource? comicVine,
        IReadingListSource? metron,
        CancellationToken cancellationToken)
    {
        if (comicVine is null && metron is null)
        {
            return candidates;
        }

        DateTime cacheHorizon = DateTime.UtcNow - NegativeCacheTtl;
        var negativeCache = context.StoryEventVerificationNegativeCaches
            .Where(c => c.CheckedAt >= cacheHorizon)
            .Select(c => new { c.ArcName, c.Publisher, c.Source })
            .AsEnumerable()
            .Select(c => (c.ArcName, c.Publisher, c.Source))
            .ToHashSet();

        var prioritized = candidates.OrderByDescending(c => c.Members.Count).Take(MaxCandidatesPerRun).ToList();
        var byKey = candidates.ToDictionary(c => (c.ArcName, c.Publisher));

        foreach (var candidate in prioritized)
        {
            var verified = await VerifyOneAsync(context, candidate, comicVine, metron, negativeCache, cancellationToken).ConfigureAwait(false);
            byKey[(candidate.ArcName, candidate.Publisher)] = verified;
        }

        return candidates.Select(c => byKey[(c.ArcName, c.Publisher)]).ToList();
    }

    private static async Task<StoryEventCandidate> VerifyOneAsync(
        PaperbunkrDbContext context,
        StoryEventCandidate candidate,
        IReadingListSource? comicVine,
        IReadingListSource? metron,
        HashSet<(string ArcName, string Publisher, ArcVerificationSource Source)> negativeCache,
        CancellationToken cancellationToken)
    {
        if (comicVine is not null && !negativeCache.Contains((candidate.ArcName, candidate.Publisher, ArcVerificationSource.ComicVine)))
        {
            var upgraded = await TryVerifyAgainstSourceAsync(context, candidate, comicVine, ArcVerificationSource.ComicVine, cancellationToken).ConfigureAwait(false);
            if (upgraded is not null)
            {
                return upgraded;
            }
        }

        if (metron is not null && !negativeCache.Contains((candidate.ArcName, candidate.Publisher, ArcVerificationSource.Metron)))
        {
            var upgraded = await TryVerifyAgainstSourceAsync(context, candidate, metron, ArcVerificationSource.Metron, cancellationToken).ConfigureAwait(false);
            if (upgraded is not null)
            {
                return upgraded;
            }
        }

        return candidate;
    }

    private static async Task<StoryEventCandidate?> TryVerifyAgainstSourceAsync(
        PaperbunkrDbContext context,
        StoryEventCandidate candidate,
        IReadingListSource source,
        ArcVerificationSource sourceKind,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ArcSearchResult> results;
        try
        {
            results = await source.SearchAsync(candidate.ArcName, cancellationToken).ConfigureAwait(false);
        }
        catch (ReadingListSourceException)
        {
            return null;
        }

        var memberIds = candidate.Members.Select(m => m.Issue.Id).ToList();
        var candidateSeries = context.Issues.Where(i => memberIds.Contains(i.Id)).Select(i => i.Series!.Name)
            .AsEnumerable().OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var candidateKeys = EventNameKeys.For(candidate.ArcName, candidateSeries);
        var match = results.FirstOrDefault(r => string.Equals(r.Name.Trim(), candidate.ArcName, StringComparison.OrdinalIgnoreCase))
            ?? results.FirstOrDefault(r => EventNameKeys.For(r.Name, candidateSeries).Overlaps(candidateKeys));
        if (match is null)
        {
            RecordNegativeCache(context, candidate, sourceKind);
            return null;
        }

        IReadOnlyList<ArcIssue> orderedIssues;
        try
        {
            orderedIssues = await source.GetArcIssuesInOrderAsync(match.Id, cancellationToken).ConfigureAwait(false);
        }
        catch (ReadingListSourceException)
        {
            return null;
        }

        var externalNumbers = orderedIssues
            .Select((issue, index) => (issue.Number.Trim(), Index: index))
            .GroupBy(x => x.Item1, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Index, StringComparer.OrdinalIgnoreCase);

        int matchedCount = candidate.Members.Count(m => externalNumbers.ContainsKey((m.Issue.Number ?? string.Empty).Trim()));
        if (matchedCount < Math.Max(1, candidate.Members.Count / 2))
        {
            return null;
        }

        var reordered = candidate.Members
            .OrderBy(m => externalNumbers.TryGetValue((m.Issue.Number ?? string.Empty).Trim(), out int idx) ? idx : int.MaxValue)
            .ThenBy(m => m.Issue.Year ?? int.MaxValue)
            .Select((m, i) => m with { Position = i })
            .ToList();

        string reason = $"{candidate.Reason} · verified against {source.DisplayName} ({matchedCount}/{candidate.Members.Count} issues matched)";

        return candidate with
        {
            Members = reordered,
            Strength = FormatSignalStrength.Strong,
            Reason = reason,
            ComicVineArcId = sourceKind == ArcVerificationSource.ComicVine ? match.Id : candidate.ComicVineArcId,
            MetronArcId = sourceKind == ArcVerificationSource.Metron ? match.Id : candidate.MetronArcId,
        };
    }

    private static void RecordNegativeCache(PaperbunkrDbContext context, StoryEventCandidate candidate, ArcVerificationSource source)
    {
        bool already = context.StoryEventVerificationNegativeCaches.Any(c =>
            c.ArcName == candidate.ArcName && c.Publisher == candidate.Publisher && c.Source == source);
        if (already)
        {
            return;
        }

        context.StoryEventVerificationNegativeCaches.Add(new StoryEventVerificationNegativeCache
        {
            ArcName = candidate.ArcName,
            Publisher = candidate.Publisher,
            Source = source,
        });
        context.SaveChanges();
    }
}
