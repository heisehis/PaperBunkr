using System;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Services;

public static class VerseDbAccountSyncRunner
{
    public const string NoTokenMessage = "No VerseDB token is saved. Add one under Preferences → Connections.";

    public static VerseDbAccountSync? Create(Func<PaperbunkrDbContext> createContext)
    {
        string? token;
        using (var context = createContext())
        {
            token = CredentialStore.Get(context, VerseDbClient.CredentialProvider, CredentialKind.ApiToken);
        }

        if (string.IsNullOrWhiteSpace(token)) return null;
        var client = new VerseDbAccountClient(VerseDbHttpClient.Shared, token);
        return new VerseDbAccountSync(createContext, client, pullListApi: client);
    }

    public static async Task<string> RunScheduledAsync(Func<PaperbunkrDbContext> createContext, IActivityJobHandle? handle, CancellationToken cancellationToken)
    {
        if (Create(createContext) is not { } sync)
        {
            return NoTokenMessage;
        }

        handle?.Report("Syncing with VerseDB…");
        var report = await sync.RunAsync(cancellationToken).ConfigureAwait(false);
        return report.Failed ? throw new InvalidOperationException(report.Summary) : report.Summary;
    }
}
