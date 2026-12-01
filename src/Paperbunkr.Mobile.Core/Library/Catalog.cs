namespace Paperbunkr.Mobile.Core.Library;

/// <summary>Everything persisted in <c>catalog.json</c>.</summary>
public sealed class Catalog
{
    /// <summary>Schema version written by this build. A file with a higher version is preserved, not overwritten.</summary>
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;

    /// <summary>CE's "display keeps its current direction" fallback (see <see cref="DirectionResolver"/>). Null until a comic
    /// has been opened.</summary>
    public ReadingDirection? LastUsedDirection { get; set; }

    public List<CatalogEntry> Entries { get; set; } = new();
}
