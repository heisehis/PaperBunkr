using System;
using System.Collections.Generic;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Paperbunkr.App.Models;

public sealed partial class ReadingGalleryTile : ObservableObject
{
    public bool IsFolder { get; init; }

    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string SubLine { get; init; } = string.Empty;

    public double Progress { get; init; }

    public IReadOnlyList<ReadingProgressSegment> ProgressSegments { get; init; } = Array.Empty<ReadingProgressSegment>();

    public string ProgressLabel => $"{SubLine}";

    public string? TypeCaption { get; init; }

    public string CaptionLine { get; init; } = string.Empty;

    public string Synopsis { get; init; } = string.Empty;

    public bool ShowSynopsis => Synopsis.Length > 0;

    public bool ShowCaption => !IsFolder;

    public bool HasTypeCaption => !string.IsNullOrEmpty(TypeCaption);

    public bool IsList => !IsFolder;

    public string FooterLeft { get; init; } = string.Empty;

    public string FooterRight { get; init; } = string.Empty;

    public bool IsFinished { get; init; }

    public int? ParentFolderId { get; init; }

    public int SortOrder { get; init; }

    public IReadOnlyList<string> CoverKeys { get; init; } = Array.Empty<string>();

    public int CoverColumns => CoverKeys.Count > 1 ? 2 : 1;

    public string? FrontCoverKey => CoverKeys.Count > 0 ? CoverKeys[0] : null;

    public string? MidCoverKey => CoverKeys.Count > 1 ? CoverKeys[1] : null;

    public string? BackCoverKey => CoverKeys.Count > 2 ? CoverKeys[2] : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowMosaic))]
    [NotifyPropertyChangedFor(nameof(ShowGlyph))]
    private Bitmap? _arcCover;

    public bool ShowMosaic => ArcCover is null && CoverKeys.Count > 0;

    public bool ShowGlyph => ArcCover is null && CoverKeys.Count == 0;

    public bool ShowProgress => !IsFolder;

    public IReadOnlyList<string> Tags { get; init; } = Array.Empty<string>();

    [ObservableProperty]
    private bool _isRenaming;

    [ObservableProperty]
    private string _renameText = string.Empty;
}

public sealed record ReadingProgressSegment(bool IsRead);

public enum ReadingStatusFilter
{
    All,
    Reading,
    NotStarted,
    Finished,
}

public sealed partial class ReadingContinueCard : ObservableObject
{
    public IReadOnlyList<string> CoverKeys { get; init; } = Array.Empty<string>();

    public string? FrontCoverKey => CoverKeys.Count > 0 ? CoverKeys[0] : CoverKey;

    public string? MidCoverKey => CoverKeys.Count > 1 ? CoverKeys[1] : null;

    public string? BackCoverKey => CoverKeys.Count > 2 ? CoverKeys[2] : null;

    public string NextLabel { get; init; } = string.Empty;

    public string ReadLine { get; init; } = string.Empty;

    public string ForecastLine { get; init; } = string.Empty;

    public int? NextIssueId { get; init; }

    public bool HasForecast => ForecastLine.Length > 0;

    [ObservableProperty]
    private Bitmap? _arcCover;

    public int ListId { get; init; }

    public string Name { get; init; } = string.Empty;

    public string? CoverKey { get; init; }

    public string NextLine { get; init; } = string.Empty;

    public double Progress { get; init; }
}

public sealed record ReadingBreadcrumb(int? FolderId, string Name, bool IsLast);

public sealed record ReadingTagChip(string? Value, string Label, bool IsActive)
{
    public int Count { get; init; }

    public bool HasCount => Count > 0;
}
