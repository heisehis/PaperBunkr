using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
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
using SkiaSharp;

namespace Paperbunkr.App.ViewModels;

public partial class HomeScreenViewModel : ViewModelBase
{
    private static readonly TimeSpan SpotlightAdvanceInterval = TimeSpan.FromSeconds(7);

    public const int SpotlightPickCount = 8;

    private readonly Action<int> _goDetailForSeries;
    private readonly Action<int> _goReaderForIssue;
    private readonly Action<string> _goLibraryWithSearch;
    private readonly Action<int, int> _goReaderForIssueInReadingList;
    private readonly Action<int, BookFormat> _goReaderForBook;

    private readonly Action<int>? _goBookDetail;
    private readonly Action _goWanted;
    private readonly Action<int> _goLibraryWithCollection;
    private readonly Action _goInsights;
    private readonly Action<string> _goPreferencesAnchor;
    private readonly IToastHost? _toastHost;
    private readonly Func<DateTime> _localNow;
    private readonly Random _random = new();
    private readonly DispatcherTimer _spotlightTimer;
    private readonly DispatcherTimer _phaseTimer;
    private readonly ThemeService _themeService;
    private readonly Dictionary<string, HomeSectionViewModel> _sectionsByKey;

    private IReadOnlyList<string> _visibleKeys = HomeSectionKey.Default;
    private bool _seasonalEnabled;
    private bool _hoverPaused;
    private bool _onScreen = true;

    public HomeScreenViewModel(Action<int> goDetailForSeries, Action<int> goReaderForIssue, Action<string> goLibraryWithSearch,
        Action<int, int> goReaderForIssueInReadingList, Action<int, BookFormat> goReaderForBook, Action<int>? goLibraryWithCollection = null,
        ThemeService? themeService = null, bool loadOnConstruction = true, IToastHost? toastHost = null, Action? goInsights = null,
        Action<string>? goPreferencesAnchor = null, Func<DateTime>? localNow = null, Action<int>? goBookDetail = null, Action? goWanted = null)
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
        _goPreferencesAnchor = goPreferencesAnchor ?? (_ => { });
        _toastHost = toastHost;
        _localNow = localNow ?? (() => DateTime.Now);
        _themeService = themeService ?? new ThemeService();
        _themeService.ThemeApplied += OnThemeApplied;

        ContinueReading = new ObservableCollection<HomeResumeCard>();
        RecentlyAdded = new ObservableCollection<SeriesCardSample>();
        BecauseYouRead = new ObservableCollection<BecauseYouReadRow>();
        SpotlightItems = new ObservableCollection<SpotlightIssueSample>();
        SpotlightPanels = new ObservableCollection<SpotlightPanelViewModel>();
        Collections = new ObservableCollection<HomeCollectionCard>();
        Sections = new ObservableCollection<HomeSectionViewModel>();

        _sectionsByKey = new Dictionary<string, HomeSectionViewModel>
        {
            [HomeSectionKey.Spotlight] = new SpotlightSectionViewModel(this),
            [HomeSectionKey.NeedsAttention] = new NeedsAttentionSectionViewModel(this),
            [HomeSectionKey.ContinueReading] = new ContinueReadingSectionViewModel(this),
            [HomeSectionKey.UpNext] = new UpNextSectionViewModel(this),
            [HomeSectionKey.PullListThisWeek] = new PullListThisWeekSectionViewModel(this),
            [HomeSectionKey.RecentlyAdded] = new RecentlyAddedSectionViewModel(this),
            [HomeSectionKey.BookUpNext] = new BookUpNextSectionViewModel(this),
            [HomeSectionKey.BookRecentlyAdded] = new BookRecentlyAddedSectionViewModel(this),
            [HomeSectionKey.Collections] = new CollectionsSectionViewModel(this),
            [HomeSectionKey.BecauseYouRead] = new BecauseYouReadSectionViewModel(this),
            [HomeSectionKey.ReadingList] = new ReadingListSectionViewModel(this),
        };

        _spotlightTimer = new DispatcherTimer { Interval = SpotlightAdvanceInterval };
        _spotlightTimer.Tick += (_, _) => AdvanceSpotlight();
        _spotlightTimer.Start();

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

    public ObservableCollection<HomeSectionViewModel> Sections { get; }

    [ObservableProperty]
    private bool _allSectionsHidden;

    [RelayCommand]
    private void OpenHomePreferences() => _goPreferencesAnchor("appearance.home");

