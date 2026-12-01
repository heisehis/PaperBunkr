using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.ComicVine.Scraping;

public static class ComicProviderAdopt
{
    public static async Task<ScrapeOutcome> AdoptAsync(
        Func<PaperbunkrDbContext> createContext,
        Func<ComicProvider, IComicVineIssueDetailsSource?> createSource,
        int issueId,
        int metronIssueId,
        int? comicVineIssueId,
        CancellationToken cancellationToken)
    {
        var metronSource = createSource(ComicProvider.Metron);
        if (metronSource is null)
        {
            return ScrapeOutcome.Terminal(ComicProviderFactory.MissingCredentialsMessage(ComicProvider.Metron));
        }

        ComicVineIssueDetails? metronDetails;
        try
        {
            metronDetails = await metronSource.GetIssueDetailsAsync(metronIssueId, cancellationToken).ConfigureAwait(false);
        }
        catch (ComicVineException ex) when (ex.ApiStatusCode == 100)
        {
            return ScrapeOutcome.Terminal("Metron rejected your login. Check it under Preferences → Connections.");
        }
        catch (ComicVineException ex)
        {
            return ScrapeOutcome.Retry(ex.Message);
        }

        if (metronDetails is null)
        {
            return ScrapeOutcome.Terminal("Metron has no issue with this id (it may have been merged or removed).");
        }

        ComicVineIssueDetails? comicVineDetails = null;
        if (comicVineIssueId is int cvId)
        {
            var comicVineSource = createSource(ComicProvider.ComicVine);
            if (comicVineSource is not null)
            {
                try
                {
                    comicVineDetails = await comicVineSource.GetIssueDetailsAsync(cvId, cancellationToken).ConfigureAwait(false);
                }
                catch (ComicVineException)
                {
                }
            }
        }

        using var context = createContext();
        var changed = ComicProviderMerge.MergeIssue(context, issueId, metronDetails, comicVineDetails);
        if (metronSource is IMetronUniverses universes)
        {
            foreach (int universeId in metronDetails.Universes.Where(universe => universe.ExternalId is > 0)
                         .Select(universe => universe.ExternalId!.Value).Distinct())
            {
                try
                {
                    await ContinuityMetronMatchResolver.RefreshUniverseDetailsAsync(context, universes, universeId, cancellationToken).ConfigureAwait(false);
                }
                catch (ComicVineException)
                {
                }
            }
        }
        return ScrapeOutcome.Success(issueId, changed);
    }
}
