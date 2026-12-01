namespace Paperbunkr.Data.Entities;

public class ReadingEvent
{
    public int Id { get; set; }

    public ReadingItemType ItemType { get; set; }

    public int ItemId { get; set; }

    public ReadingEventKind Kind { get; set; }

    public DateTime TimestampUtc { get; set; }

    public int? PagesRead { get; set; }

    public int? ActiveSeconds { get; set; }

    public int? SeriesId { get; set; }

    public string? Publisher { get; set; }

    public string? PrimaryGenre { get; set; }

    public string? SeriesTitle { get; set; }

    public string? ItemLabel { get; set; }

    public bool HiddenFromHistory { get; set; }
}

public enum ReadingItemType
{
    Comic = 0,
    Novel = 1,
}

public enum ReadingEventKind
{
    Opened = 0,
    Finished = 1,
}