    private void RebuildSections()
    {
        var wanted = _visibleKeys
            .Where(k => k != HomeSectionKey.NeedsAttention || NeedsAttention is not null)
            .Where(k => k != HomeSectionKey.UpNext || UpNext.Count > 0)
            .Where(k => k != HomeSectionKey.PullListThisWeek || PullListThisWeek.Count > 0)
            .Where(k => k != HomeSectionKey.BookUpNext || BookUpNext.Count > 0)
            .Where(k => k != HomeSectionKey.BookRecentlyAdded || BookRecentlyAdded.Count > 0)
            .Select(k => _sectionsByKey[k])
            .ToList();

        if (!Sections.SequenceEqual(wanted))
        {
            ReplaceAll(Sections, wanted);
        }

        AllSectionsHidden = _visibleKeys.Count == 0;
    }

    private bool IsVisible(string key) => _visibleKeys.Contains(key);

    [ObservableProperty]
    private string _greeting = string.Empty;

    [ObservableProperty]
    private bool _isLightTheme;

    [ObservableProperty]
    private Color _skyTopColor;

    [ObservableProperty]
    private Color _skyBottomColor;

    [ObservableProperty]
    private bool _useLightMastheadText;

    [ObservableProperty]
    private bool _hasSeason;

    [ObservableProperty]
    private FluentIcons.Common.Symbol _seasonIcon = FluentIcons.Common.Symbol.Star;

    [ObservableProperty]
    private string? _seasonLabel;

    [ObservableProperty]
    private IBrush _greetingBrush = Brushes.White;

    [ObservableProperty]
    private IBrush _mastheadSubtitleBrush = Brushes.Gray;

