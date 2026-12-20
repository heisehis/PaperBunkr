namespace Paperbunkr.Data.ComicVine.Scraping;

public sealed record ComicVineVolumeSearchResult(int Id, string Name, string? StartYear, string? Publisher, int? CountOfIssues, string? ImageUrl, string? Status = null, string? Description = null, int? EndYear = null);

public sealed record ComicVineVolumeDetails(int Id, string Name, string? StartYear, string? Publisher, int? CountOfIssues, string? ImageUrl, string? Status = null, string? Description = null);

public sealed record ComicVineIssueSummary(int Id, string? IssueNumber, string? Name, string? ImageUrl, string? CoverHash = null)
{
    public IReadOnlyList<string> AlternateCoverUrls { get; init; } = Array.Empty<string>();
}

public enum ComicVineIssueReviewOutcome
{
    Confirmed,
    Skipped,
    WentBack,
}

public sealed record ComicVineIssueReviewResult(ComicVineIssueReviewOutcome Outcome, ComicVineIssueSummary? Issue)
{
    public static readonly ComicVineIssueReviewResult Skipped = new(ComicVineIssueReviewOutcome.Skipped, null);
    public static readonly ComicVineIssueReviewResult WentBack = new(ComicVineIssueReviewOutcome.WentBack, null);

    public static ComicVineIssueReviewResult Confirmed(ComicVineIssueSummary issue) => new(ComicVineIssueReviewOutcome.Confirmed, issue);
}

public interface IScrapeIssueFirstSearch
{
    Task<IReadOnlyList<ComicVineVolumeSearchResult>> FindSeriesByIssueAsync(string seriesName, string issueNumber, int? year, CancellationToken cancellationToken = default);
}

public interface IScrapeIsbnIssueLookup
{
    Task<IReadOnlyList<ComicIssueHit>> FindIssuesByIsbnAsync(string isbn, CancellationToken cancellationToken = default);
}

public interface IScrapeIdentifierSeriesSearch
{
    Task<ScrapeIdentifierSearchResult> FindSeriesByIdentifiersAsync(
        string? linkedIssueId, string? upc, string? isbn, CancellationToken cancellationToken = default);
}

public sealed record ScrapeIdentifierSearchResult(IReadOnlyList<ComicVineVolumeSearchResult> Series, bool IsAmbiguous);

public interface IScrapeComicVine
{
    Task<IReadOnlyList<ComicVineVolumeSearchResult>> SearchVolumesAsync(string query, int page = 1, CancellationToken cancellationToken = default);

