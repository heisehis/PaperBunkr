namespace Paperbunkr.Mobile.Core.Library;

public sealed class Catalog
{
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;

    public ReadingDirection? LastUsedDirection { get; set; }

    public List<CatalogEntry> Entries { get; set; } = new();
}
