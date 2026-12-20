using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Books;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class BookDetailScreenViewModel
{
    private int _tabBookId;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOverviewTab), nameof(IsChaptersTab), nameof(IsNotesTab), nameof(IsYourReadingTab), nameof(ShowStats))]
    private BookDetailTab _activeTab = BookDetailTab.Overview;

    public bool IsOverviewTab => ActiveTab == BookDetailTab.Overview;

    public bool IsChaptersTab => ActiveTab == BookDetailTab.Chapters;

    public bool IsNotesTab => ActiveTab == BookDetailTab.Notes;

    public bool IsYourReadingTab => ActiveTab == BookDetailTab.YourReading;

    [ObservableProperty]
    private bool _showChaptersTab;

    [ObservableProperty]
    private bool _showNotesTab;

    [RelayCommand]
    private void SetTab(BookDetailTab tab) => ActiveTab = tab;

    public ObservableCollection<BookStatTile> StatTiles { get; } = new();

    public ObservableCollection<BookReadingDay> ReadingDays { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowStats))]
    private bool _hasStats;

    public bool ShowStats => HasStats && IsYourReadingTab;

    private IReadOnlyList<BookNoteEntry> _allNotes = Array.Empty<BookNoteEntry>();

    public ObservableCollection<BookNoteEntry> Notes { get; } = new();

    [ObservableProperty]
    private BookNoteKindFilter _noteKindFilter = BookNoteKindFilter.All;

    [ObservableProperty]
    private BookHighlightColor? _noteColorFilter;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowNoNotes))]
    private bool _hasNotes;

    public bool ShowNoNotes => !HasNotes;

    public bool HasNoteMatches => Notes.Count > 0;

    public bool ShowNoNoteMatches => HasNotes && Notes.Count == 0;

    public bool HasHighlights => _allNotes.Any(n => n.Kind == BookNoteKind.Highlight);

    partial void OnNoteKindFilterChanged(BookNoteKindFilter value)
    {
        OnPropertyChanged(nameof(IsKindAll));
        OnPropertyChanged(nameof(IsKindHighlights));
        OnPropertyChanged(nameof(IsKindBookmarks));
        OnPropertyChanged(nameof(IsKindRegions));
        RefreshNotes();
    }

    partial void OnNoteColorFilterChanged(BookHighlightColor? value)
    {
        OnPropertyChanged(nameof(IsColorYellow));
        OnPropertyChanged(nameof(IsColorGreen));
        OnPropertyChanged(nameof(IsColorBlue));
        OnPropertyChanged(nameof(IsColorPink));
        RefreshNotes();
    }

    public bool IsKindAll => NoteKindFilter == BookNoteKindFilter.All;
    public bool IsKindHighlights => NoteKindFilter == BookNoteKindFilter.Highlights;
    public bool IsKindBookmarks => NoteKindFilter == BookNoteKindFilter.Bookmarks;
    public bool IsKindRegions => NoteKindFilter == BookNoteKindFilter.Regions;
    public bool IsColorYellow => NoteColorFilter == BookHighlightColor.Yellow;
    public bool IsColorGreen => NoteColorFilter == BookHighlightColor.Green;
    public bool IsColorBlue => NoteColorFilter == BookHighlightColor.Blue;
    public bool IsColorPink => NoteColorFilter == BookHighlightColor.Pink;

    [RelayCommand]
    private void SetNoteKindFilter(BookNoteKindFilter filter) => NoteKindFilter = filter;

    [RelayCommand]
    private void ToggleNoteColor(BookHighlightColor color) => NoteColorFilter = NoteColorFilter == color ? null : color;

    private void RefreshNotes()
    {
        Notes.Clear();
        foreach (var note in BookNotesBuilder.Filter(_allNotes, NoteKindFilter, NoteColorFilter))
        {
            Notes.Add(note);
        }

        OnPropertyChanged(nameof(HasNoteMatches));
        OnPropertyChanged(nameof(ShowNoNoteMatches));
    }

    [RelayCommand]
    private void OpenNote(BookNoteEntry? note)
    {
        if (note is null)
        {
            return;
        }

        _goReaderForBook(_bookId, _format, note.Kind == BookNoteKind.Region ? null : new BookPosition(note.ChapterIndex, note.BlockId));
    }

    [RelayCommand]
    private void DeleteNote(BookNoteEntry? note)
    {
        if (note is null)
        {
            return;
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            switch (note.Kind)
            {
                case BookNoteKind.Highlight:
                    context.BookHighlights.Where(h => h.Id == note.Id).ExecuteDelete();
                    break;
                case BookNoteKind.Bookmark:
                    context.BookBookmarks.Where(b => b.Id == note.Id).ExecuteDelete();
                    break;
                default:
                    context.BookAnnotationImages.Where(r => r.Id == note.Id).ExecuteDelete();
                    break;
            }
        }

        Dispatcher.UIThread.Post(() =>
        {
            _allNotes = _allNotes.Where(n => !(n.Kind == note.Kind && n.Id == note.Id)).ToList();
            Bookmarks.Remove(Bookmarks.FirstOrDefault(b => note.Kind == BookNoteKind.Bookmark && b.Id == note.Id)!);
            HasBookmarks = Bookmarks.Count > 0;
            HasNotes = _allNotes.Count > 0;
            ShowNotesTab = HasNotes || _format == BookFormat.Pdf;
            OnPropertyChanged(nameof(HasHighlights));
            RefreshNotes();
        });
    }

    public Action<string>? GoBooksForAuthor { get; set; }

    [RelayCommand]
    private void OpenAuthor()
    {
        if (HasAuthor)
        {
            GoBooksForAuthor?.Invoke(Author.Trim());
        }
    }

    private void LoadTabData(Book book, IReadOnlyList<string> chapterTitles)
    {
        if (book.Id != _tabBookId)
        {
            _tabBookId = book.Id;
            ActiveTab = BookDetailTab.Overview;
            NoteKindFilter = BookNoteKindFilter.All;
            NoteColorFilter = null;
        }

        _allNotes = BookNotesBuilder.Build(book.Highlights, book.Bookmarks, book.AnnotationImages, chapterTitles);
        HasNotes = _allNotes.Count > 0;
        ShowNotesTab = HasNotes || book.Format == BookFormat.Pdf;
        ShowChaptersTab = book.Format != BookFormat.Pdf && HasChapters;
        OnPropertyChanged(nameof(HasHighlights));
        RefreshNotes();

        if ((IsNotesTab && !ShowNotesTab) || (IsChaptersTab && !ShowChaptersTab) || (IsYourReadingTab && !HasStats))
        {
            ActiveTab = BookDetailTab.Overview;
        }

        LoadStats(book);
        LoadJacket(book);
    }

    private void LoadStats(Book book)
    {
        StatTiles.Clear();

        List<ReadingEvent> events;
        using (var context = PaperbunkrDb.CreateContext())
        {
            events = context.ReadingEvents
                .AsNoTracking()
                .Where(e => e.ItemType == ReadingItemType.Novel && e.ItemId == book.Id)
                .ToList();
        }

        ReadingDays.Clear();
        DateTime today = DateTime.Today;
        var secondsByDate = events.Where(e => e.Kind == ReadingEventKind.Opened && e.ActiveSeconds > 0)
            .GroupBy(e => e.TimestampUtc.ToLocalTime().Date)
            .ToDictionary(group => group.Key, group => group.Sum(e => (long)(e.ActiveSeconds ?? 0)));
        long maxSeconds = secondsByDate.Where(entry => entry.Key >= today.AddDays(-29) && entry.Key <= today)
            .Select(entry => entry.Value).DefaultIfEmpty(0).Max();
        for (int offset = 29; offset >= 0; offset--)
        {
            DateTime date = today.AddDays(-offset);
            long seconds = secondsByDate.GetValueOrDefault(date);
            double height = maxSeconds > 0 && seconds > 0 ? Math.Max(4, 120d * seconds / maxSeconds) : 2;
            ReadingDays.Add(new BookReadingDay(height, seconds > 0, $"{date:MMM d}: {Math.Round(seconds / 60d):N0} minutes"));
        }

        var stats = BookReadingStatsResolver.Compute(events, book.CharacterCount, BookProgress.Compute(book), book.Status == BookReadingStatus.Finished);
        _timeLeft = stats.TimeLeft;
        if (stats.HasAny)
        {
            StatTiles.Add(new BookStatTile("Sessions", stats.Sessions.ToString("N0", CultureInfo.CurrentCulture)));
            if (stats.ActiveTime > TimeSpan.Zero)
            {
                StatTiles.Add(new BookStatTile("Time read", FormatDuration(stats.ActiveTime)));
            }

            if (stats.LastReadUtc is { } last)
            {
                StatTiles.Add(new BookStatTile("Last read", last.ToLocalTime().ToString("MMM d, yyyy", CultureInfo.CurrentCulture)));
            }

            if (stats.FirstReadUtc is { } first && stats.Sessions > 1)
            {
                StatTiles.Add(new BookStatTile("First read", first.ToLocalTime().ToString("MMM d, yyyy", CultureInfo.CurrentCulture)));
            }

            if (stats.CharsPerMinute is { } pace)
            {
                StatTiles.Add(new BookStatTile("Pace", $"{pace * 60d / ReadingPageMathCharsPerPage:0} pages/hour"));
            }

            if (stats.TimeLeft is { } left)
            {
                StatTiles.Add(new BookStatTile("Time left", $"About {FormatDuration(left)}"));
            }
        }

        HasStats = StatTiles.Count > 0;
    }

    private const double ReadingPageMathCharsPerPage = Paperbunkr.Data.Metadata.ReadingPageMath.EpubCharsPerPage;

    internal static string FormatDuration(TimeSpan span)
    {
        int minutes = (int)Math.Round(span.TotalMinutes);
        if (minutes < 60)
        {
            return $"{Math.Max(minutes, 1)}m";
        }

        int hours = minutes / 60;
        int rest = minutes % 60;
        return rest == 0 ? $"{hours}h" : $"{hours}h {rest}m";
    }
}

public sealed record BookReadingDay(double Height, bool HasReading, string Label)
{
    public double Opacity => HasReading ? 1 : 0.2;
}
