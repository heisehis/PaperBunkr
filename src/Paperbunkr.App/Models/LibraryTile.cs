using System.Linq;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Collections;

namespace Paperbunkr.App.Models;

public enum LibraryTileKind
{
    Series,
    Issue,
    Book,
}

public sealed class LibraryTile : ObservableObject, ISelectableCard
{
    private bool _isSelected;

    public required LibraryTileKind Kind { get; init; }

    public int? CollectionItemId { get; init; }

    public bool IsRuleMatched => CollectionItemId is null;

    public int Id => CollectionItemId ?? -((TargetId * 3) + (int)Kind + 1);

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public required int TargetId { get; init; }

    public required string Title { get; init; }

    public string? Subtitle { get; init; }

    public required IBrush CoverBrush { get; init; }

    public int? CoverIssueId { get; init; }

    public string? CoverKey { get; init; }

    public Bitmap? CoverImage { get; init; }

    public string? SharedElementKey { get; init; }

    public static LibraryTile FromMember(CollectionMember member) => member.Kind switch
    {
        CollectionMemberKind.Series when member.Series is { } series => new LibraryTile
        {
            Kind = LibraryTileKind.Series,
            CollectionItemId = member.CollectionItemId,
            TargetId = series.Id,
            Title = series.Name,
            Subtitle = $"{series.ContentType} · {SeriesCardSample.FormatIssueCount(series.Issues.Count)}",
            CoverBrush = SeriesCardSample.CoverBrushFor(series.Name),
            CoverIssueId = CoverIssueFor(series)?.Id,
            CoverKey = series.CustomCoverPath is { Length: > 0 } seriesCoverPath
                && System.IO.File.Exists(Paperbunkr.App.Services.Covers.CustomSeriesCoverPaths.GetPath(seriesCoverPath))
                ? $"series:{series.Id}"
                : CoverIssueFor(series) is { } coverIssue
                    ? CoverFingerprint.Stem(coverIssue.Id, coverIssue.FilePath, coverIssue.FileSize)
                    : null,
            SharedElementKey = $"series-cover:{series.Id}",
        },
        CollectionMemberKind.Issue when member.Issue is { } issue => new LibraryTile
        {
            Kind = LibraryTileKind.Issue,
            CollectionItemId = member.CollectionItemId,
            TargetId = issue.Id,
            Title = member.DisplayTitle,
            Subtitle = issue.Series?.Name,
            CoverBrush = SeriesCardSample.CoverBrushFor(member.DisplayTitle),
            CoverIssueId = issue.Id,
            CoverKey = CoverFingerprint.Stem(issue.Id, issue.FilePath, issue.FileSize),
            SharedElementKey = $"issue-cover:{issue.Id}",
        },
        CollectionMemberKind.Book when member.Book is { } book => new LibraryTile
        {
            Kind = LibraryTileKind.Book,
            CollectionItemId = member.CollectionItemId,
            TargetId = book.Id,
            Title = book.Title,
            Subtitle = "Book",
            CoverBrush = SeriesCardSample.CoverBrushFor(book.Title),
            CoverImage = BookCoverImageCache.Get(book.Id, book.FilePath),
        },
        _ => new LibraryTile
        {
            Kind = member.Kind switch { CollectionMemberKind.Issue => LibraryTileKind.Issue, CollectionMemberKind.Book => LibraryTileKind.Book, _ => LibraryTileKind.Series },
            CollectionItemId = member.CollectionItemId,
            TargetId = member.TargetId,
            Title = member.DisplayTitle,
            CoverBrush = SeriesCardSample.CoverBrushFor(member.DisplayTitle),
        },
    };

    private static Paperbunkr.Data.Entities.Issue? CoverIssueFor(Paperbunkr.Data.Entities.Series series) =>
        series.Issues.FirstOrDefault(i => i.Id == series.CoverIssueId) ?? series.Issues.OrderByNumber().FirstOrDefault();
}
