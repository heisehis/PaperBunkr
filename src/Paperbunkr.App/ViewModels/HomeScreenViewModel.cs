using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels.Home;
using Paperbunkr.Data;
using Paperbunkr.Data.Collections;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public sealed partial class BecauseSeedChip : ObservableObject
{
    public BecauseSeedChip(BecauseYouReadRow row) => Row = row;

    public BecauseYouReadRow Row { get; }

    public string Name => Row.SeedSeriesName;

    [ObservableProperty]
    private bool _isSelected;
}

public partial class HomeScreenViewModel : ViewModelBase
{
    public const int PicksCount = TodaysPicksResolver.DefaultCount;

    private readonly Action<int> _goDetailForSeries;
    private readonly Action<int> _goReaderForIssue;
    private readonly Action<string> _goLibraryWithSearch;
    private readonly Action<int, int> _goReaderForIssueInReadingList;
    private readonly Action<int, BookFormat> _goReaderForBook;

    private readonly Action<int>? _goBookDetail;
    private readonly Action _goWanted;
    private readonly Action<int> _goLibraryWithCollection;
    private readonly Action _goInsights;
    private readonly Action _goBooks;
    private readonly Action _goReadingLists;
    private readonly Action<string> _goPreferencesAnchor;
    private readonly IToastHost? _toastHost;
    private readonly Func<DateTime> _localNow;
    private readonly Random _random = new();
    private readonly DispatcherTimer _phaseTimer;
    private readonly ThemeService _themeService;
    private readonly IHomePickSkipStore _skipStore;
    private readonly Dictionary<string, HomeSectionViewModel> _sectionsByKey;
    private readonly List<LongboxPickViewModel> _spares = new();
    private readonly HashSet<int> _packedSeries = new();

    private IReadOnlyList<string> _visibleKeys = HomeSectionKey.Default.Where(k => !HomeSectionKey.DefaultHidden.Contains(k)).ToList();
    private bool _seasonalEnabled;
    private bool _hadPicks;
    private int _reshuffle;

    public HomeScreenViewModel(Action<int> goDetailForSeries, Action<int> goReaderForIssue, Action<string> goLibraryWithSearch,
        Action<int, int> goReaderForIssueInReadingList, Action<int, BookFormat> goReaderForBook, Action<int>? goLibraryWithCollection = null,
        ThemeService? themeService = null, bool loadOnConstruction = true, IToastHost? toastHost = null, Action? goInsights = null,
        Action<string>? goPreferencesAnchor = null, Func<DateTime>? localNow = null, Action<int>? goBookDetail = null, Action? goWanted = null,
        IHomePickSkipStore? skipStore = null, Action<string>? runAction = null, Action? openCommandBox = null, Action? goBooks = null, Action? goReadingLists = null)
    {
        _goWanted = goWanted ?? (() => { });
        _goBookDetail = goBookDetail;
        _goDetailForSeries = goDetailForSeries;
        _goReaderForIssue = goReaderForIssue;
        _goLibraryWithSearch = goLibraryWithSearch;
        _goReaderForIssueInReadingList = goReaderForIssueInReadingList;
        _goReaderForBook = goReaderForBook;
        _goLibraryWithCollection = goLibraryWithCollection ?? (_ => { });
        _goInsights = goInsights ?? (() => { });
        _goBooks = goBooks ?? (() => { });
        _goReadingLists = goReadingLists ?? (() => { });
        _goPreferencesAnchor = goPreferencesAnchor ?? (_ => { });
        _toastHost = toastHost;
        _localNow = localNow ?? (() => DateTime.Now);
        _skipStore = skipStore ?? new HomePickSkipStore();
        RunAction = runAction ?? (_ => { });
        CommandBoxRequested = openCommandBox;
        _themeService = themeService ?? new ThemeService();
        _themeService.ThemeApplied += OnThemeApplied;

        ContinueReading = new ObservableCollection<HomeResumeCard>();
        BecauseYouRead = new ObservableCollection<BecauseYouReadRow>();
        Collections = new ObservableCollection<HomeCollectionCard>();
        Sections = new ObservableCollection<HomeSectionViewModel>();
        Customize = new HomePreferencesViewModel(PaperbunkrDb.CreateContext);
        Customize.LayoutChanged += OnLayoutChanged;

        _sectionsByKey = new Dictionary<string, HomeSectionViewModel>
        {
            [HomeSectionKey.Spotlight] = new TodaysPicksSectionViewModel(this),
            [HomeSectionKey.NeedsAttention] = new NeedsAttentionSectionViewModel(this),
            [HomeSectionKey.ContinueReading] = new ContinueReadingSectionViewModel(this),
            [HomeSectionKey.UpNext] = new UpNextSectionViewModel(this),
            [HomeSectionKey.PullListThisWeek] = new PullListThisWeekSectionViewModel(this),
            [HomeSectionKey.RecentlyAdded] = new JustArrivedSectionViewModel(this),
            [HomeSectionKey.BookUpNext] = new BookShelfSectionViewModel(this),
            [HomeSectionKey.Collections] = new CollectionsSectionViewModel(this),
            [HomeSectionKey.BecauseYouRead] = new BecauseYouReadSectionViewModel(this),
            [HomeSectionKey.ReadingList] = new ReadingListSectionViewModel(this),
        };

        _phaseTimer = new DispatcherTimer();
        _phaseTimer.Tick += (_, _) =>
        {
            _phaseTimer.Stop();
            UpdateMasthead();
        };

        UpdateMasthead();

        if (loadOnConstruction)
        {
            LoadFromDatabase();
        }
    }

    internal Action<string> RunAction { get; set; }

    internal Action? CommandBoxRequested { get; set; }

    public HomePreferencesViewModel Customize { get; }

    public ObservableCollection<HomeSectionViewModel> Sections { get; }

    [ObservableProperty]
    private bool _allSectionsHidden;

    [ObservableProperty]
    private bool _isCustomizeOpen;

