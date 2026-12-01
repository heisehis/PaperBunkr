using System;

namespace Paperbunkr.Data.Entities;

public enum RemovedLibraryEntryReason
{
    MissingFileCleanup,
}

public class RemovedLibraryEntry
{
    public int Id { get; set; }

    public string SeriesName { get; set; } = "";

    public int? SeriesId { get; set; }

    public string? Number { get; set; }

    public string? Volume { get; set; }

    public string? Title { get; set; }

    public string? FilePath { get; set; }

    public DateTime RemovedAtUtc { get; set; }

    public RemovedLibraryEntryReason Reason { get; set; }
}
