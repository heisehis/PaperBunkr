using System.Collections.Generic;

namespace Paperbunkr.Data.Metadata;

public enum ComicAge
{
    Platinum,
    Golden,
    Silver,
    Bronze,
    Modern,
}

public sealed record ComicAgeInfo(string DisplayName, int CeStartYear, int? CeEndYear, string? CommonlyCitedRange)
{
    public string CeListLabel { get; init; } = DisplayName;
}

public static class ComicAgeCatalog
{
    public static readonly IReadOnlyDictionary<ComicAge, ComicAgeInfo> All = new Dictionary<ComicAge, ComicAgeInfo>
    {
        [ComicAge.Platinum] = new("Platinum Age", 1897, 1937, "sometimes dated 1897-1938") { CeListLabel = "Platinum (1897-1937)" },
        [ComicAge.Golden] = new("Golden Age", 1938, 1955, "commonly cited as 1938-1956") { CeListLabel = "Golden (1938-55)" },
        [ComicAge.Silver] = new("Silver Age", 1956, 1969, "commonly cited as 1956-1970") { CeListLabel = "Silver (1956-69)" },
        [ComicAge.Bronze] = new("Bronze Age", 1970, 1979, "commonly cited elsewhere as 1970-1985") { CeListLabel = "Bronze (1970-79)" },
        [ComicAge.Modern] = new("Modern Age", 1980, null, null) { CeListLabel = "Modern (1980-Now)" },
    };

    public static ComicAge? FromYear(int year) => year switch
    {
        >= 1980 => ComicAge.Modern,
        >= 1970 => ComicAge.Bronze,
        >= 1956 => ComicAge.Silver,
        >= 1938 => ComicAge.Golden,
        >= 1897 => ComicAge.Platinum,
        _ => null,
    };
}