    [ObservableProperty]
    private bool _isHelpOpen;

    [RelayCommand]
    private void OpenHomePreferences() => _goPreferencesAnchor("appearance.home");

    [RelayCommand]
    private void OpenCustomize()
    {
        Customize.Load();
        IsHelpOpen = false;
        IsCustomizeOpen = true;
    }

    [RelayCommand]
    private void CloseCustomize() => IsCustomizeOpen = false;

    [RelayCommand]
    private void OpenHelp()
    {
        IsCustomizeOpen = false;
        IsHelpOpen = true;
    }

    [RelayCommand]
    private void CloseHelp() => IsHelpOpen = false;

    [RelayCommand]
    private void OpenCommandBox() => CommandBoxRequested?.Invoke();

    [RelayCommand]
    private void AddFolder() => RunAction("addFolder");

    [RelayCommand]
    private void ImportFiles() => RunAction("importFiles");

    private void OnLayoutChanged(bool visibilityChanged)
    {
        if (visibilityChanged)
        {
            _ = LoadFromDatabaseAsync();
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();
        _visibleKeys = HomeLayout.Resolve(settings.HomeSectionOrder, settings.HomeHiddenSections).Visible;
        RebuildSections();
    }

    private void RebuildSections()
    {
        var wanted = _visibleKeys
            .Where(k => k != HomeSectionKey.NeedsAttention || NeedsAttention is not null)
            .Where(k => k != HomeSectionKey.UpNext || UpNext.Count > 0)
            .Where(k => k != HomeSectionKey.BookUpNext || BookUpNext.Count > 0 || BookRecentlyAdded.Count > 0)
            .Select(k => _sectionsByKey[k])
            .ToList();

        if (!Sections.SequenceEqual(wanted))
        {
            ReplaceAll(Sections, wanted);
        }

        AllSectionsHidden = _visibleKeys.Count == 0;
    }

    [ObservableProperty]
    private string _greeting = string.Empty;

    [ObservableProperty]
    private string _subline = string.Empty;

    [ObservableProperty]
    private bool _isLibraryEmpty;

    [ObservableProperty]
    private bool _hasSeason;

    [ObservableProperty]
    private FluentIcons.Common.Symbol _seasonIcon = FluentIcons.Common.Symbol.Star;

    [ObservableProperty]
    private string? _seasonLabel;

    [ObservableProperty]
    private IBrush _greetingBrush = Brushes.White;

    private void UpdateMasthead()
    {
        DateTime now = _localNow();
        var phase = DayPhase.For(now);
        Greeting = IsLibraryEmpty ? "Welcome" : DayPhase.Greeting(phase);

        var season = _seasonalEnabled ? SeasonalCalendar.ActiveOn(DateOnly.FromDateTime(now)) : null;
        HasSeason = season is not null;
        Color text = ResourceColor("PbTextColor", Colors.White);

        if (season is Season active)
        {
            SeasonIcon = SeasonalCalendar.Icon(active);
            SeasonLabel = SeasonalCalendar.Label(active);
            GreetingBrush = new SolidColorBrush(ResourceColor(SeasonalCalendar.TintResourceKey(active), Colors.Goldenrod));
        }
        else
        {
            SeasonLabel = null;
            GreetingBrush = new SolidColorBrush(text);
        }

        _phaseTimer.Stop();
        var wait = DayPhase.NextBoundary(now) - now;
        _phaseTimer.Interval = wait > TimeSpan.Zero ? wait + TimeSpan.FromSeconds(1) : TimeSpan.FromMinutes(1);
        _phaseTimer.Start();
    }

    internal static string BuildSubline(bool libraryEmpty, WeekCounts counts)
    {
        if (libraryEmpty)
        {
            return "Add some books to get started";
        }

        var parts = new List<string>();
        if (counts.NewSinceMonday > 0)
        {
            parts.Add($"{counts.NewSinceMonday} new since Monday");
        }

        if (counts.ReleasesThisWeek > 0)
        {
            parts.Add($"{counts.ReleasesThisWeek} out this week");
        }

        return parts.Count == 0 ? "A quiet week" : string.Join(", ", parts);
    }

    private static Color ResourceColor(string key, Color fallback)
        => Application.Current is { } app && app.TryGetResource(key, null, out var value) && value is Color color ? color : fallback;

    [ObservableProperty]
    private Color _pickAccentColor = SpotlightAccentSampler.FallbackColor;

    [ObservableProperty]
    private bool _playEntranceAnimation;

    public ObservableCollection<LongboxPickViewModel> Picks { get; } = new();

    [ObservableProperty]
    private int _selectedPickIndex;

    public LongboxPickViewModel? SelectedPick =>
        SelectedPickIndex >= 0 && SelectedPickIndex < Picks.Count ? Picks[SelectedPickIndex] : null;

    public bool HasPicks => Picks.Count > 0;

    public bool IsPicksFinished => Picks.Count == 0 && _hadPicks && !IsLibraryEmpty;

    public bool IsAllCaughtUp => Picks.Count == 0 && !_hadPicks && !IsLibraryEmpty;

    public string PickPosition => Picks.Count == 0 ? string.Empty : $"{SelectedPickIndex + 1} / {Picks.Count}";

    public string PicksSubline => $"{Picks.Count} {(Picks.Count == 1 ? "book" : "books")} set aside · {_localNow().ToString("dddd d MMMM", CultureInfo.InvariantCulture)}";

    partial void OnSelectedPickIndexChanged(int value)
    {
        SyncOpenPick();
        OnPropertyChanged(nameof(SelectedPick));
        OnPropertyChanged(nameof(PickPosition));
        UpdateAccent();
    }

    private void SyncOpenPick()
    {
        for (int i = 0; i < Picks.Count; i++)
        {
            Picks[i].IsOpen = i == SelectedPickIndex;
        }
    }

    private void RefreshGroupStarts()
    {
        PickGroup? last = null;
        foreach (var pick in Picks)
        {
            pick.IsGroupStart = last != pick.Pick.Group;
            last = pick.Pick.Group;
        }
    }

    private void UpdateAccent()
    {
        PickAccentColor = SelectedPick?.Sample.CoverImage is { } cover
            ? SpotlightAccentSampler.Sample(cover)
            : SpotlightAccentSampler.FallbackColor;
    }

    private void RaisePicksChanged()
    {
        RefreshGroupStarts();
        SyncOpenPick();
        OnPropertyChanged(nameof(HasPicks));
        OnPropertyChanged(nameof(IsPicksFinished));
        OnPropertyChanged(nameof(IsAllCaughtUp));
        OnPropertyChanged(nameof(PickPosition));
        OnPropertyChanged(nameof(PicksSubline));
        OnPropertyChanged(nameof(SelectedPick));
        UpdateAccent();
    }

    [RelayCommand]
    private void ActivatePick(LongboxPickViewModel? pick)
    {
        if (pick is null)
        {
            return;
        }

        int index = Picks.IndexOf(pick);
        if (index < 0)
        {
            return;
        }

        if (index == SelectedPickIndex)
        {
            _goReaderForIssue(pick.IssueId);
        }
        else
        {
            SelectedPickIndex = index;
        }
    }

    [RelayCommand]
    private void SelectPick(LongboxPickViewModel? pick)
    {
        if (pick is not null && Picks.IndexOf(pick) is int index and >= 0)
        {
            SelectedPickIndex = index;
        }
    }

    [RelayCommand]
    private void NextPick()
    {
        if (Picks.Count > 0)
        {
            SelectedPickIndex = (SelectedPickIndex + 1) % Picks.Count;
        }
    }

    [RelayCommand]
    private void PreviousPick()
    {
        if (Picks.Count > 0)
        {
            SelectedPickIndex = (SelectedPickIndex - 1 + Picks.Count) % Picks.Count;
        }
    }

    [RelayCommand]
    private void ReadPick(LongboxPickViewModel? pick)
    {
        pick ??= SelectedPick;
        if (pick is not null)
        {
            _goReaderForIssue(pick.IssueId);
        }
    }

    [RelayCommand]
    private void OpenPickDetails(LongboxPickViewModel? pick)
    {
        pick ??= SelectedPick;
        if (pick is not null)
        {
            _goDetailForSeries(pick.SeriesId);
        }
    }

    [RelayCommand]
    private void OpenAfterItem(HomeAfterItem? item)
    {
        if (item is not null)
        {
            _goDetailForSeries(item.SeriesId);
        }
    }

    [RelayCommand]
    private void ShowInLibrary(string? seriesName) => _goLibraryWithSearch(seriesName ?? string.Empty);

    private DateOnly LocalDate => DateOnly.FromDateTime(_localNow());

    [RelayCommand]
    private void SkipPick(LongboxPickViewModel? pick)
    {
        pick ??= SelectedPick;
        int index = pick is null ? -1 : Picks.IndexOf(pick);
        if (pick is null || index < 0)
        {
            return;
        }

        var day = LocalDate;
        _skipStore.Skip(pick.SeriesId, day);
        var spare = TakeSpare();
        RemovePick(pick, spare);
        _toastHost?.Show(new ToastRequest("Put back until tomorrow", pick.Sample.SeriesName, ToastSeverity.Info,
            new[] { new ToastAction("Undo", new RelayCommand(() => UndoSkip(pick, spare, index, day))) }));
    }

    private LongboxPickViewModel? TakeSpare()
    {
        if (_spares.Count == 0)
        {
            return null;
        }

        var spare = _spares[0];
        _spares.RemoveAt(0);
        return spare;
    }

    private void RemovePick(LongboxPickViewModel pick, LongboxPickViewModel? spare)
    {
        int index = Picks.IndexOf(pick);
        if (index < 0)
        {
            return;
        }

        Picks.RemoveAt(index);
        if (spare is not null)
        {
            Picks.Add(spare);
        }

        SelectedPickIndex = Picks.Count == 0 ? 0 : Math.Min(index, Picks.Count - 1);
        RaisePicksChanged();
    }

    private void UndoSkip(LongboxPickViewModel pick, LongboxPickViewModel? spare, int index, DateOnly day)
    {
        _skipStore.Restore(pick.SeriesId, day);
        if (spare is not null && Picks.Remove(spare))
        {
            _spares.Insert(0, spare);
        }

        Picks.Insert(Math.Min(index, Picks.Count), pick);
        SelectedPickIndex = Math.Min(index, Picks.Count - 1);
        RaisePicksChanged();
    }

    [RelayCommand]
    private void NotInterestedPick(LongboxPickViewModel? pick)
    {
        pick ??= SelectedPick;
        if (pick is null)
        {
            return;
        }

        if (!TryDismiss(pick.SeriesId, pick.Sample.SeriesName))
        {
            return;
        }

        var spare = TakeSpare();
        int index = Picks.IndexOf(pick);
        RemovePick(pick, spare);
        int seriesId = pick.SeriesId;
        RemoveRecommendation(seriesId);
        _toastHost?.Show(new ToastRequest("Hidden from recommendations", pick.Sample.SeriesName, ToastSeverity.Info,
            new[] { new ToastAction("Undo", new RelayCommand(() =>
            {
                RestoreDismissal(seriesId);
                if (spare is not null && Picks.Remove(spare))
                {
                    _spares.Insert(0, spare);
                }

                Picks.Insert(Math.Min(Math.Max(index, 0), Picks.Count), pick);
                SelectedPickIndex = Math.Min(Math.Max(index, 0), Picks.Count - 1);
                RaisePicksChanged();
                LoadFromDatabase();
            })) }));
    }

    [RelayCommand]
    private void PackAnother()
    {
        foreach (var pick in Picks)
        {
            _packedSeries.Add(pick.SeriesId);
        }

        _reshuffle++;
        using var context = PaperbunkrDb.CreateContext();
        var (picks, spares) = BuildPicks(context);
        ReplaceAll(Picks, picks);
        _spares.Clear();
        _spares.AddRange(spares);
        _hadPicks = picks.Count > 0;
        SelectedPickIndex = 0;
        RaisePicksChanged();
    }

    private (IReadOnlyList<LongboxPickViewModel> Picks, IReadOnlyList<LongboxPickViewModel> Spares) BuildPicks(PaperbunkrDbContext context)
    {
        var skipped = _skipStore.SkippedSeriesIds(LocalDate).Concat(_packedSeries).ToHashSet();
        var result = TodaysPicksResolver.Build(context, DateTime.UtcNow, LocalDate, skipped, PicksCount, _reshuffle);
        var ids = result.Picks.Concat(result.Spares)
            .SelectMany(p => p.After.Select(a => a.IssueId).Append(p.IssueId))
            .Distinct()
            .ToList();
        var issues = context.Issues.AsNoTracking().Include(i => i.Series).Where(i => ids.Contains(i.Id)).ToDictionary(i => i.Id);
        return (
            result.Picks.Where(p => issues.ContainsKey(p.IssueId)).Select(p => LongboxPickViewModel.Create(p, issues)).ToList(),
            result.Spares.Where(p => issues.ContainsKey(p.IssueId)).Select(p => LongboxPickViewModel.Create(p, issues)).ToList());
    }

    [ObservableProperty]
    private HomeAttentionCard? _needsAttention;

    public bool HasNeedsAttention => NeedsAttention is not null;

    partial void OnNeedsAttentionChanged(HomeAttentionCard? value) => OnPropertyChanged(nameof(HasNeedsAttention));

    [RelayCommand]
    private void OpenAttention()
    {
        if (NeedsAttention?.Attention is not { } attention)
        {
            return;
        }

        if (attention.ResumeIssueId is int issueId)
        {
            _goReaderForIssue(issueId);
        }
        else
        {
            _goDetailForSeries(attention.SeriesId);
        }
    }

    [RelayCommand]
    private void OpenInsights() => _goInsights();

    public ObservableCollection<HomeUpNextRow> UpNext { get; } = new();

    public bool HasUpNext => UpNext.Count > 0;

    [RelayCommand]
    private void OpenUpNext(HomeUpNextRow? row)
    {
        if (row is not null)
        {
            _goReaderForIssue(row.IssueId);
        }
    }

    public ObservableCollection<HomeResumeCard> ContinueReading { get; }

    public ObservableCollection<BecauseYouReadRow> BecauseYouRead { get; }

    public ObservableCollection<BecauseSeedChip> BecauseSeeds { get; } = new();

    public ObservableCollection<HomeCollectionCard> Collections { get; }

    public ObservableCollection<HomeArrivalDay> ArrivalDays { get; } = new();

    [ObservableProperty]
    private string _arrivalsSubline = string.Empty;

    public bool HasArrivals => ArrivalDays.Count > 0;

    public bool HasContinueReading => ContinueReading.Count > 0;

    public bool HasBecauseYouRead => BecauseYouRead.Count > 0;

    public bool HasCollections => Collections.Count > 0;

    public HomeCollectionCard? CollectionHero => Collections.FirstOrDefault(c => c.IsHero);

    public IReadOnlyList<HomeCollectionCard> ShelfCollections => Collections.Where(c => !c.IsHero).ToList();

    [ObservableProperty]
    private BecauseYouReadRow? _selectedBecauseRow;

    [RelayCommand]
    private void SelectBecauseSeed(BecauseSeedChip? chip)
    {
        if (chip is null)
        {
            return;
        }

        foreach (var other in BecauseSeeds)
        {
            other.IsSelected = ReferenceEquals(other, chip);
        }

        SelectedBecauseRow = chip.Row;
    }

    private void SyncBecauseSeeds(BecauseYouReadRow? keep)
    {
        BecauseSeeds.Clear();
        foreach (var row in BecauseYouRead)
        {
            BecauseSeeds.Add(new BecauseSeedChip(row));
        }

        var chip = BecauseSeeds.FirstOrDefault(c => ReferenceEquals(c.Row, keep)) ?? BecauseSeeds.FirstOrDefault();
        if (chip is not null)
        {
            SelectBecauseSeed(chip);
        }
        else
        {
            SelectedBecauseRow = null;
        }
    }

    [RelayCommand]
    private void ContinueCollection(HomeCollectionCard? card)
    {
        if (card?.ContinueIssueId is int issueId)
        {
            _goReaderForIssue(issueId);
        }
    }

    public ObservableCollection<HomeResumeCard> BookUpNext { get; } = new();

    public ObservableCollection<HomeResumeCard> BookRecentlyAdded { get; } = new();

    public bool HasBookUpNext => BookUpNext.Count > 0;

    public bool HasBookRecentlyAdded => BookRecentlyAdded.Count > 0;

    [RelayCommand]
    private void GoToBooks() => _goBooks();

    [RelayCommand]
    private void GoToReadingLists() => _goReadingLists();

    [RelayCommand]
    private void OpenBookRow(HomeResumeCard? card)
    {
        if (card?.Book is { } book)
        {
            if (_goBookDetail is { } detail)
            {
                detail(book.BookId);
            }
            else
            {
                _goReaderForBook(book.BookId, book.Format);
            }
        }
    }

    [RelayCommand]
    private void ReadBookRow(HomeResumeCard? card)
    {
        if (card?.Book is { } book)
        {
            _goReaderForBook(book.BookId, book.Format);
        }
    }

    [ObservableProperty]
    private ReadingListSpotlightSample? _readingListSpotlight;

    public bool HasReadingListSpotlight => ReadingListSpotlight is not null;

    partial void OnReadingListSpotlightChanged(ReadingListSpotlightSample? value) => OnPropertyChanged(nameof(HasReadingListSpotlight));

    [RelayCommand]
    private void OpenCollection(HomeCollectionCard? card)
    {
        if (card is not null)
        {
            _goLibraryWithCollection(card.Id);
        }
    }

    [RelayCommand]
    private void OpenResume(HomeResumeCard? card)
    {
        if (card?.Book is { } book)
        {
            _goReaderForBook(book.BookId, book.Format);
        }
        else if (card?.Comic is { } comic)
        {
            _goReaderForIssue(comic.ResumeIssueId);
        }
    }

    [RelayCommand]
    private void OpenContinueReading(int issueId) => _goReaderForIssue(issueId);

    [RelayCommand]
    private void OpenSeries(SeriesCardSample? card)
    {
        if (card is not null)
        {
            _goDetailForSeries(card.SeriesId);
        }
    }

    [RelayCommand]
    private void OpenArrival(HomeArrivalTile? tile)
    {
        if (tile is null)
        {
            return;
        }

        if (tile.BookId is int bookId)
        {
            if (_goBookDetail is { } detail)
            {
                detail(bookId);
            }
            else if (tile.BookFormat is BookFormat format)
            {
                _goReaderForBook(bookId, format);
            }
        }
        else if (tile.SeriesId is int seriesId)
        {
            _goDetailForSeries(seriesId);
        }
    }

    [RelayCommand]
    private void ReadArrival(HomeArrivalTile? tile)
    {
        if (tile is null)
        {
            return;
        }

        if (tile.BookId is int bookId && tile.BookFormat is BookFormat format)
        {
            _goReaderForBook(bookId, format);
        }
        else if (tile.FirstIssueId is int issueId)
        {
            _goReaderForIssue(issueId);
        }
    }

    [RelayCommand]
    private void OpenReadingListSpotlight()
    {
        if (ReadingListSpotlight is not null)
        {
            _goReaderForIssueInReadingList(ReadingListSpotlight.FirstUnreadIssueId, ReadingListSpotlight.ReadingListId);
        }
    }

    [RelayCommand]
    private void NotInterested(SeriesCardSample? card)
    {
        if (card is null || !TryDismiss(card.SeriesId, card.Name))
        {
            return;
        }

        int seriesId = card.SeriesId;
        Dispatcher.UIThread.Post(() => RemoveRecommendation(seriesId));

        _toastHost?.Show(new ToastRequest("Hidden from recommendations", card.Name, ToastSeverity.Info,
            new[] { new ToastAction("Undo", new RelayCommand(() => UndoNotInterested(seriesId))) }));
    }

    private bool TryDismiss(int seriesId, string name)
    {
        try
        {
            using var context = PaperbunkrDb.CreateContext();
            DismissedRecommendations.Dismiss(context, seriesId, DateTime.UtcNow);
            return true;
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Home: dismissing recommendation {seriesId} failed ({ex.GetType().Name}: {ex.Message}).");
            _toastHost?.Show(new ToastRequest("Couldn't hide that recommendation", ex.Message, ToastSeverity.Error));
            return false;
        }
    }

    private static void RestoreDismissal(int seriesId)
    {
        using var context = PaperbunkrDb.CreateContext();
        DismissedRecommendations.Restore(context, seriesId);
    }

    private void RemoveRecommendation(int seriesId)
    {
        var keep = SelectedBecauseRow;
        foreach (var row in BecauseYouRead.ToList())
        {
            foreach (var hit in row.Cards.Where(c => c.SeriesId == seriesId).ToList())
            {
                row.Cards.Remove(hit);
            }

            if (row.Cards.Count == 0)
            {
                BecauseYouRead.Remove(row);
            }
        }

        SyncBecauseSeeds(keep is not null && BecauseYouRead.Contains(keep) ? keep : null);
        OnPropertyChanged(nameof(HasBecauseYouRead));
    }

    private void UndoNotInterested(int seriesId)
    {
        RestoreDismissal(seriesId);
        Dispatcher.UIThread.Post(LoadFromDatabase);
    }

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [RelayCommand]
    private void Search()
    {
        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            _goLibraryWithSearch(SearchQuery.Trim());
        }
    }

