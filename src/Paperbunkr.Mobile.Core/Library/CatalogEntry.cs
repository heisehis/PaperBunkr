using Paperbunkr.Mobile.Core.Archive;

namespace Paperbunkr.Mobile.Core.Library;

/// <summary>The persisted access reference (an Avalonia bookmark string; a <c>content://</c> URI on Android) plus what the
/// provider reported about the file. The reference is how the file is reopened, not its identity.</summary>
public sealed record ComicSourceRef(string Reference, string DisplayName, long? Size, DateTimeOffset? LastModified);

/// <summary>Why an entry can't be opened right now. Its progress and choices are kept; the UI offers "Find file again".</summary>
public sealed record AccessProblem(string Reason, DateTimeOffset Since);

/// <summary>
/// One comic in the library. <see cref="Id"/> is the stable key for progress, thumbnails and overrides; <see cref="Source"/>
/// is how to reach the file; <see cref="Fingerprint"/> recognises the same file after it moves (plan "Identity, duplicates
/// and relinking").
/// </summary>
public sealed class CatalogEntry
{
    public Guid Id { get; set; }

    public required ComicSourceRef Source { get; set; }

    public required FileFingerprint Fingerprint { get; set; }

    public int PageCount { get; set; }

    /// <summary>ComicInfo <c>Manga</c>; <see cref="MangaYesNo.Unknown"/> when absent or unreadable.</summary>
    public MangaYesNo Manga { get; set; } = MangaYesNo.Unknown;

    public string Series { get; set; } = string.Empty;

    public string Number { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public ReadingProgress Progress { get; set; }

    /// <summary>The reader's own choice for this comic (deviation from CE, see <see cref="DirectionResolver"/>).</summary>
    public ReadingDirection? DirectionOverride { get; set; }

    /// <summary>Set while the file can't be reached; null when it can (or hasn't failed yet).</summary>
    public AccessProblem? Inaccessible { get; set; }

    public DateTimeOffset AddedTime { get; set; }

    // Database-backed library metadata added for Android UI v2; nullable until a scan/metadata source provides it.
    public Guid? SeriesId { get; set; }

    public Guid? FolderId { get; set; }

    public int? Volume { get; set; }

    public int? Year { get; set; }

    public string? Publisher { get; set; }

    public string? Format { get; set; }

    /// <summary>The reader's fit choice for this comic (like <see cref="DirectionOverride"/>); null = the Settings default.</summary>
    public FitMode? FitOverride { get; set; }

    public DateTimeOffset? LastReadTime { get; set; }
}
