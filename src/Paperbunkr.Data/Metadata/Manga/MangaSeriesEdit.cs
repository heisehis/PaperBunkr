using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata.Manga;

public sealed record MangaTitleEdit(SeriesTitleType Type, string Value);

public enum MangaExceptionChoice
{
    KeepAsExceptions,

    ReplaceAll,
}

public sealed class MangaSeriesEdit
{
    public int SeriesId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Summary { get; set; }

    public SeriesStatus Status { get; set; }

    public ReadingMode ReadingMode { get; set; }

    public List<MangaTitleEdit> Titles { get; set; } = new();

    public MangaFieldValues Values { get; set; } = new();

    public int CanonicalReviewVersion { get; set; }

    public HashSet<string> LockedFields { get; set; } = new(StringComparer.Ordinal);

    public Dictionary<string, List<string>> ReviewCandidates { get; set; } = new(StringComparer.Ordinal);

    public bool NeedsReview => ReviewCandidates.Count > 0;

    public HashSet<string> UnlockedKeys { get; set; } = new(StringComparer.Ordinal);

    public bool IsRemote { get; set; }

    public ExternalMetadataProvider? AppliedFromProvider { get; set; }

    public bool EmbeddedSyncEnabled { get; set; } = true;

    public MangaFieldValues? Baseline { get; internal set; }

    internal string? BaselineName { get; set; }

    internal string? BaselineSummary { get; set; }

    internal SeriesStatus BaselineStatus { get; set; }

    internal ReadingMode BaselineReadingMode { get; set; }

    internal string? BaselineTitlesKey { get; set; }

    internal bool BaselineEmbeddedSyncEnabled { get; set; } = true;

    public static string TitlesKey(IEnumerable<MangaTitleEdit> titles) =>
        string.Join("|", titles.OrderBy(t => t.Type).ThenBy(t => t.Value, StringComparer.OrdinalIgnoreCase).Select(t => $"{(int)t.Type}:{t.Value.Trim().ToLowerInvariant()}"));
}

public sealed record MangaFieldException(string Key, string Label, int ChapterCount);

public sealed record MangaSaveResult(bool Saved, IReadOnlyList<int> ChangedIssueIds, IReadOnlyList<string> ChangedKeys)
{
    public static readonly MangaSaveResult Nothing = new(false, Array.Empty<int>(), Array.Empty<string>());
}
