using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata.SeriesConnector;

namespace Paperbunkr.App.Services;

public static class SeriesConnectorRunner
{
    public const string TurnedOff = "Turned off in Preferences";

    public static bool IsEnabled(Func<PaperbunkrDbContext> contextFactory)
    {
        using var context = contextFactory();
        return IsEnabled(context);
    }

    public static bool IsEnabled(PaperbunkrDbContext context) =>
        context.AppSettings.AsNoTracking().Select(a => (bool?)a.FindRelatedSeriesAutomatically).FirstOrDefault() ?? true;

    public static async Task<string> RunFullAsync(
        Func<PaperbunkrDbContext> contextFactory,
        IActivityJobHandle? job,
        CancellationToken cancellationToken,
        IMetronSeriesLinks? metron = null,
        DateTime? nowUtc = null)
    {
        if (!IsEnabled(contextFactory))
        {
            return TurnedOff;
        }

        job?.Report("Linking volumes, annuals, team-ups and event tie-ins…");
        var local = await Task.Run(() => SeriesConnectorSweep.Run(contextFactory), cancellationToken).ConfigureAwait(false);

        if (metron is null)
        {
            using var context = contextFactory();
            metron = ComicProviderFactory.Create(context, ComicProvider.Metron, ComicVineRequestPriority.Low) as IMetronSeriesLinks;
        }

        if (metron is null)
        {
            return local.Text;
        }

        job?.Report("Asking Metron about related series…");
        var progress = job is null ? null : new Progress<(int Done, int Total)>(p => job.Report(p.Done, p.Total, "Asking Metron about related series"));
        var fetch = await MetronAssociationFetch.RunAsync(contextFactory, metron, nowUtc ?? DateTime.UtcNow, cancellationToken, progress).ConfigureAwait(false);
        var withMetron = await Task.Run(() => SeriesConnectorSweep.Run(contextFactory), cancellationToken).ConfigureAwait(false);

        var total = new SeriesConnectorSummary(local.Created + withMetron.Created, local.Updated + withMetron.Updated, local.Removed + withMetron.Removed);
        return fetch.Failed > 0 ? $"{total.Text} · Metron didn't answer for {fetch.Failed} series (retried next run)" : total.Text;
    }

    public static SeriesConnectorSummary? RunLocal(Func<PaperbunkrDbContext> contextFactory) =>
        IsEnabled(contextFactory) ? SeriesConnectorSweep.Run(contextFactory) : null;
}
