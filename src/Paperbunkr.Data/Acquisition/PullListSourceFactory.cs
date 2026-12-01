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
        return string.IsNullOrWhiteSpace(apiKey) ? null : new ComicVineClient(apiKey, priority);
    }
}
