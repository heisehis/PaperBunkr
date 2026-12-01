using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata.Manga;

namespace Paperbunkr.Data.Metadata;

public sealed record CommunityBackfillResult(int Total, int Stored, int NoScore, bool StoppedEarly);

public static class CommunityRatingBackfillService
{
    private static readonly ExternalMetadataProvider[] RatingProviders =
        { ExternalMetadataProvider.AniList, ExternalMetadataProvider.MangaBaka, ExternalMetadataProvider.MangaDex };

    public static IReadOnlyList<(int SeriesId, ExternalMetadataProvider Provider, string ExternalId)> Candidates(PaperbunkrDbContext context)
    {
        var ratedIds = context.Series.Where(s => s.Rating != null && s.Rating > 0).Select(s => s.Id).ToList().ToHashSet();
        if (ratedIds.Count == 0)
        {
            return Array.Empty<(int, ExternalMetadataProvider, string)>();
        }

        var have = context.ExternalRatings.Select(r => new { r.SeriesId, r.Provider }).ToList()
            .Select(r => (r.SeriesId, r.Provider)).ToHashSet();
        return context.ExternalMediaIds
            .Where(e => RatingProviders.Contains(e.Provider))
            .Select(e => new { e.SeriesId, e.Provider, e.ExternalId })
            .ToList()
            .Where(e => ratedIds.Contains(e.SeriesId) && !have.Contains((e.SeriesId, e.Provider)))
            .OrderBy(e => e.SeriesId)
            .Select(e => (e.SeriesId, e.Provider, e.ExternalId))
            .ToList();
    }

    public static async Task<CommunityBackfillResult> RunAsync(
        Func<PaperbunkrDbContext> contextFactory,
        Func<ExternalMetadataProvider, IMetadataProvider?> providerFor,
        IProgress<(int Done, int Total)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        List<(int SeriesId, ExternalMetadataProvider Provider, string ExternalId)> candidates;
        using (var context = contextFactory())
        {
            candidates = Candidates(context).ToList();
        }

        int done = 0, stored = 0, noScore = 0;
        progress?.Report((0, candidates.Count));
        foreach (var (seriesId, providerKey, externalId) in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var provider = providerFor(providerKey);
            if (provider is not null)
            {
                ExternalMediaMetadata? metadata;
                try
                {
                    metadata = await provider.GetAsync(externalId, cancellationToken).ConfigureAwait(false);
                }
                catch (MetadataProviderUnavailableException)
                {
                    return new CommunityBackfillResult(candidates.Count, stored, noScore, StoppedEarly: true);
                }

                using var context = contextFactory();
                if (metadata is not null && MangaProviderApply.StoreRating(context, seriesId, metadata, providerKey))
                {
                    context.SaveChanges();
                    stored++;
                }
                else
                {
                    noScore++;
                }
            }

            progress?.Report((++done, candidates.Count));
        }

        return new CommunityBackfillResult(candidates.Count, stored, noScore, StoppedEarly: false);
    }
}
