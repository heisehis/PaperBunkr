using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services.History;

public enum ReadingHistoryGroupKind
{
    ComicSeries,

    BookSeries,

    Book,
}

public sealed record ReadingHistoryGroupKey(ReadingHistoryGroupKind Kind, int Id)
{
    public static ReadingHistoryGroupKey For(ReadingItemType itemType, int itemId, int? seriesId) => itemType switch
    {
        ReadingItemType.Comic => new ReadingHistoryGroupKey(ReadingHistoryGroupKind.ComicSeries, seriesId ?? 0),
        _ when seriesId is int bookSeriesId => new ReadingHistoryGroupKey(ReadingHistoryGroupKind.BookSeries, bookSeriesId),
        _ => new ReadingHistoryGroupKey(ReadingHistoryGroupKind.Book, itemId),
    };
}
