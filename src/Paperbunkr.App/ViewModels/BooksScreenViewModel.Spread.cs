using System;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Books;
using Paperbunkr.Data;
using Paperbunkr.Data.Books;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class BooksScreenViewModel
{
    public Action<int, BookFormat>? GoReaderForBook { get; set; }

    public Action? GoInsights { get; set; }

    public Func<DateTime> UtcNow { get; set; } = () => DateTime.UtcNow;

    [ObservableProperty]
    private BookSpreadModel? _spread;

    public ObservableCollection<BookCardSample> Nightstand { get; } = new();

    [ObservableProperty]
    private string? _thisWeekLine;

    public bool HasNightstand => Nightstand.Count > 0;

    public bool HasThisWeek => !string.IsNullOrWhiteSpace(ThisWeekLine);

    public bool ShowSpread =>
        Spread is not null
        && ActiveStatusTab == BooksStatusTab.All
        && !HasSearch
        && !HasActiveShelf
        && !HasAuthorFilter
        && _allCards.Count > 0;

    partial void OnSpreadChanged(BookSpreadModel? value) => OnPropertyChanged(nameof(ShowSpread));

    partial void OnThisWeekLineChanged(string? value) => OnPropertyChanged(nameof(HasThisWeek));

    private void RefreshSpread()
    {
        Nightstand.Clear();
        var pick = BooksSpreadResolver.PickSpread(_allCards);
        if (pick is not { } chosen)
        {
            Spread = null;
            ThisWeekLine = null;
            OnPropertyChanged(nameof(HasNightstand));
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var book = context.Books.AsNoTracking().FirstOrDefault(b => b.Id == chosen.Card.BookId);
        string? newestHighlight = context.BookHighlights.AsNoTracking()
            .Where(h => h.BookId == chosen.Card.BookId)
            .OrderByDescending(h => h.Id)
            .Select(h => h.Excerpt)
            .FirstOrDefault();
        var bookEvents = context.ReadingEvents.AsNoTracking()
            .Where(e => e.ItemType == ReadingItemType.Novel)
            .ToList();

        string meta = string.Empty;
        string? quote = null;
        if (book is not null)
        {
            quote = BooksSpreadResolver.PickQuote(book.LastExcerpt, newestHighlight, Services.Books.SynopsisText.Clean(book.Summary));
            double progress = BookProgress.Compute(book);
            var stats = BookReadingStatsResolver.Compute(bookEvents.Where(e => e.ItemId == book.Id), book.CharacterCount, progress,
                book.Status == BookReadingStatus.Finished);
            meta = chosen.Mode == BookSpreadMode.NowReading
                ? BooksSpreadResolver.BuildMetaLine(book.LastChapterIndex + 1, book.ChapterCount, progress, stats.TimeLeft)
                : string.Empty;
        }

        Spread = new BookSpreadModel(chosen.Card, chosen.Mode, quote, meta);
        foreach (var card in BooksSpreadResolver.PickNightstand(_allCards, chosen.Card.BookId))
        {
            Nightstand.Add(card);
        }

        ThisWeekLine = BooksSpreadResolver.BuildThisWeekLine(bookEvents, UtcNow());
        OnPropertyChanged(nameof(HasNightstand));
    }

    [RelayCommand]
    private void ContinueSpread()
    {
        if (Spread?.Card is { } card)
        {
            GoReaderForBook?.Invoke(card.BookId, card.Format);
        }
    }

    [RelayCommand]
    private void OpenSpreadBook(BookCardSample? card)
    {
        var target = card ?? Spread?.Card;
        if (target is { IsGhost: false })
        {
            _goBookDetail(target.BookId);
        }
    }

    [RelayCommand]
    private void OpenInsights() => GoInsights?.Invoke();
}
