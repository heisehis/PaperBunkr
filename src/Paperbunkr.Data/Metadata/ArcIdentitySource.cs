using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.ReadingLists.Sources;

namespace Paperbunkr.Data.Metadata;

public interface IArcIdentitySource
{
    ComicProvider Provider { get; }

    Task<IReadOnlyList<ComicVineIdName>> GetIssueArcsAsync(int providerIssueId, CancellationToken cancellationToken);

    Task<string?> GetComicVineIdForArcAsync(string arcId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ArcSearchResult>> SearchArcsAsync(string query, CancellationToken cancellationToken);

    Task<IReadOnlyList<ArcIssue>> GetArcIssuesAsync(string arcId, CancellationToken cancellationToken);
}

public sealed class ProviderArcIdentitySource : IArcIdentitySource
{
    private readonly IComicVineIssueDetailsSource _issues;
    private readonly IReadingListSource _arcs;

    public ProviderArcIdentitySource(ComicProvider provider, IComicVineIssueDetailsSource issues, IReadingListSource arcs)
    {
        Provider = provider;
        _issues = issues;
        _arcs = arcs;
    }

    public ComicProvider Provider { get; }

    public static IReadOnlyDictionary<ComicProvider, IArcIdentitySource> CreateAvailable(PaperbunkrDbContext context)
    {
        var sources = new Dictionary<ComicProvider, IArcIdentitySource>();
        foreach (var provider in ComicProviderFactory.All)
        {
            var issues = ComicProviderFactory.Create(context, provider, ComicVineRequestPriority.Low);
            var arcs = ReadingListSourceRegistry.Get(context, provider == ComicProvider.Metron ? "Metron" : "ComicVine");
            if (issues is not null && arcs is not null)
            {
                sources[provider] = new ProviderArcIdentitySource(provider, issues, arcs);
            }
        }

        return sources;
    }

    public async Task<IReadOnlyList<ComicVineIdName>> GetIssueArcsAsync(int providerIssueId, CancellationToken cancellationToken)
    {
        var details = await _issues.GetIssueDetailsAsync(providerIssueId, cancellationToken).ConfigureAwait(false);
        return details?.StoryArcs ?? (IReadOnlyList<ComicVineIdName>)Array.Empty<ComicVineIdName>();
    }

    public async Task<string?> GetComicVineIdForArcAsync(string arcId, CancellationToken cancellationToken)
    {
        if (Provider != ComicProvider.Metron)
        {
            return null;
        }

        var overview = await _arcs.GetArcOverviewAsync(arcId, cancellationToken).ConfigureAwait(false);
        return overview?.ComicVineId;
    }

    public Task<IReadOnlyList<ArcSearchResult>> SearchArcsAsync(string query, CancellationToken cancellationToken) =>
        _arcs.SearchAsync(query, cancellationToken);

    public Task<IReadOnlyList<ArcIssue>> GetArcIssuesAsync(string arcId, CancellationToken cancellationToken) =>
        _arcs.GetArcIssuesInOrderAsync(arcId, cancellationToken);
}
