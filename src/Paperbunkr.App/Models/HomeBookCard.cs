using System;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed class HomeBookCard
{
    public int BookId { get; init; }

    public string? CoverKey { get; init; }

    public BookFormat Format { get; init; }

    public string Title { get; init; } = string.Empty;

    public string? Author { get; init; }

    public bool ShowProgress { get; init; }

    public double ProgressFraction { get; init; }

    public static HomeBookCard FromBook(Book book)
    {
        bool showProgress = book.Format != BookFormat.Pdf && book.ChapterCount > 1;
        return new HomeBookCard
        {
            BookId = book.Id,
            CoverKey = CoverFingerprint.Stem(book.Id, book.FilePath, null),
            Format = book.Format,
            Title = book.Title,
            Author = book.Author,
            ShowProgress = showProgress,
            ProgressFraction = showProgress
                ? Math.Clamp(book.LastChapterIndex / (double)(book.ChapterCount - 1), 0, 1)
                : 0,
        };
    }
}
