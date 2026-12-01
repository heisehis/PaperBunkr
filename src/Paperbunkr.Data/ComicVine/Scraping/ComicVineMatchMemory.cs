namespace Paperbunkr.Data.ComicVine.Scraping;

public class ComicVineMatchMemoryEntry
{
    public int Id { get; set; }

    public Paperbunkr.Data.Entities.ComicProvider Provider { get; set; } = Paperbunkr.Data.Entities.ComicProvider.ComicVine;

    public string SearchKey { get; set; } = string.Empty;

    public int ChosenVolumeId { get; set; }
}

public sealed class ComicVineMatchMemory(Func<PaperbunkrDbContext> createContext, Paperbunkr.Data.Entities.ComicProvider provider = Paperbunkr.Data.Entities.ComicProvider.ComicVine)
{
    public bool WasChosen(string searchKey, int volumeId)
    {
        using var context = createContext();
        return context.ComicVineMatchMemories.Any(e => e.Provider == provider && e.SearchKey == searchKey && e.ChosenVolumeId == volumeId);
    }

    public void RecordChoice(string searchKey, int volumeId)
    {
        using var context = createContext();
        if (!context.ComicVineMatchMemories.Any(e => e.Provider == provider && e.SearchKey == searchKey && e.ChosenVolumeId == volumeId))
        {
            context.ComicVineMatchMemories.Add(new ComicVineMatchMemoryEntry { Provider = provider, SearchKey = searchKey, ChosenVolumeId = volumeId });
            context.SaveChanges();
        }
    }

    public static string NormalizeSearchKey(string seriesName) =>
        string.Join(' ', seriesName.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