    Task<ComicVineVolumeDetails?> GetVolumeDetailsAsync(int volumeId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ComicVineIssueSummary>> SearchIssuesAsync(int volumeId, int page = 1, CancellationToken cancellationToken = default);

    Task<ComicVineIssueDetails?> GetIssueDetailsAsync(int issueId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StoryArcIssue>> GetStoryArcIssuesAsync(int storyArcId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StoryArcIssue>>(Array.Empty<StoryArcIssue>());
}

public interface IStoryArcSource
{
    Task<IReadOnlyList<StoryArcIssue>> GetStoryArcIssuesAsync(int storyArcId, CancellationToken cancellationToken);
}

public sealed class ScrapeComicVineAdapter(IComicVineClient client, IComicVineIssueDetailsSource details, Caching.ProviderCache? cache = null, bool searchVolumesFirst = false)
    : IScrapeComicVine, IScrapeIssueFirstSearch, IComicIssueLookup, Metadata.IMetronUniverses
{
    public async Task<IReadOnlyList<ComicVineVolumeSearchResult>> FindSeriesByIssueAsync(string seriesName, string issueNumber, int? year, CancellationToken cancellationToken = default)
    {
        if (!searchVolumesFirst || client is not IIssueFirstSeriesSearch byIssue || string.IsNullOrWhiteSpace(seriesName) || string.IsNullOrWhiteSpace(issueNumber))
        {
            return Array.Empty<ComicVineVolumeSearchResult>();
        }

        string key = $"issue|{seriesName.Trim().ToLowerInvariant()}|{issueNumber.Trim()}|{year}";
        return await CachedAsync<List<ComicVineVolumeSearchResult>>(Caching.ProviderCacheKind.SeriesSearch, key, async () =>
        {
            IReadOnlyList<ComicVineVolume> found = await byIssue.FindSeriesByIssueAsync(seriesName, issueNumber.Trim(), year, cancellationToken).ConfigureAwait(false);
            if (_cacheProvider == nameof(Entities.ComicProvider.ComicVine))
            {
                found = await FillDegradedAsync(found, cancellationToken).ConfigureAwait(false);
            }

            return found.Select(v => new ComicVineVolumeSearchResult(v.Id, v.Name, v.StartYear?.ToString(System.Globalization.CultureInfo.InvariantCulture), v.Publisher,
                v.CountOfIssues > 0 ? v.CountOfIssues : null, v.ImageUrl, v.Status, v.Description, v.EndYear)).ToList();
        }).ConfigureAwait(false);
    }

    private readonly string _cacheProvider = (client as IComicProvider)?.Kind.ToString() ?? client.GetType().Name;

    internal static IReadOnlyList<string> NameVariants(string query)
    {
        var variants = new List<string>();
        void Add(string candidate)
        {
            string trimmed = candidate.Trim(' ', ':', '-', '–');
            if (trimmed.Length >= 2 && !variants.Contains(trimmed, StringComparer.OrdinalIgnoreCase))
            {
                variants.Add(trimmed);
            }
        }

        string withoutThe = System.Text.RegularExpressions.Regex.Replace(query.Trim(), @"^the\s+", string.Empty, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        Add(query);
        Add(withoutThe);
        int colon = withoutThe.IndexOf(':');
        if (colon > 0)
        {
            Add(withoutThe[..colon]);
            Add(withoutThe[(colon + 1)..]);
        }

        return variants;
    }

    private async Task<IReadOnlyList<ComicVineVolume>> FillDegradedAsync(IReadOnlyList<ComicVineVolume> volumes, CancellationToken cancellationToken)
    {
        const int Fill = 5;
        if (volumes.Count == 0 || volumes.Any(v => v.Publisher is not null || v.CountOfIssues > 0))
        {
            return volumes;
        }

        var filled = volumes.ToList();
        for (int i = 0; i < Math.Min(Fill, filled.Count); i++)
        {
            try
            {
                if (await client.GetVolumeAsync(filled[i].Id, cancellationToken).ConfigureAwait(false) is { } full)
                {
                    filled[i] = full with { Description = full.Description ?? filled[i].Description };
                }
            }
            catch (ComicVineException)
            {
                break;
            }
        }

        return filled;
    }

    private static bool LooksDegraded(List<ComicVineVolumeSearchResult> results) =>
        results.Count > 0 && results.All(r => r.Publisher is null && (r.CountOfIssues ?? 0) == 0);

    private async Task<T> CachedAsync<T>(Caching.ProviderCacheKind kind, string key, Func<Task<T>> fetch, Func<T, bool>? keep = null)
        where T : class
    {
        if (cache is null)
        {
            return await fetch().ConfigureAwait(false);
        }

        if (cache.TryGet<T>(_cacheProvider, kind, key, out var hit) && hit is not null)
        {
            return hit;
        }

        try
        {
            var fresh = await fetch().ConfigureAwait(false);
            if (keep is null || keep(fresh))
            {
                cache.Set(_cacheProvider, kind, key, fresh);
            }

            return fresh;
        }
        catch (ComicVineException ex) when (ex.ApiStatusCode == 107 && cache.TryGetStale<T>(_cacheProvider, kind, key, out var stale) && stale is not null)
        {
            return stale;
        }
    }

    public Task<IReadOnlyList<Metadata.MetronUniverseInfo>> SearchUniversesAsync(string query, CancellationToken cancellationToken) =>
        client is Metadata.IMetronUniverses source
            ? source.SearchUniversesAsync(query, cancellationToken)
            : Task.FromResult<IReadOnlyList<Metadata.MetronUniverseInfo>>(Array.Empty<Metadata.MetronUniverseInfo>());

    public Task<Metadata.MetronUniverseInfo?> GetUniverseAsync(int universeId, CancellationToken cancellationToken) =>
        client is Metadata.IMetronUniverses source
            ? source.GetUniverseAsync(universeId, cancellationToken)
            : Task.FromResult<Metadata.MetronUniverseInfo?>(null);

    public Task<IReadOnlyList<ComicIssueHit>> FindIssuesByComicVineIdAsync(int comicVineIssueId, CancellationToken cancellationToken) =>
        client is IComicIssueLookup lookup
            ? lookup.FindIssuesByComicVineIdAsync(comicVineIssueId, cancellationToken)
            : Task.FromResult<IReadOnlyList<ComicIssueHit>>(Array.Empty<ComicIssueHit>());

    public Task<IReadOnlyList<ComicIssueHit>> FindIssuesByUpcAsync(string upc, CancellationToken cancellationToken) =>
        client is IComicIssueLookup lookup
            ? lookup.FindIssuesByUpcAsync(upc, cancellationToken)
            : Task.FromResult<IReadOnlyList<ComicIssueHit>>(Array.Empty<ComicIssueHit>());

    public async Task<IReadOnlyList<ComicVineVolumeSearchResult>> SearchVolumesAsync(string query, int page = 1, CancellationToken cancellationToken = default)
    {
        if (page > 1)
        {
            return Array.Empty<ComicVineVolumeSearchResult>();
        }

        return await CachedAsync<List<ComicVineVolumeSearchResult>>(Caching.ProviderCacheKind.SeriesSearch, "v4|" + query.Trim().ToLowerInvariant(), async () =>
        {
            IReadOnlyList<ComicVineVolume> volumes = Array.Empty<ComicVineVolume>();
            bool byNameFirst = searchVolumesFirst && _cacheProvider == nameof(Entities.ComicProvider.ComicVine) && client is IComicVineVolumeSearch;
            if (byNameFirst)
            {
                foreach (string variant in NameVariants(query))
                {
                    volumes = client is ComicVineClient comicVine
                        ? await comicVine.SearchVolumesBothEndsAsync(variant, 200, cancellationToken).ConfigureAwait(false)
                        : await ((IComicVineVolumeSearch)client).SearchVolumesAsync(variant, 200, cancellationToken).ConfigureAwait(false);
                    if (volumes.Count > 0)
                    {
                        break;
                    }
                }
            }

            bool searchedMetronByName = false;
            if (volumes.Count == 0 && searchVolumesFirst && _cacheProvider == nameof(Entities.ComicProvider.Metron) && client is IComicVineVolumeSearch metronByName)
            {
                searchedMetronByName = true;
                var variants = NameVariants(query);
                var parts = new List<ComicVineVolume>();
                var seen = new HashSet<int>();
                for (int i = 0; i < variants.Count; i++)
                {
                    IReadOnlyList<ComicVineVolume> found = await metronByName.SearchVolumesAsync(variants[i], 100, cancellationToken).ConfigureAwait(false);
                    parts.AddRange(found.Where(v => seen.Add(v.Id)));
                    if (i == 0 && parts.Count > 0)
                    {
                        break;
                    }
                }

                volumes = parts;
            }

            if (volumes.Count == 0 && !searchedMetronByName)
            {
                volumes = await client.SearchVolumesFuzzyAsync(query, cancellationToken).ConfigureAwait(false);
                if (byNameFirst)
                {
                    volumes = await FillDegradedAsync(volumes, cancellationToken).ConfigureAwait(false);
                }
            }

            return volumes.Select(v => new ComicVineVolumeSearchResult(v.Id, v.Name, v.StartYear?.ToString(System.Globalization.CultureInfo.InvariantCulture), v.Publisher, v.CountOfIssues, v.ImageUrl, v.Status, v.Description, v.EndYear)).ToList();
        }, keep: results => results.Count > 0 && !LooksDegraded(results)).ConfigureAwait(false);
    }

    public Task<IReadOnlyList<StoryArcIssue>> GetStoryArcIssuesAsync(int storyArcId, CancellationToken cancellationToken = default) =>
        client is IStoryArcSource source
            ? source.GetStoryArcIssuesAsync(storyArcId, cancellationToken)
            : Task.FromResult<IReadOnlyList<StoryArcIssue>>(Array.Empty<StoryArcIssue>());

    public async Task<ComicVineVolumeDetails?> GetVolumeDetailsAsync(int volumeId, CancellationToken cancellationToken = default)
    {
        var found = await CachedAsync<ComicVineVolumeDetails[]>(Caching.ProviderCacheKind.VolumeDetails, volumeId.ToString(System.Globalization.CultureInfo.InvariantCulture), async () =>
        {
            var v = await client.GetVolumeAsync(volumeId, cancellationToken).ConfigureAwait(false);
            return v is null
                ? Array.Empty<ComicVineVolumeDetails>()
                : new[] { new ComicVineVolumeDetails(v.Id, v.Name, v.StartYear?.ToString(System.Globalization.CultureInfo.InvariantCulture), v.Publisher, v.CountOfIssues, v.ImageUrl, v.Status, v.Description) };
        }).ConfigureAwait(false);
        return found.FirstOrDefault();
    }

    public async Task<IReadOnlyList<ComicVineIssueSummary>> SearchIssuesAsync(int volumeId, int page = 1, CancellationToken cancellationToken = default)
    {
        if (page > 1)
        {
            return Array.Empty<ComicVineIssueSummary>();
        }

        return await CachedAsync<List<ComicVineIssueSummary>>(Caching.ProviderCacheKind.VolumeIssueList, $"covers-v1|{volumeId}", async () =>
        {
            var issues = await client.GetVolumeIssuesAsync(volumeId, cancellationToken).ConfigureAwait(false);
            return issues.Select(i => new ComicVineIssueSummary(i.Id, i.IssueNumber, i.Name, i.ImageUrl, i.CoverHash)
            {
                AlternateCoverUrls = i.AlternateCoverUrls,
            }).ToList();
        }).ConfigureAwait(false);
    }

    public async Task<ComicVineIssueDetails?> GetIssueDetailsAsync(int issueId, CancellationToken cancellationToken = default)
    {
        var found = await CachedAsync<ComicVineIssueDetails[]>(Caching.ProviderCacheKind.IssueDetails, $"covers-v1|{issueId}", async () =>
        {
            var d = await details.GetIssueDetailsAsync(issueId, cancellationToken).ConfigureAwait(false);
            return d is null ? Array.Empty<ComicVineIssueDetails>() : new[] { d };
        }).ConfigureAwait(false);
        return found.FirstOrDefault();
    }
}
