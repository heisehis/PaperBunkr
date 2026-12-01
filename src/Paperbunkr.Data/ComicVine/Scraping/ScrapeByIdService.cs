using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.ComicVine.Scraping;

public enum ScrapeResultKind
{
    Scraped,

    Retryable,

    Terminal,
}

public sealed record ScrapeOutcome(ScrapeResultKind Kind, string? Message, int? IssueId, IReadOnlyList<ScrapeField> Changed)
{
    public static ScrapeOutcome Success(int issueId, IReadOnlyList<ScrapeField> changed) => new(ScrapeResultKind.Scraped, null, issueId, changed);

    public static ScrapeOutcome Retry(string message) => new(ScrapeResultKind.Retryable, message, null, Array.Empty<ScrapeField>());

    public static ScrapeOutcome Terminal(string message) => new(ScrapeResultKind.Terminal, message, null, Array.Empty<ScrapeField>());
}

public sealed class ScrapeByIdService(Func<PaperbunkrDbContext> createContext, Func<ComicProvider, IComicVineIssueDetailsSource?> createSource, ScrapeFieldPolicy? policy = null)
{
    private readonly ScrapeFieldPolicy _policy = policy ?? ScrapeFieldPolicy.Default;

    public async Task<ScrapeOutcome> ScrapeAsync(int wantedIssueId, CancellationToken cancellationToken)
    {
        int? issueId;
        int comicVineIssueId;
        ComicProvider provider;
        using (var context = createContext())
        {
            var wanted = await context.WantedIssues.AsNoTracking().FirstOrDefaultAsync(w => w.Id == wantedIssueId, cancellationToken).ConfigureAwait(false);
            if (wanted is null)
            {
                return ScrapeOutcome.Terminal("This wanted issue no longer exists.");
            }

            issueId = wanted.IssueId;
            comicVineIssueId = wanted.ExternalIssueId;
            provider = wanted.Provider;
        }

        if (issueId is null)
        {
            return ScrapeOutcome.Terminal("The imported file isn't in your library, so there is nothing to add details to.");
        }

        var source = createSource(provider);
        if (source is null)
        {
            return ScrapeOutcome.Terminal(ComicProviderFactory.MissingCredentialsMessage(provider).Replace(" first.", " to add details to downloaded issues."));
        }

        ComicVineIssueDetails? details;
        try
        {
            details = await source.GetIssueDetailsAsync(comicVineIssueId, cancellationToken).ConfigureAwait(false);
        }
        catch (ComicVineException ex) when (ex.ApiStatusCode == 100)
        {
            return ScrapeOutcome.Terminal(provider == ComicProvider.Metron ? "Metron rejected your login. Check it under Preferences → Connections." : "ComicVine rejected your API key. Check it under Preferences → Connections.");
        }
        catch (ComicVineException ex)
        {
            return ScrapeOutcome.Retry(ex.Message);
        }

        if (details is null)
        {
            return ScrapeOutcome.Terminal($"{ComicProviderFactory.DisplayName(provider)} has no issue with this id (it may have been merged or removed).");
        }

        using var write = createContext();
        var issue = await write.Issues.Include(i => i.Series).FirstOrDefaultAsync(i => i.Id == issueId, cancellationToken).ConfigureAwait(false);
        if (issue is null)
        {
            return ScrapeOutcome.Terminal("The issue was removed from your library before its details could be added.");
        }

        var changed = IssueDetailsApplier.Apply(issue, details, _policy);
        if (changed.Count > 0 || issue.MetadataSource != provider)
        {
            issue.MetadataSource = provider;
            await write.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        CharacterResolver.SyncFromIssue(write, issue.Id);
        TeamResolver.SyncFromIssue(write, issue.Id);
        LocationResolver.SyncFromIssue(write, issue.Id);
        CreatorResolver.SyncFromIssue(write, issue.Id);
        PublisherResolver.SyncIssue(write, issue.Id);
        ComicMetadataExternalIdSync.SyncFromIssueDetails(write, issue.Id, provider, details);
        ContinuityMetronMatchResolver.SyncFromIssueDetails(write, issue.SeriesId, provider, details.Universes);
        if (provider == ComicProvider.Metron && source is IMetronUniverses universes)
        {
            foreach (int universeId in details.Universes.Where(universe => universe.ExternalId is > 0)
                         .Select(universe => universe.ExternalId!.Value).Distinct())
            {
                try
                {
                    await ContinuityMetronMatchResolver.RefreshUniverseDetailsAsync(write, universes, universeId, cancellationToken).ConfigureAwait(false);
                }
                catch (ComicVineException)
                {
                }
            }
        }
        IssueVariantCoverSync.SyncFromIssueDetails(write, issue.Id, details.Variants);

        return ScrapeOutcome.Success(issue.Id, changed);
    }
}