    [RelayCommand]
    private void GoToLibrary() => _goLibraryWithSearch(string.Empty);

    public void LoadFromDatabase()
    {
        _loadGeneration++;
        ApplySnapshot(BuildSnapshot());
    }

    private int _loadGeneration;

    [ObservableProperty]
    private bool _isLoading;

    public async Task LoadFromDatabaseAsync()
    {
        try
        {
            int generation = ++_loadGeneration;
            IsLoading = Sections.Count == 0;
            var snapshot = await Task.Run(BuildSnapshot).ConfigureAwait(true);
            if (generation == _loadGeneration)
            {
                ApplySnapshot(snapshot);
            }
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Home async load failed ({ex.GetType().Name}: {ex.Message}) - loading synchronously.");
            LoadFromDatabase();
        }
    }

    private HomeFeedSnapshot BuildSnapshot()
    {
        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();
        var layout = HomeLayout.Resolve(settings.HomeSectionOrder, settings.HomeHiddenSections);
        var visible = layout.Visible.ToHashSet();
        var nowUtc = DateTime.UtcNow;
        var localNow = _localNow();

        bool libraryEmpty = !context.Issues.Any() && !context.Books.Any();
        var counts = libraryEmpty ? new WeekCounts(0, 0) : RecentArrivalsResolver.Counts(context, nowUtc, localNow.Date);

        var pace = ReadingPace.Unknown;
        if (visible.Contains(HomeSectionKey.ContinueReading) || visible.Contains(HomeSectionKey.UpNext))
        {
            try
            {
                pace = ReadingPaceResolver.Load(context);
            }
            catch (Exception ex)
            {
                DiagnosticsService.LogMilestone($"Home: reading pace lookup failed ({ex.GetType().Name}: {ex.Message}).");
            }
        }

        var continueReading = new List<HomeResumeCard>();
        if (visible.Contains(HomeSectionKey.ContinueReading))
        {
            foreach (var candidate in HomeFeedResolver.GetContinueReadingMixed(context))
            {
                if (candidate.Book is { } book)
                {
                    continueReading.Add(new HomeResumeCard { Book = HomeBookCard.FromBook(book) });
                }
                else if (candidate.Series is { } series && candidate.ResumeIssue is { } issue)
                {
                    continueReading.Add(new HomeResumeCard
                    {
                        Comic = new HomeContinueReadingCard
                        {
                            Series = SeriesCardSample.FromSeries(series),
                            ResumeIssueId = issue.Id,
                            ResumeProgressFraction = issue.ReadPercentage() / 100.0,
                            ResumeIssueBadge = string.IsNullOrWhiteSpace(issue.EffectiveNumber()) ? "#?" : $"#{issue.EffectiveNumber()}",
                            TimeLeft = TimeLeftFormatter.Left(pace.TimeLeftInIssue(issue)),
                        },
                    });
                }
            }
        }

        var bookUpNext = new List<HomeResumeCard>();
        var bookRecentlyAdded = new List<HomeResumeCard>();
        if (visible.Contains(HomeSectionKey.BookUpNext))
        {
            bookUpNext.AddRange(HomeFeedResolver.GetUpNextBooksInSeries(context).Select(b => new HomeResumeCard { Book = HomeBookCard.FromBook(b) }));
            bookRecentlyAdded.AddRange(HomeFeedResolver.GetRecentlyAddedBooks(context, nowUtc).Select(b => new HomeResumeCard { Book = HomeBookCard.FromBook(b) }));
        }

        var arrivalDays = new List<HomeArrivalDay>();
        string arrivalsSubline = string.Empty;
        if (visible.Contains(HomeSectionKey.RecentlyAdded))
        {
            var arrivals = RecentArrivalsResolver.Build(context, nowUtc);
            arrivalDays = BuildArrivalDays(context, arrivals);
            arrivalsSubline = arrivals.IsEmpty
                ? string.Empty
                : $"{arrivals.IssueCount} {(arrivals.IssueCount == 1 ? "comic" : "comics")}"
                  + (arrivals.BookCount > 0 ? $" and {arrivals.BookCount} {(arrivals.BookCount == 1 ? "book" : "books")}" : string.Empty)
                  + $" in the last {RecentArrivalsResolver.Days} days";
        }

        var collections = new List<HomeCollectionCard>();
        if (visible.Contains(HomeSectionKey.Collections))
        {
            var homeCollections = HomeFeedResolver.GetHomeCollections(context);
            var progress = context.GetOrCreateAppSettings().ShowCollectionProgress
                ? CollectionProgressResolver.GetProgress(context, homeCollections.Select(c => c.Id).ToList())
                : null;
            foreach (var collection in homeCollections)
            {
                var hint = CollectionResolver.GetCoverHint(context, collection.Id);
                var members = hint.ManualPath is null ? CollectionResolver.GetMembers(context, collection.Id) : null;
                CollectionProgress? p = progress is not null && progress.TryGetValue(collection.Id, out var found) ? found : null;
                collections.Add(HomeCollectionCard.FromCollection(collection, hint, members, p));
            }

            if (CollectionContinueResolver.GetHero(context, homeCollections.Select(c => c.Id).ToList()) is { } hero
                && collections.FirstOrDefault(c => c.Id == hero.CollectionId) is { } heroCard)
            {
                heroCard.IsHero = true;
                heroCard.ContinueIssueId = hero.ContinueIssueId;
                heroCard.ContinueLabel = hero.ContinueLabel;
                collections.Remove(heroCard);
                collections.Insert(0, heroCard);
            }
        }

        var becauseYouRead = new List<BecauseYouReadRow>();
        if (visible.Contains(HomeSectionKey.BecauseYouRead))
        {
            var dismissed = DismissedRecommendations.GetIds(context);
            foreach (int seedSeriesId in HomeFeedResolver.GetRecentlyOpenedSeriesIds(context))
            {
                var recommendations = RecommendationResolver.GetRecommendations(context, seedSeriesId)
                    .Where(r => !dismissed.Contains(r.TargetSeriesId))
                    .ToList();
                if (recommendations.Count == 0)
                {
                    continue;
                }

                var seedSeries = context.Series.Include(s => s.Issues).First(s => s.Id == seedSeriesId);
                var targetIds = recommendations.Select(r => r.TargetSeriesId).ToList();
                var targetSeriesById = context.Series
                    .Include(s => s.Issues)
                    .Where(s => targetIds.Contains(s.Id))
                    .ToDictionary(s => s.Id);

                var cards = new ObservableCollection<SeriesCardSample>();
                foreach (var recommendation in recommendations)
                {
                    if (targetSeriesById.TryGetValue(recommendation.TargetSeriesId, out var target))
                    {
                        cards.Add(SeriesCardSample.FromSeries(target));
                    }
                }

                becauseYouRead.Add(new BecauseYouReadRow
                {
                    SeedSeriesName = seedSeries.Name,
                    SeedSeries = SeriesCardSample.FromSeries(seedSeries),
                    Cards = cards,
                });
            }
        }

        IReadOnlyList<LongboxPickViewModel> picks = Array.Empty<LongboxPickViewModel>();
        IReadOnlyList<LongboxPickViewModel> spares = Array.Empty<LongboxPickViewModel>();
        if (visible.Contains(HomeSectionKey.Spotlight) && !libraryEmpty)
        {
            (picks, spares) = BuildPicks(context);
        }

        HomeAttentionCard? attention = null;
        if (visible.Contains(HomeSectionKey.NeedsAttention))
        {
            try
            {
                if (HomeFeedResolver.GetTopAttention(context, nowUtc) is { } pick)
                {
                    var series = context.Series.Include(s => s.Issues).FirstOrDefault(s => s.Id == pick.SeriesId);
                    var sample = series is null ? null : SeriesCardSample.FromSeries(series);
                    attention = new HomeAttentionCard
                    {
                        Attention = pick,
                        CoverBrush = sample?.CoverBrush ?? SeriesCardSample.CoverBrushFor(pick.SeriesName),
                        CoverImage = sample?.CoverKey is string key ? CoverImageCache.Get(key) : null,
                    };
                }
            }
            catch (Exception ex)
            {
                DiagnosticsService.LogMilestone($"Home: needs-attention lookup failed ({ex.GetType().Name}: {ex.Message}).");
            }
        }

        var upNext = new List<HomeUpNextRow>();
        if (visible.Contains(HomeSectionKey.UpNext))
        {
            try
            {
                var upNextPicks = UpNextResolver.Build(context, nowUtc);
                var pickSeriesIds = upNextPicks.Select(p => p.SeriesId).ToList();
                var coverSeries = context.Series.Include(s => s.Issues).Where(s => pickSeriesIds.Contains(s.Id)).ToList()
                    .ToDictionary(s => s.Id, SeriesCardSample.FromSeries);
                foreach (var pick in upNextPicks)
                {
                    coverSeries.TryGetValue(pick.SeriesId, out var sample);
                    upNext.Add(new HomeUpNextRow
                    {
                        Item = pick,
                        Rank = upNext.Count + 1,
                        CoverBrush = sample?.CoverBrush ?? SeriesCardSample.CoverBrushFor(pick.SeriesName),
                        CoverImage = sample?.CoverKey is string key ? CoverImageCache.Get(key) : null,
                        TimeLeft = pace.TimeFor(ReadingItemType.Comic, pick.PagesLeft) is { } left ? TimeLeftFormatter.Approximate(left) : null,
                    });
                }
            }
            catch (Exception ex)
            {
                DiagnosticsService.LogMilestone($"Home: up-next lookup failed ({ex.GetType().Name}: {ex.Message}).");
                upNext.Clear();
            }
        }

        ReadingListSpotlightSample? readingListSpotlight = null;
        if (visible.Contains(HomeSectionKey.ReadingList)
            && HomeFeedResolver.GetReadingListSpotlight(context, _random) is { } readingList)
        {
            readingListSpotlight = ReadingListSpotlightSample.FromReadingList(readingList);
        }

        var pullList = new List<HomePullListItem>();
        int pullListTotal = 0;
        string? pullListCost = null;
        bool pullListSetUp = false;
        string pullListRange = string.Empty;
        if (visible.Contains(HomeSectionKey.PullListThisWeek))
        {
            try
            {
                var today = localNow.Date;
                var digest = Paperbunkr.Data.Acquisition.WeeklyDigest.Build(context, today, nowUtc);
                pullListSetUp = context.WatchedSeries.Any(w => w.WatchFutureReleases && !w.IsPaused);
                pullListTotal = digest.PullList.Count;
                pullListRange = $"{digest.WeekStart.ToString("d MMM", CultureInfo.InvariantCulture)} to {digest.WeekStart.AddDays(6).ToString("d MMM", CultureInfo.InvariantCulture)}";
                if (digest.Cost is { } cost)
                {
                    pullListCost = "about " + Paperbunkr.Data.Acquisition.WeeklyDigest.FormatCost(cost);
                }

                var inLibrary = context.Issues.AsNoTracking()
                    .Where(i => i.Number != null)
                    .Select(i => new { Name = i.Series!.Name, i.Number })
                    .AsEnumerable()
                    .Select(i => $"{i.Name.Trim().ToLowerInvariant()}|{i.Number!.Trim()}")
                    .ToHashSet();
                foreach (var d in digest.PullList.Take(PullListThisWeekSize))
                {
                    string key = $"{d.Release.SeriesName.Trim().ToLowerInvariant()}|{d.Release.IssueNumber?.Trim()}";
                    PullListState state;
                    string label;
                    if (inLibrary.Contains(key))
                    {
                        state = PullListState.InLibrary;
                        label = "In library";
                    }
                    else if (d.Release.StoreDate.Date > today)
                    {
                        state = PullListState.OutLater;
                        label = "Out " + d.Release.StoreDate.ToString("ddd", CultureInfo.InvariantCulture);
                    }
                    else if (d.IsRequested)
                    {
                        state = PullListState.Wanted;
                        label = "Wanted";
                    }
                    else
                    {
                        state = PullListState.Following;
                        label = "Following";
                    }

                    string date = d.Release.StoreDate.ToString("ddd d MMM", CultureInfo.InvariantCulture);
                    string? publisher = d.Series?.Publisher;
                    pullList.Add(new HomePullListItem($"{d.Release.SeriesName} #{d.Release.IssueNumber}",
                        string.IsNullOrWhiteSpace(publisher) ? date : $"{date} · {publisher}", d.Release.CoverImageUrl, state, label));
                }
            }
            catch (Exception ex)
            {
                DiagnosticsService.LogMilestone($"Home: pull-list lookup failed ({ex.GetType().Name}: {ex.Message}).");
                pullList.Clear();
            }
        }

        return new HomeFeedSnapshot(layout.Visible, settings.HomeSeasonalFlourish, libraryEmpty, BuildSubline(libraryEmpty, counts), continueReading,
            collections, becauseYouRead, picks, spares, attention, readingListSpotlight, upNext, bookUpNext, bookRecentlyAdded, arrivalDays,
            arrivalsSubline, pullList, pullListTotal, pullListCost, pullListSetUp, pullListRange);
    }

