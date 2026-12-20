using System;
using System.Linq;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class BookReaderScreenViewModel
{
    private bool _sessionEnded;

    public Action<int, BookFormat>? OpenNextBook { get; set; }

    [ObservableProperty]
    private bool _isFinishStageOpen;

    [ObservableProperty]
    private BookCardSample? _finishedBook;

    [ObservableProperty]
    private BookCardSample? _nextBook;

    public double? FinishRating
    {
        get => FinishedBook?.RatingValue;
        set
        {
            if (FinishedBook is not { } book || FinishRating == value)
            {
                return;
            }

            if (new BookQuickEditService().SetRating(new[] { book.BookId }, (float?)value))
            {
                using var context = PaperbunkrDb.CreateContext();
                if (context.Books.AsNoTracking().FirstOrDefault(item => item.Id == book.BookId) is { } updated)
                {
                    FinishedBook = BookCardSample.FromBook(updated);
                }
            }
        }
    }

    partial void OnFinishedBookChanged(BookCardSample? value) => OnPropertyChanged(nameof(FinishRating));

    [RelayCommand]
    private void MarkFinished()
    {
        if (_source is null)
        {
            return;
        }

        PersistPosition(markFinished: true);
        ShowFinishStage();
    }

    private void ShowFinishStage()
    {
        using var context = PaperbunkrDb.CreateContext();
        var book = context.Books.AsNoTracking().FirstOrDefault(item => item.Id == _bookId);
        if (book is null)
        {
            return;
        }

        FinishedBook = BookCardSample.FromBook(book);
        NextBook = null;
        if (book.BookSeriesId is int seriesId)
        {
            var series = context.Books.AsNoTracking().Where(item => item.BookSeriesId == seriesId)
                .OrderBy(item => item.SeriesIndex == null).ThenBy(item => item.SeriesIndex).ThenBy(item => item.Title).ToList();
            int index = series.FindIndex(item => item.Id == book.Id);
            if (index >= 0 && index + 1 < series.Count)
            {
                NextBook = BookCardSample.FromBook(series[index + 1]);
            }
        }

        CloseAllOverlays();
        IsToolsExpanded = false;
        IsFinishStageOpen = true;
    }

    [RelayCommand]
    private void DismissFinishStage() => Dispatcher.UIThread.Post(() => IsFinishStageOpen = false);

    [RelayCommand]
    private void BackFromFinishStage() => Dispatcher.UIThread.Post(Close);

    [RelayCommand]
    private void ContinueNextBook()
    {
        if (NextBook is { } book && OpenNextBook is { } openNext)
        {
            Dispatcher.UIThread.Post(() =>
            {
                EndReadingSession();
                openNext(book.BookId, book.Format);
            });
        }
    }
}
