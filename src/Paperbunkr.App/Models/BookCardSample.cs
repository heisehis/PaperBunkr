using System;
using System.Linq;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed partial class BookCardSample : ObservableObject, ISelectableCard, ISpineSource, ICoverKeyProvider, ITileProgressSource
{
    public int BookId { get; init; }

    public int Id => BookId;

    [ObservableProperty]
    private bool _isSelected;

    public string Title { get; init; } = string.Empty;

    public string? Author { get; init; }

    public string? Summary { get; init; }

    public string Teaser => Services.Books.SynopsisText.Clean(Summary) ?? string.Empty;

    public bool HasTeaser => !string.IsNullOrWhiteSpace(Teaser);

    public string? SeriesName { get; init; }

    public int? BookSeriesId { get; init; }

    public bool HasSeries => !string.IsNullOrWhiteSpace(SeriesName);

    public BookFormat Format { get; init; }

    public DateTime AddedTime { get; init; }

    public DateTime? LastOpenedTime { get; init; }

    public bool Finished { get; init; }

    public BookReadingStatus Status { get; init; }

    public float? Rating { get; init; }

    public double Progress { get; init; }

    public string? Publisher { get; init; }

    public string? Language { get; init; }

    public DateTime? PublishedDate { get; init; }

    public float? SeriesIndex { get; init; }

    public int? CharacterCount { get; init; }

    public string? FirstGenre { get; init; }

    public bool IsGhost { get; init; }

    public double SpineWidth => BookSpineWidth.For(CharacterCount, Format);

    public double SpineHeight => SpineMetrics.HeightFor(BookId);

    public string SpineTitle => Title;

    public string? SpineNumber => SeriesIndex is float index ? $"#{index:0.##}" : null;

    public bool IsSpineGhost => IsGhost;

    public string? CoverKey => SpineColorCache.BookKeyPrefix + BookId.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public double ReadFraction => Progress;

    public bool IsFinished => Status == BookReadingStatus.Finished;

    public bool IsRightToLeft => false;

    public bool ShowProgressRing => Status == BookReadingStatus.Reading && Progress > 0d;

    public bool ShowFinishedCheck => Status == BookReadingStatus.Finished;

    public bool HasRating => Rating is > 0f;

    public TimeSpan? TimeLeft { get; init; }

    public bool ShowProgressBar => Status == BookReadingStatus.Reading && Progress > 0d;

    public BookStatusBadge StatusBadge => ShowProgressBar ? BookStatusBadge.None : Status switch
    {
        BookReadingStatus.Finished => BookStatusBadge.Finished,
        BookReadingStatus.WantToRead => BookStatusBadge.WantToRead,
        BookReadingStatus.Abandoned => BookStatusBadge.Abandoned,
        _ => BookStatusBadge.None,
    };

    public bool IsFinishedBadge => StatusBadge == BookStatusBadge.Finished;

    public bool IsWantToReadBadge => StatusBadge == BookStatusBadge.WantToRead;

    public bool IsAbandonedBadge => StatusBadge == BookStatusBadge.Abandoned;

    public string StatusCaption => Status switch
    {
        BookReadingStatus.Reading when Progress > 0d => TimeLeft is { } left && left > TimeSpan.Zero
            ? $"{Math.Round(Progress * 100):0}% · {Services.Books.BooksSpreadResolver.FormatDuration(left)} left"
            : $"{Math.Round(Progress * 100):0}%",
        BookReadingStatus.Reading => "Reading",
        BookReadingStatus.Finished => Rating is float r && r > 0f ? $"Finished · rated {r:0.#}" : "Finished",
        BookReadingStatus.WantToRead => "Want to read",
        BookReadingStatus.Abandoned => "Abandoned",
        _ => HasSeries ? (SeriesIndex is float i ? $"{SeriesName} #{i:0.##}" : SeriesName ?? string.Empty) : string.Empty,
    };

    public bool HasStatusCaption => StatusCaption.Length > 0;

    public double? RatingValue => Rating is > 0f ? Rating : null;

    public string GhostLabel { get; init; } = string.Empty;

    public Avalonia.Media.IBrush CoverBrush { get; init; } = SeriesCardSample.CoverBrushFor(string.Empty);

    public Bitmap? CoverImage { get; init; }

    public static BookCardSample Ghost(int? bookSeriesId, string seriesName, int number) => new()
    {
        BookId = 0,
        Title = $"#{number} missing",
        SeriesName = seriesName,
        BookSeriesId = bookSeriesId,
        SeriesIndex = number,
        IsGhost = true,
        GhostLabel = $"#{number}",
    };

    public static BookCardSample FromBook(Book book, TimeSpan? timeLeft = null)
    {
        return new BookCardSample
        {
            TimeLeft = timeLeft,
            BookId = book.Id,
            Title = book.Title,
            Author = book.Author,
            Summary = book.Summary,
            SeriesName = book.BookSeries?.Name,
            BookSeriesId = book.BookSeriesId,
            Format = book.Format,
            AddedTime = book.AddedTime,
            LastOpenedTime = book.LastOpenedTime,
            Finished = book.Finished,
            Status = book.Status,
            Rating = book.Rating,
            Progress = Paperbunkr.Data.Books.BookProgress.Compute(book),
            Publisher = book.Publisher,
            Language = book.LanguageISO,
            PublishedDate = book.PublishedDate,
            SeriesIndex = book.SeriesIndex,
            CharacterCount = book.CharacterCount,
            FirstGenre = book.Tags.Where(t => t.Field == BookTagField.Genre).OrderBy(t => t.Id).Select(t => t.Value).FirstOrDefault(),
            CoverBrush = SeriesCardSample.CoverBrushFor(book.Title),
            CoverImage = BookCoverImageCache.Get(book.Id, book.FilePath),
        };
    }
}
