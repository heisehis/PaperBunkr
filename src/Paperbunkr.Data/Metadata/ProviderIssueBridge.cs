using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public interface IProviderBridgeSource
{
    Task<IReadOnlyList<ComicIssueHit>> FindByUpcAsync(string upc, CancellationToken cancellationToken);

    Task<IReadOnlyList<ComicIssueHit>> FindByIsbnAsync(string isbn, CancellationToken cancellationToken);

    Task<IReadOnlyList<ComicIssueHit>> FindByNumberAsync(int metronSeriesId, string number, CancellationToken cancellationToken);

    Task<ComicVineIssueDetails?> GetIssueDetailsAsync(int issueId, CancellationToken cancellationToken);
}

public sealed class MetronBridgeSource(MetronClient client) : IProviderBridgeSource
{
    public Task<IReadOnlyList<ComicIssueHit>> FindByUpcAsync(string upc, CancellationToken cancellationToken) =>
        client.FindIssuesByUpcAsync(upc, cancellationToken);

    public Task<IReadOnlyList<ComicIssueHit>> FindByIsbnAsync(string isbn, CancellationToken cancellationToken) =>
        client.FindIssuesByIsbnAsync(isbn, cancellationToken);

    public Task<IReadOnlyList<ComicIssueHit>> FindByNumberAsync(int metronSeriesId, string number, CancellationToken cancellationToken) =>
        client.FindIssuesBySeriesNumberAsync(metronSeriesId, number, cancellationToken);

    public Task<ComicVineIssueDetails?> GetIssueDetailsAsync(int issueId, CancellationToken cancellationToken) =>
        client.GetIssueDetailsAsync(issueId, cancellationToken);
}

public enum ProviderBridgeOutcome
{
    Linked,
    AlreadyLinked,
    NotApplicable,
    NoBarcode,
    NoMatch,
    Ambiguous,
    Mismatch,
    SeriesConflict,
    Unavailable,
}

public sealed record ProviderBridgeResult(ProviderBridgeOutcome Outcome, int? MetronIssueId = null, int? MetronSeriesId = null, bool BySeriesNumber = false)
{
    public bool Linked => Outcome is ProviderBridgeOutcome.Linked or ProviderBridgeOutcome.SeriesConflict;
}