    private static List<HomeArrivalDay> BuildArrivalDays(PaperbunkrDbContext context, ArrivalsResult arrivals)
    {
        var issueIds = arrivals.Days.SelectMany(d => d.Entries).Where(e => e.FirstIssueId is not null).Select(e => e.FirstIssueId!.Value).ToList();
        var bookIds = arrivals.Days.SelectMany(d => d.Entries).Where(e => e.BookId is not null).Select(e => e.BookId!.Value).ToList();
        var issues = context.Issues.AsNoTracking().Where(i => issueIds.Contains(i.Id)).ToDictionary(i => i.Id);
        var books = context.Books.AsNoTracking().Where(b => bookIds.Contains(b.Id)).ToDictionary(b => b.Id);
        return arrivals.Days.Select(day => new HomeArrivalDay(day.Label, day.Entries.Select(e =>
        {
            Avalonia.Media.IImage? cover = null;
            BookFormat? format = null;
            if (e.BookId is int bookId && books.TryGetValue(bookId, out var book))
            {
                format = book.Format;
                cover = BookCoverImageCache.Get(HomeBookCard.FromBook(book).CoverKey!);
            }
            else if (e.FirstIssueId is int issueId && issues.TryGetValue(issueId, out var issue))
            {
                cover = CoverImageCache.Get(issue.Id, issue.FilePath, issue.FileSize);
            }

            return new HomeArrivalTile(e.Title, e.RangeLabel, e.ItemCount > 1 ? $"+{e.ItemCount}" : null, e.IsNew, e.IsBook, e.SeriesId, e.BookId,
                e.FirstIssueId, format, cover);
        }).ToList())).ToList();
    }