    private void UpdateMasthead()
    {
        DateTime now = _localNow();
        var phase = DayPhase.For(now);
        Greeting = DayPhase.Greeting(phase);
        IsLightTheme = ThemeService.IsLightThemeActive;
        SkyTopColor = ResourceColor($"PbSky{phase}TopColor", Colors.LightSkyBlue);
        SkyBottomColor = ResourceColor($"PbSky{phase}BottomColor", Colors.White);
        UseLightMastheadText = IsLightTheme && phase == DayPhaseKind.Night;

        var season = _seasonalEnabled ? SeasonalCalendar.ActiveOn(DateOnly.FromDateTime(now)) : null;
        HasSeason = season is not null;
        Color text = UseLightMastheadText ? ResourceColor("PbSkyNightTextColor", Colors.White) : ResourceColor("PbTextColor", Colors.White);
        Color muted = UseLightMastheadText
            ? ResourceColor("PbSkyNightMutedTextColor", Colors.WhiteSmoke)
            : ResourceColor("PbTextMutedColor", Colors.Gray);
        MastheadSubtitleBrush = new SolidColorBrush(muted);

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

    private static Color ResourceColor(string key, Color fallback)
        => Application.Current is { } app && app.TryGetResource(key, null, out var value) && value is Color color ? color : fallback;

    [ObservableProperty]
    private Bitmap? _mastheadBackdrop;

    [ObservableProperty]
    private Color _spotlightAccentColor = SpotlightAccentSampler.FallbackColor;

    [ObservableProperty]
    private bool _playEntranceAnimation;

    public ObservableCollection<SpotlightIssueSample> SpotlightItems { get; }

    public ObservableCollection<SpotlightPanelViewModel> SpotlightPanels { get; }

    [ObservableProperty]
    private int _spotlightIndex;

    public SpotlightIssueSample? CurrentSpotlight =>
        SpotlightIndex >= 0 && SpotlightIndex < SpotlightItems.Count ? SpotlightItems[SpotlightIndex] : null;

    partial void OnSpotlightIndexChanged(int value)
    {
        OnPropertyChanged(nameof(CurrentSpotlight));
        UpdateSpotlightAccentColor();
        SyncOpenPanel();
    }

    private void SyncOpenPanel()
    {
        for (int i = 0; i < SpotlightPanels.Count; i++)
        {
            SpotlightPanels[i].IsOpen = i == SpotlightIndex;
        }
    }

    [RelayCommand]
    private void ActivateSpotlightPanel(SpotlightPanelViewModel? panel)
    {
        if (panel is null)
        {
            return;
        }

        int index = SpotlightPanels.IndexOf(panel);
        if (index < 0)
        {
            return;
        }

        if (index == SpotlightIndex)
        {
            _goReaderForIssue(panel.Sample.IssueId);
        }
        else
        {
            SpotlightIndex = index;
        }
    }

    [RelayCommand]
    private void ReadSpotlightPanel(SpotlightPanelViewModel? panel)
    {
        if (panel is not null)
        {
            _goReaderForIssue(panel.Sample.IssueId);
        }
    }

    [RelayCommand]
    private void NextSpotlight() => AdvanceSpotlight();

    [RelayCommand]
    private void PreviousSpotlight()
    {
        if (SpotlightItems.Count > 0)
        {
            SpotlightIndex = (SpotlightIndex - 1 + SpotlightItems.Count) % SpotlightItems.Count;
        }
    }

    private void UpdateSpotlightAccentColor()
    {
        SpotlightAccentColor = CurrentSpotlight?.CoverImage is { } cover
            ? SpotlightAccentSampler.Sample(cover)
            : SpotlightAccentSampler.FallbackColor;
    }

    private void AdvanceSpotlight()
    {
        if (SpotlightItems.Count == 0)
        {
            return;
        }

        SpotlightIndex = (SpotlightIndex + 1) % SpotlightItems.Count;
    }

    public void PauseSpotlightRotation()
    {
        _hoverPaused = true;
        UpdateSpotlightTimer();
    }

    public void ResumeSpotlightRotation()
    {
        _hoverPaused = false;
        UpdateSpotlightTimer();
    }

    public void SetOnScreen(bool onScreen)
    {
        _onScreen = onScreen;
        UpdateSpotlightTimer();
    }

    public bool IsSpotlightRotating => _spotlightTimer.IsEnabled;

    private void UpdateSpotlightTimer()
    {
        if (_onScreen && !_hoverPaused)
        {
            _spotlightTimer.Start();
        }
        else
        {
            _spotlightTimer.Stop();
        }
    }

    [RelayCommand]
    private void SetSpotlightItem(SpotlightIssueSample? item)
    {
        if (item is null)
        {
            return;
        }

        int index = SpotlightItems.IndexOf(item);
        if (index >= 0)
        {
            SpotlightIndex = index;
        }
    }

    [RelayCommand]
    private void OpenSpotlight()
    {
        if (CurrentSpotlight is not null)
        {
            _goReaderForIssue(CurrentSpotlight.IssueId);
        }
    }

    public bool HasSpotlight => SpotlightItems.Count > 0;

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

    public ObservableCollection<SeriesCardSample> RecentlyAdded { get; }

    public ObservableCollection<BecauseYouReadRow> BecauseYouRead { get; }

    public ObservableCollection<HomeCollectionCard> Collections { get; }

    public bool HasContinueReading => ContinueReading.Count > 0;

    public bool HasRecentlyAdded => RecentlyAdded.Count > 0;

    public bool HasBecauseYouRead => BecauseYouRead.Count > 0;

    public bool HasCollections => Collections.Count > 0;

    public HomeCollectionCard? CollectionHero => Collections.FirstOrDefault(c => c.IsHero);

    public IReadOnlyList<HomeCollectionCard> ShelfCollections => Collections.Where(c => !c.IsHero).ToList();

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
        if (card is null)
        {
            return;
        }

        try
        {
            using var context = PaperbunkrDb.CreateContext();
            DismissedRecommendations.Dismiss(context, card.SeriesId, DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Home: dismissing recommendation {card.SeriesId} failed ({ex.GetType().Name}: {ex.Message}).");
            _toastHost?.Show(new ToastRequest("Couldn't hide that recommendation", ex.Message, ToastSeverity.Error));
            return;
        }

        int seriesId = card.SeriesId;
        Dispatcher.UIThread.Post(() => RemoveRecommendation(seriesId));

        _toastHost?.Show(new ToastRequest("Hidden from recommendations", card.Name, ToastSeverity.Info,
            new[] { new ToastAction("Undo", new RelayCommand(() => UndoNotInterested(seriesId))) }));
    }

    private void RemoveRecommendation(int seriesId)
    {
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

        OnPropertyChanged(nameof(HasBecauseYouRead));
    }

    private void UndoNotInterested(int seriesId)
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            DismissedRecommendations.Restore(context, seriesId);
        }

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
        ApplySnapshot(BuildSnapshot(GetThemeBaseColor()));
    }

    private int _loadGeneration;

    public async Task LoadFromDatabaseAsync()
    {
        try
        {
            int generation = ++_loadGeneration;
            var themeBaseColor = GetThemeBaseColor();
            var snapshot = await Task.Run(() => BuildSnapshot(themeBaseColor)).ConfigureAwait(true);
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

    private HomeFeedSnapshot BuildSnapshot(SKColor themeBaseColor)
    {
        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();
        var layout = HomeLayout.Resolve(settings.HomeSectionOrder, settings.HomeHiddenSections);
        var visible = layout.Visible.ToHashSet();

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
        if (visible.Contains(HomeSectionKey.BookUpNext))
        {
            bookUpNext.AddRange(HomeFeedResolver.GetUpNextBooksInSeries(context).Select(b => new HomeResumeCard { Book = HomeBookCard.FromBook(b) }));
        }

        var bookRecentlyAdded = new List<HomeResumeCard>();
        if (visible.Contains(HomeSectionKey.BookRecentlyAdded))
        {
            bookRecentlyAdded.AddRange(HomeFeedResolver.GetRecentlyAddedBooks(context, DateTime.UtcNow).Select(b => new HomeResumeCard { Book = HomeBookCard.FromBook(b) }));
        }

        var recentlyAdded = visible.Contains(HomeSectionKey.RecentlyAdded)
            ? HomeFeedResolver.GetRecentlyAdded(context).Select(SeriesCardSample.FromSeries).ToList()
            : new List<SeriesCardSample>();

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

        var spotlight = visible.Contains(HomeSectionKey.Spotlight)
            ? HomeFeedResolver.GetSpotlightPicks(context, _random, count: SpotlightPickCount).Select(SpotlightIssueSample.FromIssue).ToList()
            : new List<SpotlightIssueSample>();

        HomeAttentionCard? attention = null;
        if (visible.Contains(HomeSectionKey.NeedsAttention))
        {
            try
            {
                if (HomeFeedResolver.GetTopAttention(context, DateTime.UtcNow) is { } pick)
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
                var picks = UpNextResolver.Build(context, DateTime.UtcNow);
                var pickSeriesIds = picks.Select(p => p.SeriesId).ToList();
                var coverSeries = context.Series.Include(s => s.Issues).Where(s => pickSeriesIds.Contains(s.Id)).ToList()
                    .ToDictionary(s => s.Id, SeriesCardSample.FromSeries);
                foreach (var pick in picks)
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

        var mastheadBackdrop = BuildMastheadBackdrop(recentlyAdded, becauseYouRead, continueReading, spotlight, themeBaseColor);

        var accentColor = spotlight.Count > 0 && spotlight[0].CoverImage is { } firstCover
            ? SpotlightAccentSampler.Sample(firstCover)
            : SpotlightAccentSampler.FallbackColor;

        ReadingListSpotlightSample? readingListSpotlight = null;
        if (visible.Contains(HomeSectionKey.ReadingList)
            && HomeFeedResolver.GetReadingListSpotlight(context, _random) is { } readingList)
        {
            readingListSpotlight = ReadingListSpotlightSample.FromReadingList(readingList);
        }

        var pullList = new List<HomePullListItem>();
        if (visible.Contains(HomeSectionKey.PullListThisWeek))
        {
            try
            {
                foreach (var d in Paperbunkr.Data.Acquisition.WeeklyDigest.Build(context, _localNow().Date, DateTime.UtcNow).PullList.Take(PullListThisWeekSize))
                {
                    pullList.Add(new HomePullListItem($"{d.Release.SeriesName} #{d.Release.IssueNumber}", d.Series?.Publisher, d.Release.CoverImageUrl));
                }
            }
            catch (Exception ex)
            {
                DiagnosticsService.LogMilestone($"Home: pull-list lookup failed ({ex.GetType().Name}: {ex.Message}).");
                pullList.Clear();
            }
        }

        return new HomeFeedSnapshot(layout.Visible, settings.HomeSeasonalFlourish, continueReading, recentlyAdded, collections,
            becauseYouRead, spotlight, attention, mastheadBackdrop, accentColor, readingListSpotlight, upNext, bookUpNext, bookRecentlyAdded, pullList);
    }

    public const int PullListThisWeekSize = 8;

    public ObservableCollection<HomePullListCard> PullListThisWeek { get; } = new();

    [RelayCommand]
    private void OpenPullListThisWeek() => _goWanted();

    private void ApplySnapshot(HomeFeedSnapshot s)
    {
        _visibleKeys = s.VisibleKeys;
        _seasonalEnabled = s.SeasonalEnabled;

        ReplaceAll(ContinueReading, s.ContinueReading);
        ReplaceAll(RecentlyAdded, s.RecentlyAdded);
        ReplaceAll(Collections, s.Collections);
        ReplaceAll(BecauseYouRead, s.BecauseYouRead);
        ReplaceAll(SpotlightItems, s.Spotlight);
        NeedsAttention = s.Attention;
        ReplaceAll(UpNext, s.UpNext);
        ReplaceAll(BookUpNext, s.BookUpNext);
        ReplaceAll(BookRecentlyAdded, s.BookRecentlyAdded);
        ReplaceAll(PullListThisWeek, s.PullList.Select(p => new HomePullListCard(p.Title, p.Subtitle, new RemoteCoverSource(p.CoverUrl))).ToList());
        OnPropertyChanged(nameof(HasUpNext));

        ReplaceAll(SpotlightPanels, s.Spotlight.Select(sample => new SpotlightPanelViewModel(sample)).ToList());
        SpotlightIndex = 0;
        OnPropertyChanged(nameof(CurrentSpotlight));
        SyncOpenPanel();
        SpotlightAccentColor = s.AccentColor;

        MastheadBackdrop = s.MastheadBackdrop;
        ReadingListSpotlight = s.ReadingListSpotlight;

        OnPropertyChanged(nameof(HasContinueReading));
        OnPropertyChanged(nameof(HasRecentlyAdded));
        OnPropertyChanged(nameof(HasBecauseYouRead));
        OnPropertyChanged(nameof(HasSpotlight));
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
        IReadOnlyList<HomeResumeCard> ContinueReading,
        IReadOnlyList<SeriesCardSample> RecentlyAdded,
        IReadOnlyList<HomeCollectionCard> Collections,
        IReadOnlyList<BecauseYouReadRow> BecauseYouRead,
        IReadOnlyList<SpotlightIssueSample> Spotlight,
        HomeAttentionCard? Attention,
        Bitmap? MastheadBackdrop,
        Color AccentColor,
        ReadingListSpotlightSample? ReadingListSpotlight,
        IReadOnlyList<HomeUpNextRow> UpNext,
        IReadOnlyList<HomeResumeCard> BookUpNext,
        IReadOnlyList<HomeResumeCard> BookRecentlyAdded,
        IReadOnlyList<HomePullListItem> PullList);

    private void OnThemeApplied()
    {
        MastheadBackdrop = BuildMastheadBackdrop(RecentlyAdded, BecauseYouRead, ContinueReading, SpotlightItems, GetThemeBaseColor());
        UpdateMasthead();
    }

    private static SKColor GetThemeBaseColor()
    {
        if (Application.Current is { } app && app.TryGetResource("PbSurface0Color", null, out var resource) && resource is Color color)
        {
            return new SKColor(color.R, color.G, color.B);
        }

        return CoverWallRenderer.DefaultBaseColor;
    }

    private static Bitmap? BuildMastheadBackdrop(
        IReadOnlyList<SeriesCardSample> recentlyAdded,
        IReadOnlyList<BecauseYouReadRow> becauseYouRead,
        IReadOnlyList<HomeResumeCard> continueReading,
        IReadOnlyList<SpotlightIssueSample> spotlight,
        SKColor baseColor)
    {
        var covers = new List<Bitmap>();

        void TryAdd(Bitmap? bmp)
        {
            if (bmp is not null && covers.Count < 8 && !covers.Contains(bmp))
            {
                covers.Add(bmp);
            }
        }

        foreach (var card in recentlyAdded)
        {
            TryAdd(card.CoverKey is string key ? CoverImageCache.Get(key) : null);
        }

        foreach (var row in becauseYouRead)
        {
            foreach (var card in row.Cards)
            {
                TryAdd(card.CoverKey is string key ? CoverImageCache.Get(key) : null);
            }
        }

        foreach (var card in continueReading)
        {
            TryAdd(card.CoverImage as Bitmap);
        }

        foreach (var item in spotlight)
        {
            TryAdd(item.CoverImage);
        }

        return covers.Count == 0 ? null : CoverWallRenderer.Render(covers, new PixelSize(1600, 460), baseColor);
    }

    [RelayCommand]
    private void Refresh()
    {
        LoadFromDatabase();
        PlayEntranceAnimation = false;
        PlayEntranceAnimation = true;
    }
}
