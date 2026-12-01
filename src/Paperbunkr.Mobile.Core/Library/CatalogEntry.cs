using Paperbunkr.Mobile.Core.Archive;

namespace Paperbunkr.Mobile.Core.Library;

public sealed record ComicSourceRef(string Reference, string DisplayName, long? Size, DateTimeOffset? LastModified);

public sealed record AccessProblem(string Reason, DateTimeOffset Since);

public sealed class CatalogEntry
{
    public Guid Id { get; set; }

    public required ComicSourceRef Source { get; set; }

    public required FileFingerprint Fingerprint { get; set; }

    public int PageCount { get; set; }

    public MangaYesNo Manga { get; set; } = MangaYesNo.Unknown;

    public string Series { get; set; } = string.Empty;

    public string Number { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public ReadingProgress Progress { get; set; }

    public ReadingDirection? DirectionOverride { get; set; }

    public AccessProblem? Inaccessible { get; set; }

    public DateTimeOffset AddedTime { get; set; }

    public Guid? SeriesId { get; set; }

    public Guid? FolderId { get; set; }

    public int? Volume { get; set; }

    public int? Year { get; set; }

    public string? Publisher { get; set; }

    public string? Format { get; set; }

    public FitMode? FitOverride { get; set; }

    public DateTimeOffset? LastReadTime { get; set; }
}