    public const int PullListThisWeekSize = 6;

    public ObservableCollection<HomePullListCard> PullListThisWeek { get; } = new();

    [ObservableProperty]
    private int _pullListTotal;

    [ObservableProperty]
    private string? _pullListCost;

    [ObservableProperty]
    private bool _pullListSetUp;

    [ObservableProperty]
    private string _pullListRange = string.Empty;

    public bool HasPullList => PullListThisWeek.Count > 0;

    public bool ShowPullListSetUp => !HasPullList && !PullListSetUp;

    public bool ShowPullListQuiet => !HasPullList && PullListSetUp;

    public string PullListCountLabel => PullListTotal == 1 ? "1 book on your pull list" : $"{PullListTotal} books on your pull list";

    [RelayCommand]
    private void OpenPullListThisWeek() => _goWanted();

    private void ApplySnapshot(HomeFeedSnapshot s)
    {
        IsLoading = false;
        _visibleKeys = s.VisibleKeys;
        _seasonalEnabled = s.SeasonalEnabled;
        IsLibraryEmpty = s.LibraryEmpty;
        Subline = s.Subline;

        ReplaceAll(ContinueReading, s.ContinueReading);
        ReplaceAll(Collections, s.Collections);
        ReplaceAll(BecauseYouRead, s.BecauseYouRead);
        SyncBecauseSeeds(null);
        NeedsAttention = s.Attention;
        ReplaceAll(UpNext, s.UpNext);
        ReplaceAll(BookUpNext, s.BookUpNext);
        ReplaceAll(BookRecentlyAdded, s.BookRecentlyAdded);
        ReplaceAll(ArrivalDays, s.ArrivalDays);
        ArrivalsSubline = s.ArrivalsSubline;
        ReplaceAll(PullListThisWeek, s.PullList.Select(p => new HomePullListCard(p.Title, p.Subtitle, new RemoteCoverSource(p.CoverUrl), p.State, p.StateLabel)).ToList());
        PullListTotal = s.PullListTotal;
        PullListCost = s.PullListCost;
        PullListSetUp = s.PullListSetUp;
        PullListRange = s.PullListRange;
        OnPropertyChanged(nameof(HasUpNext));
        OnPropertyChanged(nameof(HasBookUpNext));
        OnPropertyChanged(nameof(HasBookRecentlyAdded));
        OnPropertyChanged(nameof(HasPullList));
        OnPropertyChanged(nameof(ShowPullListSetUp));
        OnPropertyChanged(nameof(ShowPullListQuiet));
        OnPropertyChanged(nameof(PullListCountLabel));
        OnPropertyChanged(nameof(HasArrivals));

        ReplaceAll(Picks, s.Picks);
        _spares.Clear();
        _spares.AddRange(s.Spares);
        _hadPicks = s.Picks.Count > 0;
        SelectedPickIndex = 0;
        RaisePicksChanged();

        ReadingListSpotlight = s.ReadingListSpotlight;

        OnPropertyChanged(nameof(HasContinueReading));
        OnPropertyChanged(nameof(HasBecauseYouRead));
        OnPropertyChanged(nameof(HasCollections));
        OnPropertyChanged(nameof(CollectionHero));
        OnPropertyChanged(nameof(ShelfCollections));

        RebuildSections();
        UpdateMasthead();
    }