public static class ProviderIssueBridge
{
    public static async Task<ProviderBridgeResult> LinkVerseDbIssueToMetronAsync(
        PaperbunkrDbContext context,
        int issueId,
        IProviderBridgeSource source,
        CancellationToken cancellationToken)
    {
        var issue = context.Issues.AsNoTracking().Include(i => i.MetadataProposals).FirstOrDefault(i => i.Id == issueId);
        if (issue is null) return new ProviderBridgeResult(ProviderBridgeOutcome.NotApplicable);

        var ids = context.ComicMetadataExternalIds.AsNoTracking()
            .Where(e => e.EntityKind == ComicMetadataEntityKind.Issue && e.EntityId == issueId)
            .Select(e => e.Provider)
            .ToList();
        if (!ids.Contains(ComicProvider.VerseDB)) return new ProviderBridgeResult(ProviderBridgeOutcome.NotApplicable);
        if (ids.Contains(ComicProvider.Metron)) return new ProviderBridgeResult(ProviderBridgeOutcome.AlreadyLinked);

        string? upc = BarcodeMatch.IsUsableUpc(issue.Upc) ? BarcodeMatch.Digits(issue.Upc) : null;
        string? isbn = BarcodeMatch.NormalizeIsbn(issue.ISBN);
        string? number = issue.EffectiveNumber();
        int knownSeries = context.ComicMetadataExternalIds.AsNoTracking()
            .Where(e => e.EntityKind == ComicMetadataEntityKind.Series && e.EntityId == issue.SeriesId && e.Provider == ComicProvider.Metron)
            .Select(e => e.ExternalId)
            .AsEnumerable()
            .Select(value => int.TryParse(value, out int parsed) ? parsed : 0)
            .FirstOrDefault();
        bool canUseNumber = knownSeries > 0 && !string.IsNullOrWhiteSpace(number);
        if (upc is null && isbn is null && !canUseNumber) return new ProviderBridgeResult(ProviderBridgeOutcome.NoBarcode);

        IReadOnlyList<ComicIssueHit> hits = Array.Empty<ComicIssueHit>();
        ComicVineIssueDetails? details = null;
        ComicIssueHit? hit = null;
        bool byNumber = false;
        bool mismatched = false;
        try
        {
            if (upc is not null)
            {
                hits = await source.FindByUpcAsync(upc, cancellationToken).ConfigureAwait(false);
            }

            if (hits.Count == 0 && isbn is not null)
            {
                hits = await source.FindByIsbnAsync(isbn, cancellationToken).ConfigureAwait(false);
            }

            if (hits.Count > 1) return new ProviderBridgeResult(ProviderBridgeOutcome.Ambiguous);

            if (hits.Count == 1)
            {
                details = await source.GetIssueDetailsAsync(hits[0].IssueId, cancellationToken).ConfigureAwait(false);
                if (details is not null && BarcodeMatch.Matches(upc, isbn, details.Upc, details.Isbn))
                {
                    hit = hits[0];
                }
                else
                {
                    mismatched = true;
                }
            }

            if (hit is null && canUseNumber)
            {
                var numbered = await source.FindByNumberAsync(knownSeries, number!, cancellationToken).ConfigureAwait(false);
                if (numbered.Count > 1) return new ProviderBridgeResult(ProviderBridgeOutcome.Ambiguous);
                if (numbered.Count == 1)
                {
                    var candidate = await source.GetIssueDetailsAsync(numbered[0].IssueId, cancellationToken).ConfigureAwait(false);
                    if (candidate is not null && NumberAgrees(issue, number!, upc, knownSeries, candidate))
                    {
                        (hit, details, byNumber) = (numbered[0], candidate, true);
                    }
                    else
                    {
                        mismatched = true;
                    }
                }
            }
        }
        catch (ComicVineException)
        {
            return new ProviderBridgeResult(ProviderBridgeOutcome.Unavailable);
        }

        if (hit is null || details is null)
        {
            return new ProviderBridgeResult(mismatched ? ProviderBridgeOutcome.Mismatch : ProviderBridgeOutcome.NoMatch);
        }

        var local = context.Issues.FirstOrDefault(i => i.Id == issueId);
        if (local is null) return new ProviderBridgeResult(ProviderBridgeOutcome.NotApplicable);

        bool issueOwnedElsewhere = context.ComicMetadataExternalIds.Any(e =>
            e.EntityKind == ComicMetadataEntityKind.Issue
            && e.Provider == ComicProvider.Metron
            && e.ExternalId == hit.IssueId.ToString(System.Globalization.CultureInfo.InvariantCulture)
            && e.EntityId != issueId);
        if (issueOwnedElsewhere) return new ProviderBridgeResult(ProviderBridgeOutcome.Ambiguous);

        ComicMetadataExternalIdSync.AttachEntityId(context, ComicMetadataEntityKind.Issue, ComicProvider.Metron, issueId, hit.IssueId);
        IssueUniverseEvidenceSync.SyncFromIssueDetails(context, issueId, ComicProvider.Metron, details.Universes);
        IssueProviderStoryArcEvidenceSync.SyncFromIssueDetails(context, issueId, ComicProvider.Metron, details.StoryArcs);
        ContinuityMetronMatchResolver.SyncFromIssueDetails(context, local.SeriesId, ComicProvider.Metron, details.Universes);

        var outcome = ProviderBridgeOutcome.Linked;
        int metronSeriesId = hit.SeriesId > 0 ? hit.SeriesId : details.VolumeId;
        if (metronSeriesId > 0)
        {
            outcome = LinkSeries(context, local.SeriesId, metronSeriesId);
        }

        return new ProviderBridgeResult(outcome, hit.IssueId, metronSeriesId > 0 ? metronSeriesId : null, byNumber);
    }

    private static bool NumberAgrees(Issue issue, string number, string? upc, int metronSeriesId, ComicVineIssueDetails candidate)
    {
        if (candidate.VolumeId != metronSeriesId || !IssueNumbers.Equal(candidate.IssueNumber, number)) return false;

        string? remote = BarcodeMatch.Digits(candidate.Upc);
        if (upc is not null && remote is { Length: >= 12 } && !string.Equals(upc[..12], remote[..12], StringComparison.Ordinal)) return false;

        return issue.EffectiveYear() is not int year || candidate.PublishedDate.Year is not int published || Math.Abs(year - published) <= 1;
    }

    private static ProviderBridgeOutcome LinkSeries(PaperbunkrDbContext context, int localSeriesId, int metronSeriesId)
    {
        string text = metronSeriesId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var own = context.ComicMetadataExternalIds.FirstOrDefault(e =>
            e.EntityKind == ComicMetadataEntityKind.Series && e.EntityId == localSeriesId && e.Provider == ComicProvider.Metron);
        if (own is not null)
        {
            return own.ExternalId == text ? ProviderBridgeOutcome.Linked : ProviderBridgeOutcome.SeriesConflict;
        }

        bool ownedElsewhere = context.ComicMetadataExternalIds.Any(e =>
            e.EntityKind == ComicMetadataEntityKind.Series && e.Provider == ComicProvider.Metron && e.ExternalId == text);
        if (ownedElsewhere) return ProviderBridgeOutcome.SeriesConflict;

        ComicMetadataExternalIdSync.AttachEntityId(context, ComicMetadataEntityKind.Series, ComicProvider.Metron, localSeriesId, metronSeriesId);
        return ProviderBridgeOutcome.Linked;
    }
}
