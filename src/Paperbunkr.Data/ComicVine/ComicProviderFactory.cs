using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.ComicVine;

public static class ComicProviderFactory
{
    public static readonly IReadOnlyList<ComicProvider> All = new[] { ComicProvider.ComicVine, ComicProvider.Metron };

    public static string DisplayName(ComicProvider provider) => provider == ComicProvider.Metron ? "Metron" : "ComicVine";

    public static ComicProvider Parse(string? text) =>
        string.Equals(text?.Trim(), "Metron", StringComparison.OrdinalIgnoreCase) ? ComicProvider.Metron : ComicProvider.ComicVine;

    public static IComicProvider? Create(PaperbunkrDbContext context, ComicProvider provider, ComicVineRequestPriority priority = ComicVineRequestPriority.High)
    {
        if (provider == ComicProvider.Metron)
        {
            var auth = MetronAuth.Load(context);
            return auth is null ? null : new MetronClient(auth, priority);
        }

        var key = CredentialStore.Get(context, "ComicVine", CredentialKind.ApiKey);
        return string.IsNullOrWhiteSpace(key) ? null : new ComicVineClient(key, priority);
    }

    public static bool IsAvailable(PaperbunkrDbContext context, ComicProvider provider) => Create(context, provider) is not null;

    public static string MissingCredentialsMessage(ComicProvider provider) => provider == ComicProvider.Metron
        ? "Add your Metron API token under Preferences → Connections first."
        : "Add your ComicVine API key under Preferences → Connections first.";
}
