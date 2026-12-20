using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.ComicVine;

public static class ComicProviderFactory
{
    public static readonly IReadOnlyList<ComicProvider> All = new[] { ComicProvider.ComicVine, ComicProvider.Metron };

    public static readonly IReadOnlyList<ComicProvider> ScrapeProviders = new[] { ComicProvider.ComicVine, ComicProvider.Metron, ComicProvider.VerseDB };

    public static string DisplayName(ComicProvider provider) => provider switch
    {
        ComicProvider.Metron => "Metron",
        ComicProvider.VerseDB => "VerseDB",
        _ => "ComicVine",
    };

    public static ComicProvider Parse(string? text) =>
        text?.Trim().ToUpperInvariant() switch
        {
            "METRON" => ComicProvider.Metron,
            "VERSEDB" => ComicProvider.VerseDB,
            _ => ComicProvider.ComicVine,
        };

    public static IComicProvider? Create(PaperbunkrDbContext context, ComicProvider provider, ComicVineRequestPriority priority = ComicVineRequestPriority.High)
    {
        if (provider == ComicProvider.VerseDB)
        {
            return Paperbunkr.Data.Metadata.VerseDbClient.FromContext(context) is { } verseDb ? new VerseDbComicProvider(verseDb) : null;
        }

        if (provider == ComicProvider.Metron)
        {
            var auth = MetronAuth.Load(context);
            return auth is null ? null : new MetronClient(auth, priority);
        }

        var key = CredentialStore.Get(context, "ComicVine", CredentialKind.ApiKey);
        return string.IsNullOrWhiteSpace(key) ? null : new ComicVineClient(key, priority);
    }

    public static bool IsAvailable(PaperbunkrDbContext context, ComicProvider provider) => provider == ComicProvider.VerseDB
        ? CredentialStore.HasCredentials(context, "VerseDB", CredentialKind.ApiToken)
        : Create(context, provider) is not null;

    public static string MissingCredentialsMessage(ComicProvider provider) => provider switch
    {
        ComicProvider.Metron => "Add your Metron API token under Preferences → Connections first.",
        ComicProvider.VerseDB => "Add your VerseDB API token under Preferences → Connections first.",
        _ => "Add your ComicVine API key under Preferences → Connections first.",
    };
}
