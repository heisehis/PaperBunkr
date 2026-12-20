using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.ReadingLists.Sources;

public static class ReadingListSourceRegistry
{
    public static readonly IReadOnlyList<(string Key, string DisplayName, bool RequiresCredentials, bool HasBrowsableCatalog)> All = new[]
    {
        ("ComicVine", "ComicVine", true, false),
        ("Metron", "Metron", true, false),
        ("MetronLists", "Metron reading lists", true, false),
        ("VerseDBLists", "VerseDB public lists · Data from VerseDB", true, false),
        ("ComicBookReadingOrders", "Comic Book Reading Orders", false, true),
        ("ComicArc", "ComicArc", false, true),
        ("ReadingOrdersNet", "ReadingOrders.com", false, true),
        ("ReadThingsRight", "ReadThingsRight", false, true),
    };

    public static Func<IReadOnlyList<(string Key, string DisplayName, bool RequiresCredentials, bool HasBrowsableCatalog)>>? ExtraSources { get; set; }

    public static Func<string, IReadingListSource?>? ResolveExtra { get; set; }

    public static IReadOnlyList<(string Key, string DisplayName, bool RequiresCredentials, bool HasBrowsableCatalog)> Available =>
        All.Concat(ExtraSources?.Invoke() ?? Array.Empty<(string, string, bool, bool)>()).ToList();

    public static string GetDisplayName(string sourceKey) =>
        Available.FirstOrDefault(s => s.Key == sourceKey).DisplayName ?? sourceKey;

    public static string? GetMarkKey(string? sourceKey) => sourceKey switch
    {
        "ComicVine" => "ComicVine",
        "Metron" or "MetronLists" => "Metron",
        "VerseDBLists" => "VerseDB",
        _ => null,
    };

    public static IReadingListSource? Get(PaperbunkrDbContext context, string sourceKey)
    {
        switch (sourceKey)
        {
            case "ComicVine":
                string? apiKey = CredentialStore.Get(context, "ComicVine", CredentialKind.ApiKey);
                return string.IsNullOrEmpty(apiKey) ? null : new ComicVineSource(apiKey);

            case "Metron":
                var metronAuth = ComicVine.MetronAuth.Load(context);
                return metronAuth is null ? null : new MetronSource(metronAuth);

            case "MetronLists":
                var listsAuth = ComicVine.MetronAuth.Load(context);
                return listsAuth is null ? null : new MetronReadingListSource(new ComicVine.MetronClient(listsAuth));

            case "VerseDBLists":
                var verseDb = VerseDbClient.FromContext(context);
                return verseDb is null ? null : new VerseDbReadingListSource(verseDb);

            case "ComicBookReadingOrders":
                return new ComicBookReadingOrdersSource();

            case "ComicArc":
                return new ComicArcSource();

            case "ReadingOrdersNet":
                return new ReadingOrdersNetSource();

            case "ReadThingsRight":
                return new ReadThingsRightSource();

            default:
                return ResolveExtra?.Invoke(sourceKey);
        }
    }
}
