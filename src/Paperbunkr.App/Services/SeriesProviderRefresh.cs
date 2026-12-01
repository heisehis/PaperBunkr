using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Services;

public static class SeriesProviderRefresh
{
    private static IMetadataProvider? ProviderFor(ExternalMetadataProvider provider) => provider switch
    {
        ExternalMetadataProvider.AniList => new AniListMetadataProvider(AniListHttpClient.Shared),
        ExternalMetadataProvider.MangaBaka => MangaBakaMetadataProvider.Shared,
        ExternalMetadataProvider.MangaDex => MangaDexMetadataProvider.Shared,
        _ => null,
    };

    public static bool CanRefresh(PaperbunkrDbContext context, int seriesId) =>
        ExternalMetadataResolver.GetExternalIds(context, seriesId).Any(link => ProviderFor(link.Provider) is not null);

    public static async Task<string> RefreshAsync(Func<PaperbunkrDbContext> contextFactory, int seriesId, CancellationToken cancellationToken)
    {
        using var context = contextFactory();
        int refreshed = 0;
        foreach (var link in ExternalMetadataResolver.GetExternalIds(context, seriesId))
        {
            if (ProviderFor(link.Provider) is not { } provider)
            {
                continue;
            }

            cancellationToken.ThrowIfCancellationRequested();
            await MetadataLinkResolver.RefreshRelationsAsync(provider, context, seriesId, link.ExternalId, cancellationToken).ConfigureAwait(false);
            refreshed++;
        }

        return refreshed == 1 ? "Refreshed from 1 provider." : $"Refreshed from {refreshed} providers.";
    }
}
