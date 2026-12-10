using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Acquisition;

public static class ReleasePriceFetcher
{
    public const int MaxPerRun = 40;

    public static async Task<int> FetchAsync(PaperbunkrDbContext context, IPullListSource source, DateTime from, DateTime to, CancellationToken cancellationToken,
        int maxLookups = MaxPerRun)
    {
        if (source.Kind != ComicProvider.Metron)
        {
            return 0;
        }

        var membership = PullMembership.Load(context, source.Kind);
        var due = context.PullListReleases
            .Where(r => r.Provider == source.Kind && r.PriceFetchedAt == null && r.StoreDate >= from.Date && r.StoreDate <= to.Date)
            .OrderBy(r => r.StoreDate)
            .AsEnumerable()
            .Where(membership.IsOnPull)
            .Take(maxLookups)
            .ToList();

        int priced = 0;
        foreach (var release in due)
        {
            cancellationToken.ThrowIfCancellationRequested();
            PullListIssuePrice? price;
            try
            {
                price = await source.GetIssuePriceAsync(release.ExternalIssueId, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is ComicVineException or HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
            {
                break;
            }

            release.Price = price?.Amount;
            release.PriceCurrency = price?.Currency;
            release.PriceFetchedAt = DateTime.UtcNow;
            context.SaveChanges();
            if (price is not null)
            {
                priced++;
            }
        }

        return priced;
    }
}
