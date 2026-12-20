using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record ProviderBridgeBackfillReport(
    int Total,
    int Checked,
    int ByBarcode,
    int BySeriesNumber,
    int Unmatched,
    int UniverseLinks,
    bool Stopped)
{
    public int Linked => ByBarcode + BySeriesNumber;

    public string Summary
    {
        get
        {
            if (Total == 0) return "Every VerseDB comic that can be checked is already linked to Metron.";
            var parts = new List<string> { $"Linked {Linked} of {Total} VerseDB comic{(Total == 1 ? string.Empty : "s")} to Metron" };
            if (Linked > 0) parts.Add($"{ByBarcode} by barcode, {BySeriesNumber} by series and number");
            if (Unmatched > 0) parts.Add($"{Unmatched} not found");
            if (UniverseLinks > 0) parts.Add($"{UniverseLinks} universe link{(UniverseLinks == 1 ? string.Empty : "s")} made automatically");
            if (Stopped) parts.Add($"stopped after {Checked} because Metron stopped answering, run it again later");
            return string.Join("; ", parts) + ".";
        }
    }
}

public static class ProviderBridgeBackfill
{
    public const int MaxConsecutiveFailures = 3;

    public static IReadOnlyList<int> Pending(PaperbunkrDbContext context)
    {
        var metron = context.ComicMetadataExternalIds
            .Where(e => e.EntityKind == ComicMetadataEntityKind.Issue && e.Provider == ComicProvider.Metron)
            .Select(e => e.EntityId);
        var verseDb = context.ComicMetadataExternalIds
            .Where(e => e.EntityKind == ComicMetadataEntityKind.Issue && e.Provider == ComicProvider.VerseDB)
            .Select(e => e.EntityId);
        return context.Issues.AsNoTracking()
            .Where(i => verseDb.Contains(i.Id) && !metron.Contains(i.Id))
            .OrderBy(i => i.SeriesId).ThenBy(i => i.Id)
            .Select(i => i.Id)
            .ToList();
    }

    public static async Task<ProviderBridgeBackfillReport> RunAsync(
        Func<PaperbunkrDbContext> createContext,
        IProviderBridgeSource source,
        Action<int, int>? progress,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<int> pending;
        using (var context = createContext())
        {
            pending = Pending(context);
        }

        int done = 0, byBarcode = 0, byNumber = 0, unmatched = 0, failures = 0;
        bool stopped = false;
        foreach (int issueId in pending)
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Invoke(done, pending.Count);

            using var context = createContext();
            ProviderBridgeResult result;
            try
            {
                result = await ProviderIssueBridge.LinkVerseDbIssueToMetronAsync(context, issueId, source, cancellationToken).ConfigureAwait(false);
            }
            catch (HttpRequestException)
            {
                result = new ProviderBridgeResult(ProviderBridgeOutcome.Unavailable);
            }

            if (result.Outcome == ProviderBridgeOutcome.Unavailable)
            {
                if (++failures >= MaxConsecutiveFailures)
                {
                    stopped = true;
                    break;
                }

                continue;
            }

            failures = 0;
            done++;
            if (result.Linked)
            {
                if (result.BySeriesNumber) byNumber++;
                else byBarcode++;
            }
            else
            {
                unmatched++;
            }
        }

        int universeLinks;
        using (var context = createContext())
        {
            universeLinks = ContinuityUniverseAutoLinker.Run(context).Count;
        }

        return new ProviderBridgeBackfillReport(pending.Count, done, byBarcode, byNumber, unmatched, universeLinks, stopped);
    }
}
