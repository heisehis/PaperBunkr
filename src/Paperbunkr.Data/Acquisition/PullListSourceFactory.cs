using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Acquisition;

public static class PullListSourceFactory
{
    public static IPullListSource? Create(PaperbunkrDbContext context, ComicVineRequestPriority priority = ComicVineRequestPriority.High)
    {
        var metron = MetronAuth.Load(context);
        if (metron is not null)
        {
            return new MetronClient(metron, priority);
        }

        var apiKey = CredentialStore.Get(context, "ComicVine", CredentialKind.ApiKey);
        return string.IsNullOrWhiteSpace(apiKey) ? CreateVerseDb(context) : new ComicVineClient(apiKey, priority);
    }

    public static IPullListSource? CreateSecondary(PaperbunkrDbContext context) =>
        MetronAuth.Load(context) is null && string.IsNullOrWhiteSpace(CredentialStore.Get(context, "ComicVine", CredentialKind.ApiKey))
            ? null
            : CreateVerseDb(context);

    private static IPullListSource? CreateVerseDb(PaperbunkrDbContext context) =>
        VerseDbClient.FromContext(context) is { } client ? new VerseDbReleaseSource(client) : null;
}
