using System;
using System.Collections.ObjectModel;

namespace Paperbunkr.App.Models;

public sealed class ChapterRowSample
{
    public ObservableCollection<DetailListCell> ListCells { get; } = new();

    public IssueListRow? Row { get; init; }

    public int Id { get; init; }
    public required string DisplayNumber { get; init; }
    public float? NumberSortKey { get; init; }
    public string? Title { get; init; }
    public string? Volume { get; init; }
    public bool IsRead { get; init; }

    public bool IsNew { get; init; }

    public bool IsInProgress { get; init; }
    public double ReadPercentage { get; init; }
    public int BookmarkCount { get; init; }
    public bool IsMissing { get; init; }
    public bool ShowProgressColumn { get; set; } = true;
    public bool ShowProgressIndicator => ShowProgressColumn && IsInProgress;
    public string? ScanInformation { get; init; }
    public DateTime? Date { get; init; }

    public string? CoverKey { get; init; }

    public bool IsNextUp { get; set; }

    public bool HasBookmark => BookmarkCount > 0;
    public bool HasScanInformation => !string.IsNullOrWhiteSpace(ScanInformation);

    public bool ShowReadGlyph => IsRead && !IsInProgress;
}

public sealed class ChapterVolumeGroup
{
    public required string VolumeLabel { get; init; }
    public IssueRunGroup? Structure { get; init; }
    public bool HasStructure => Structure is not null;
    public required System.Collections.Generic.IReadOnlyList<ChapterRowSample> Chapters { get; init; }

    public string? CoverKey { get; set; }

    public int ReadCount { get; set; }

    public int TotalCount { get; set; }

    public double ReadPercent => TotalCount > 0 ? 100.0 * ReadCount / TotalCount : 0;

    public string ProgressLabel => $"{ReadCount:N0} of {TotalCount:N0} read";

    public bool IsFinished => TotalCount > 0 && ReadCount == TotalCount;

    public System.Windows.Input.ICommand? ReadCommand { get; set; }
}

public enum ChapterListFilter
{
    All,
    Unread,
    Bookmarked,
    Missing,
}

public enum ChapterSortField
{
    Number,
    Date,
}