    private static void ReplaceAll<T>(ObservableCollection<T> target, IReadOnlyList<T> items)
    {
        target.Clear();
        foreach (var item in items)
        {
            target.Add(item);
        }
    }

    private sealed record HomeFeedSnapshot(
        IReadOnlyList<string> VisibleKeys,
        bool SeasonalEnabled,
        bool LibraryEmpty,
        string Subline,
        IReadOnlyList<HomeResumeCard> ContinueReading,
        IReadOnlyList<HomeCollectionCard> Collections,
        IReadOnlyList<BecauseYouReadRow> BecauseYouRead,
        IReadOnlyList<LongboxPickViewModel> Picks,
        IReadOnlyList<LongboxPickViewModel> Spares,
        HomeAttentionCard? Attention,
        ReadingListSpotlightSample? ReadingListSpotlight,
        IReadOnlyList<HomeUpNextRow> UpNext,
        IReadOnlyList<HomeResumeCard> BookUpNext,
        IReadOnlyList<HomeResumeCard> BookRecentlyAdded,
        IReadOnlyList<HomeArrivalDay> ArrivalDays,
        string ArrivalsSubline,
        IReadOnlyList<HomePullListItem> PullList,
        int PullListTotal,
        string? PullListCost,
        bool PullListSetUp,
        string PullListRange);

    private void OnThemeApplied() => UpdateMasthead();

    [RelayCommand]
    private void Refresh()
    {
        LoadFromDatabase();
        PlayEntranceAnimation = false;
        PlayEntranceAnimation = true;
    }
}
