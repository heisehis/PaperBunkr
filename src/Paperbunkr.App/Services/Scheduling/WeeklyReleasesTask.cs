using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.App.Models;
using Paperbunkr.Data;
using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.ComicVine;

namespace Paperbunkr.App.Services.Scheduling;

public static class WeeklyReleasesTask
{
    public const string NoSource = "Metron isn't connected, so there was nothing to fetch. Add your Metron login under Preferences → Connections.";

    public static async Task<string> RunAsync(Func<PaperbunkrDbContext> createContext, Func<PaperbunkrDbContext, IPullListSource?> createSource,
        IActivityJobHandle handle, DateTime today, CancellationToken cancellationToken,
        Func<PaperbunkrDbContext, IPullListSource?>? createSecondary = null)
    {
        using var context = createContext();
        var source = createSource(context);
        if (source is null)
        {
            handle.Succeed(NoSource);
            return NoSource;
        }

        handle.Report($"Fetching releases from {ComicProviderFactory.DisplayName(source.Kind)}…");
        var result = await PullListService.RunWeeklyAsync(context, source, today, cancellationToken, createSecondary?.Invoke(context)).ConfigureAwait(false);
        WantedNotices.RaiseAcquired(result.Acquired);
        string releases = $"Fetched {result.Releases} release{(result.Releases == 1 ? string.Empty : "s")} from {ComicProviderFactory.DisplayName(result.Provider)}";
        if (result.SecondaryError is { } error)
        {
            releases += $" (VerseDB releases couldn't be fetched: {error})";
        }

        if (result.NewWants.Count == 0)
        {
            handle.Succeed(releases);
            return releases;
        }

        var names = string.Join(", ", result.NewWants.Take(3).Select(w => $"{w.WatchedSeries?.Name} #{w.IssueNumber}"));
        string more = result.NewWants.Count > 3 ? $" and {result.NewWants.Count - 3} more" : string.Empty;
        string summary = $"{releases}; added {names}{more} to Wanted";
        if (WantedNotices.Sink is { } sink)
        {
            var labels = result.NewWants.Take(4).Select(w => $"{w.WatchedSeries?.Name} #{w.IssueNumber}").ToList();
            WantedNotices.TryRaiseOncePerWeek(sink, WantedNotices.NewReleases(result.NewWants.Count, labels, DateTime.UtcNow));
        }

        handle.Succeed(summary, new ActivityLink(ActivityLinkKind.WantedScreen));
        return summary;
    }
}
