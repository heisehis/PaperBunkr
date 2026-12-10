using System;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public static class MetronAccountSyncRunner
{
    public const string NoLoginMessage = "No Metron API token is saved. Add one under Preferences → Connections.";
    public const string SwitchedOffMessage = "Metron account sync is off. Turn it on under Preferences → Connections.";

    public static MetronAccountSync? Create(Func<PaperbunkrDbContext> createContext)
    {
        MetronAuth? auth;
        using (var context = createContext())
        {
            auth = MetronAuth.Load(context);
        }

        if (auth is null)
        {
            return null;
        }

        var client = new MetronClient(auth, ComicVineRequestPriority.Low);
        return new MetronAccountSync(createContext, new MetronAccountClient(client), client);
    }

    public static async Task<string> RunScheduledAsync(Func<PaperbunkrDbContext> createContext, IActivityJobHandle? handle, CancellationToken cancellationToken)
    {
        using (var context = createContext())
        {
            if (!context.GetOrCreateAppSettings().MetronSyncEnabled)
            {
                return SwitchedOffMessage;
            }
        }

        if (Create(createContext) is not { } sync)
        {
            return NoLoginMessage;
        }

        handle?.Report("Syncing with Metron…");
        var report = await sync.RunAsync(cancellationToken).ConfigureAwait(false);
        if (report.UnfollowedRemotely.Count > 0)
        {
            WantedNotices.Raise(WantedNotices.UnfollowedOnMetron(report.UnfollowedRemotely, DateTime.UtcNow));
        }

        return report.Failed ? throw new InvalidOperationException(report.Summary) : report.Summary;
    }
}
