using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public partial class InsightsScreenViewModel
{
    public const int ShelfShort = 60;
    public const int ShelfMedium = 120;
    public const int ShelfYear = 365;

    private IReadOnlyList<ReadingDay> _allDays = Array.Empty<ReadingDay>();

    [ObservableProperty]
    private int _shelfSpan = ShelfMedium;

    public IReadOnlyList<ReadingDay> ShelfDays => _allDays.Count <= ShelfSpan ? _allDays : _allDays.Skip(_allDays.Count - ShelfSpan).ToList();

    public IReadOnlyList<ReadingDay> AllDays => _allDays;

    public bool IsShelfShort => ShelfSpan == ShelfShort;

    public bool IsShelfMedium => ShelfSpan == ShelfMedium;

    public bool IsShelfYear => ShelfSpan == ShelfYear;

    [RelayCommand]
    private void SetShelfSpan(string span) => ShelfSpan = int.Parse(span, CultureInfo.InvariantCulture);

    partial void OnShelfSpanChanged(int value) => RaiseStage();

    private DateOnly Today => DateOnly.FromDateTime(_nowUtc().ToLocalTime());

    private IEnumerable<ReadingDay> MonthDays(DateOnly anyDayInMonth, int throughDay)
        => _allDays.Where(d => d.Date.Year == anyDayInMonth.Year && d.Date.Month == anyDayInMonth.Month && d.Date.Day <= throughDay);

    public string MonthEyebrow => $"{Today.ToString("MMMM", CultureInfo.CurrentCulture)} so far".ToUpper(CultureInfo.CurrentCulture);

    public int MonthPages => MonthDays(Today, Today.Day).Sum(d => d.Pages);

    public string MonthPagesText => MonthPages.ToString("N0", CultureInfo.CurrentCulture);

    public string MonthUnitText => MonthPages == 1 ? "PAGE" : "PAGES";

    public string MonthSentence
    {
        get
        {
            var today = _allDays.LastOrDefault();
            string todayText = today is null || today.Items == 0
                ? "Nothing read today yet."
                : $"Today: {today.Pages:N0} {(today.Pages == 1 ? "page" : "pages")}, {today.Items:N0} {(today.Items == 1 ? "item" : "items")}.";

            var previous = Today.AddMonths(-1);
            int before = MonthDays(previous, Today.Day).Sum(d => d.Pages);
            if (before <= 0)
            {
                return todayText;
            }

            int change = (int)Math.Round((MonthPages - before) * 100.0 / before);
            string name = previous.ToString("MMMM", CultureInfo.CurrentCulture);
            string comparison = change == 0
                ? $"Level with the same days in {name}."
                : $"{Math.Abs(change)}% {(change > 0 ? "ahead of" : "behind")} the same days in {name}.";
            return $"{comparison} {todayText}";
        }
    }

    private (int Current, int Longest) Streak()
    {
        int longest = 0, run = 0;
        foreach (var day in _allDays)
        {
            run = day.Items > 0 ? run + 1 : 0;
            longest = Math.Max(longest, run);
        }

        int current = 0;
        for (int i = _allDays.Count - 1; i >= 0; i--)
        {
            if (_allDays[i].Items > 0)
            {
                current++;
            }
            else if (i != _allDays.Count - 1)
            {
                break;
            }
        }

        return (current, longest);
    }

    public string StreakValue => Streak().Current == 1 ? "1 day" : $"{Streak().Current} days";

    public string StreakCaption => $"reading streak · best {Streak().Longest}";

    public string FinishedValue => ShelfDays.Sum(d => d.Finished).ToString("N0", CultureInfo.CurrentCulture);

    public string FinishedCaption => $"finished in {ShelfSpan} days";

    public string PagesPerDayValue => ShelfDays.Count == 0
        ? "0"
        : Math.Round(ShelfDays.Sum(d => d.Pages) / (double)ShelfDays.Count).ToString("N0", CultureInfo.CurrentCulture);

    public bool IsShelfEmpty => _allDays.All(d => d.Items == 0);

    public bool IsStageBlank => IsShelfEmpty && !Goals.HasGoals && ContinueEmpty && !HasRecommendations;

    public string ShelfStartText => ShelfDays.Count == 0 ? string.Empty : ShelfDays[0].Date.ToString("ddd d MMM", CultureInfo.CurrentCulture);

    public IReadOnlyList<AttentionRow> OtherContinueRows => ContinueRows.Skip(1).ToList();

    public bool HasOtherContinueRows => ContinueRows.Count > 1;

    private void ApplyDays(IReadOnlyList<ReadingDay> days)
    {
        _allDays = days;
        RaiseStage();
        OnPropertyChanged(nameof(AllDays));
    }

    private void RaiseStage()
    {
        foreach (var name in new[]
        {
            nameof(ShelfDays), nameof(IsShelfShort), nameof(IsShelfMedium), nameof(IsShelfYear), nameof(MonthEyebrow), nameof(MonthPagesText),
            nameof(MonthUnitText), nameof(MonthSentence), nameof(StreakValue), nameof(StreakCaption), nameof(FinishedValue), nameof(FinishedCaption),
            nameof(PagesPerDayValue), nameof(IsShelfEmpty), nameof(IsStageBlank), nameof(ShelfStartText), nameof(OtherContinueRows), nameof(HasOtherContinueRows),
        })
        {
            OnPropertyChanged(name);
        }
    }

    [ObservableProperty]
    private bool _isDayDrawerOpen;

    [ObservableProperty]
    private DateOnly? _drawerDate;

    [ObservableProperty]
    private string _drawerTitle = string.Empty;

    [ObservableProperty]
    private string _drawerSummary = string.Empty;

    public ObservableCollection<DayItemRow> DrawerItems { get; } = new();

    public bool DrawerIsEmpty => DrawerItems.Count == 0;

    public bool CanStepForward => DrawerDate is { } d && d < Today;

    [RelayCommand]
    private void OpenDay(DateOnly date)
    {
        ShowDay(date);
        IsDayDrawerOpen = true;
    }

    [RelayCommand]
    private void CloseDay() => IsDayDrawerOpen = false;

    [RelayCommand]
    private void PreviousDay()
    {
        if (DrawerDate is { } d)
        {
            ShowDay(d.AddDays(-1));
        }
    }

    [RelayCommand]
    private void NextDay()
    {
        if (DrawerDate is { } d && d < Today)
        {
            ShowDay(d.AddDays(1));
        }
    }

    private void ShowDay(DateOnly date)
    {
        DrawerDate = date;
        DrawerTitle = date.ToString("ddd d MMM", CultureInfo.CurrentCulture);
        DrawerItems.Clear();

        using (var context = PaperbunkrDb.CreateContext())
        {
            var items = ReadingDaysResolver.Detail(context, date);
            var issueIds = items.Where(i => i.ItemType == ReadingItemType.Comic).Select(i => i.ItemId).ToList();
            var bookIds = items.Where(i => i.ItemType == ReadingItemType.Novel).Select(i => i.ItemId).ToList();
            var issues = context.Issues.IgnoreQueryFilters().AsNoTracking().Where(i => issueIds.Contains(i.Id))
                .ToDictionary(i => i.Id);
            var books = context.Books.AsNoTracking().Where(b => bookIds.Contains(b.Id)).ToDictionary(b => b.Id);

            foreach (var item in items)
            {
                bool isBook = item.ItemType == ReadingItemType.Novel;
                string? cover = null;
                BookFormat format = BookFormat.Epub;
                bool exists;
                if (isBook)
                {
                    exists = books.TryGetValue(item.ItemId, out var book);
                    if (book is not null)
                    {
                        cover = CoverFingerprint.Stem(book.Id, book.FilePath, null);
                        format = book.Format;
                    }
                }
                else
                {
                    exists = issues.TryGetValue(item.ItemId, out var issue);
                    if (issue is not null)
                    {
                        cover = CoverFingerprint.Stem(issue.Id, issue.FilePath, issue.FileSize);
                    }
                }

                string title = string.IsNullOrWhiteSpace(item.Title) ? "Removed item" : item.Title;
                if (!string.IsNullOrWhiteSpace(item.Label))
                {
                    title = $"{title} {item.Label}";
                }

                var parts = new List<string> { item.FirstLocal.ToString("t", CultureInfo.CurrentCulture) };
                if (item.Pages > 0)
                {
                    parts.Add(item.Pages == 1 ? "1 page" : $"{item.Pages:N0} pages");
                }

                if (item.Finished)
                {
                    parts.Add("finished");
                }

                DrawerItems.Add(new DayItemRow(item.ItemId, title, string.Join(" · ", parts), cover, isBook, format, exists));
            }

            int pages = items.Sum(i => i.Pages);
            int finished = items.Count(i => i.Finished);
            DrawerSummary = items.Count == 0
                ? "Nothing read that day."
                : pages == 0 && items.All(i => i.IsImported)
                ? "From imported history"
                : $"{pages:N0} {(pages == 1 ? "page" : "pages")} · {items.Count:N0} {(items.Count == 1 ? "item" : "items")}{(finished > 0 ? $" · {finished:N0} finished" : string.Empty)}";
        }

        OnPropertyChanged(nameof(DrawerIsEmpty));
        OnPropertyChanged(nameof(CanStepForward));
    }

    [RelayCommand]
    private void ReadDayItem(DayItemRow? row)
    {
        if (row is not { Exists: true })
        {
            return;
        }

        IsDayDrawerOpen = false;
        if (row.IsBook)
        {
            _goReaderForBook(row.ItemId, row.Format);
        }
        else
        {
            _goReaderForIssue(row.ItemId);
        }
    }

    [ObservableProperty]
    private string _healthStatus = string.Empty;

    public bool HasHealthStatus => HealthStatus.Length > 0;

    partial void OnHealthStatusChanged(string value) => OnPropertyChanged(nameof(HasHealthStatus));

    private static GapRow BuildGapRow(CollectionGap gap, string? coverKey, bool tracked)
    {
        var missing = gap.MissingNumbers.ToHashSet();
        var all = gap.OwnedNumbers.Concat(gap.MissingNumbers).ToList();
        IReadOnlyList<GapSlot> slots = Array.Empty<GapSlot>();
        if (all.Count > 0)
        {
            int first = all.Min();
            int last = all.Max();
            slots = Enumerable.Range(first, Math.Min(last - first + 1, 400))
                .Select(n => new GapSlot(n, missing.Contains(n)))
                .ToList();
        }

        return new GapRow(gap.SeriesName, FormatMissing(gap.MissingNumbers), gap.SeriesId, coverKey)
        {
            MissingNumbers = gap.MissingNumbers,
            Slots = slots,
            IsTracked = tracked,
        };
    }

    [RelayCommand]
    private void Want(GapRow? row)
    {
        if (row is null)
        {
            return;
        }

        int requested = 0;
        using (var context = PaperbunkrDb.CreateContext())
        {
            var watched = context.WatchedSeries.FirstOrDefault(w => w.SeriesId == row.SeriesId);
            if (watched is not null)
            {
                var wanted = row.MissingNumbers.Select(n => n.ToString(CultureInfo.InvariantCulture)).ToList();
                foreach (var issue in WantedService.GetMissing(context, watched).Where(c => wanted.Any(n => IssueNumbers.Equal(n, c.IssueNumber))))
                {
                    WantedService.Request(context, watched, issue);
                    requested++;
                }
            }
        }

        if (requested == 0)
        {
            _goDetailForSeries(row.SeriesId);
            return;
        }

        row.IsRequested = true;
        HealthStatus = $"Added {requested} {(requested == 1 ? "issue" : "issues")} of {row.Title} to Wanted.";
    }

    [ObservableProperty]
    private bool _isHelpOpen;

    [RelayCommand]
    private void ShowHelp() => IsHelpOpen = true;

    [RelayCommand]
    private void CloseHelp() => IsHelpOpen = false;

    [ObservableProperty]
    private bool _isCountingNoteOpen;

    [RelayCommand]
    private void ShowCountingNote() => IsCountingNoteOpen = true;

    [RelayCommand]
    private void CloseCountingNote() => IsCountingNoteOpen = false;

    [ObservableProperty]
    private bool _isStoryOpen;

    [ObservableProperty]
    private int _storyIndex;

    public IReadOnlyList<StorySlide> StorySlides { get; private set; } = Array.Empty<StorySlide>();

    public StorySlide? CurrentSlide => StoryIndex >= 0 && StoryIndex < StorySlides.Count ? StorySlides[StoryIndex] : null;

    public IReadOnlyList<bool> StoryDots => Enumerable.Range(0, StorySlides.Count).Select(i => i <= StoryIndex).ToList();

    partial void OnStoryIndexChanged(int value)
    {
        OnPropertyChanged(nameof(CurrentSlide));
        OnPropertyChanged(nameof(StoryDots));
    }

    [RelayCommand]
    private void PlayStory()
    {
        if (Recap.Snapshot is not { } snapshot || Recap.Tiles.Count < 9)
        {
            return;
        }

        StorySlides = new[]
        {
            new StorySlide("You finished", Recap.ItemsFinishedTile.Value, $"{(snapshot.ItemsFinished == 1 ? "item" : "items")} in {snapshot.Year}"),
            new StorySlide("That is", Recap.PagesReadTile.Value, "pages"),
            new StorySlide("Your longest run", Recap.LongestStreakTile.Value, "without missing a day"),
            new StorySlide("The series that owned you", Recap.TopSeriesTile.Value, string.Empty),
            new StorySlide("You gave your heart to", Recap.HighestRatedTile.Value, "highest rated"),
            new StorySlide("See you next year", "Keep reading", "Esc to close"),
        };
        OnPropertyChanged(nameof(StorySlides));
        StoryIndex = 0;
        OnStoryIndexChanged(0);
        IsStoryOpen = true;
    }

    [RelayCommand]
    private void StoryNext()
    {
        if (StorySlides.Count > 0)
        {
            StoryIndex = (StoryIndex + 1) % StorySlides.Count;
        }
    }

    [RelayCommand]
    private void StoryBack()
    {
        if (StorySlides.Count > 0)
        {
            StoryIndex = (StoryIndex + StorySlides.Count - 1) % StorySlides.Count;
        }
    }

    [RelayCommand]
    private void CloseStory() => IsStoryOpen = false;

    public bool CloseTopLayer()
    {
        if (IsStoryOpen)
        {
            IsStoryOpen = false;
        }
        else if (IsDayDrawerOpen)
        {
            IsDayDrawerOpen = false;
        }
        else if (IsHelpOpen)
        {
            IsHelpOpen = false;
        }
        else if (IsCountingNoteOpen)
        {
            IsCountingNoteOpen = false;
        }
        else
        {
            return false;
        }

        return true;
    }

    public event Action? CommandBoxRequested;

    [RelayCommand]
    private void OpenCommandBox() => CommandBoxRequested?.Invoke();
}

public sealed record DayItemRow(int ItemId, string Title, string Detail, string? CoverKey, bool IsBook, BookFormat Format, bool Exists)
{
    public bool IsIssue => !IsBook;
}

public sealed record GapSlot(int Number, bool IsMissing)
{
    public string Tip => $"#{Number} {(IsMissing ? "missing" : "owned")}";
}

public sealed record StorySlide(string Eyebrow, string Big, string Sub);
