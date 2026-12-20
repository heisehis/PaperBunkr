using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.ComicVine.Scraping;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Scraper;

public enum ScoreReasonTone
{
    Gain,
    Penalty,
    Neutral,
}

public sealed record ScoreReasonRow(string Text, string PointsText, ScoreReasonTone Tone)
{
    public bool IsGain => Tone == ScoreReasonTone.Gain;

    public bool IsPenalty => Tone == ScoreReasonTone.Penalty;

    public bool IsNeutral => Tone == ScoreReasonTone.Neutral;

    public static ScoreReasonRow From(ScoreReason reason)
    {
        double rounded = Math.Round(reason.Points);
        return rounded switch
        {
            > 0 => new ScoreReasonRow(reason.Text, $"+{rounded:0}", ScoreReasonTone.Gain),
            < 0 => new ScoreReasonRow(reason.Text, $"−{-rounded:0}", ScoreReasonTone.Penalty),
            _ => new ScoreReasonRow(reason.Text, "0", ScoreReasonTone.Neutral),
        };
    }
}

public static class MatchKindLabels
{
    public static string For(RunKind kind) => kind switch
    {
        RunKind.SameName => "Same name",
        RunKind.SimilarName => "Similar names",
        RunKind.AnnualOrSpecial => "Annuals & specials",
        RunKind.Collected => "Collected editions",
        RunKind.Reprint => "Other-language reprints",
        _ => kind.ToString(),
    };

    public static string FormatOf(string? name) => ComicFormatHints.FromText(name) switch
    {
        ComicFormatKind.Regular => "Issues",
        ComicFormatKind.Annual => "Annual",
        ComicFormatKind.TradePaperback or ComicFormatKind.Hardcover or ComicFormatKind.Omnibus or ComicFormatKind.GraphicNovel => "Collected",
        _ => "Special",
    };

    public static string DecadeOf(string? startYear) => int.TryParse(startYear, NumberStyles.Integer, CultureInfo.InvariantCulture, out int year) && year > 1900
        ? year >= 2000 ? $"{year / 10 * 10}s" : "Before 2000"
        : "Unknown";

    public static string LengthOf(int? count) => count switch
    {
        null or <= 0 => "Unknown",
        <= 12 => "1–12",
        <= 100 => "13–100",
        _ => "100+",
    };
}

public sealed partial class ComicVineMatchCandidateViewModel : ObservableObject
{
    private readonly Action<ComicVineMatchCandidateViewModel> _select;

    public const string UnlikelyGroupLabel = "Unlikely for this book";

    public ComicVineVolumeSearchResult Volume { get; }
    public double Score { get; }
    public bool IsUnlikely { get; }
    public RunKind Kind { get; }
    public string KindLabel => MatchKindLabels.For(Kind);
    public IReadOnlyList<ScoreReasonRow> ScoreReasons { get; }
    public string ScoreHelpText { get; }
    public ComicVineCoverCarouselViewModel CoverCarousel { get; }
    public string YearsText { get; }
    public string FormatText { get; }
    public string PublisherText => Volume.Publisher ?? string.Empty;
    public string StatusText => Volume.Status ?? string.Empty;
    public string ScoreText => Math.Round(Score).ToString("0", CultureInfo.InvariantCulture);
    public double MeterPercent => Math.Clamp(Score, 0, 110) / 110.0;
    public string? CoverMatchKey { get; set; }

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isExpanded;

    [ObservableProperty]
    private string _groupLabel = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoverMatchText))]
    [NotifyPropertyChangedFor(nameof(IsStrongCoverMatch))]
    private double? _coverMatch;

    public string CoverMatchText => CoverMatch is double value ? $"{Math.Round(value * 100):0}%" : "—";

    public bool IsStrongCoverMatch => CoverMatch is >= 0.85;

    public string? CoverImageUrl => Volume.ImageUrl;

    public string IssueCountLabel => Volume.CountOfIssues switch
    {
        1 => "1 issue",
        int count => $"{count} issues",
        null => string.Empty,
    };

    public string IssueCountText => Volume.CountOfIssues?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

    public ComicVineMatchCandidateViewModel(ScoredVolume scored, Action<ComicVineMatchCandidateViewModel> select,
        IDictionary<string, string>? coverSelectionMemory = null, string coverMemoryScope = "ComicVine", string? searchedTitle = null)
    {
        var volume = scored.Volume;
        Volume = volume;
        Score = scored.Score;
        IsUnlikely = scored.Match.IsUnlikely;
        Kind = RunKindClassifier.Classify(volume, searchedTitle ?? volume.Name);
        ScoreReasons = scored.Match.Reasons.Where(r => r.Kind != ScoreReasonKind.Recency).Select(ScoreReasonRow.From).ToList();
        ScoreHelpText = $"Score {Math.Round(Score):0}" + (ScoreReasons.Count == 0 ? string.Empty : ": " + string.Join("; ", ScoreReasons.Select(r => $"{r.Text} {r.PointsText}")));
        YearsText = Years(volume);
        FormatText = MatchKindLabels.FormatOf(volume.Name);
        _select = select;
        CoverCarousel = new ComicVineCoverCarouselViewModel(coverSelectionMemory);
        CoverCarousel.SetCovers(new[] { volume.ImageUrl }, $"{coverMemoryScope}:volume:{volume.Id}");
    }

    private static string Years(ComicVineVolumeSearchResult volume)
    {
        string start = volume.StartYear?.TrimEnd('-', ' ') ?? string.Empty;
        if (start.Length == 0)
        {
            return string.Empty;
        }

        if (volume.EndYear is int end && end.ToString(CultureInfo.InvariantCulture) != start)
        {
            return $"{start}–{end}";
        }

        return volume.EndYear is not null || volume.CountOfIssues is 1 ? start : $"{start}–";
    }

    public void SetIssueCoverPreview(ComicVineIssueSummary? issue, string provider, bool forceSeriesArt)
    {
        if (issue is null)
        {
            CoverCarousel.SetCovers(new[] { Volume.ImageUrl }, $"{provider}:volume:{Volume.Id}");
            return;
        }

        IEnumerable<string?> issueCovers = new[] { issue.ImageUrl }.Concat(issue.AlternateCoverUrls);
        IEnumerable<string?> allCovers = forceSeriesArt
            ? new[] { Volume.ImageUrl }.Concat(issueCovers)
            : issueCovers.Concat(new[] { Volume.ImageUrl });
        string? defaultCover = forceSeriesArt ? Volume.ImageUrl : issue.ImageUrl ?? Volume.ImageUrl;
        CoverCarousel.SetCovers(allCovers, $"{provider}:issue:{issue.Id}", defaultCover);
    }

    [RelayCommand]
    private void Select() => _select(this);
}

public sealed partial class ComicVineMatchReviewDialogViewModel : ObservableObject
{
    private static readonly (string Key, string Header)[] PickableColumns =
    [
        ("Years", "Years"), ("Issues", "Issues"), ("Publisher", "Publisher"), ("Format", "Format"), ("Cover", "Cover"),
        ("Match", "Match"), ("Status", "Status"), ("Score", "Score"), ("Id", "ID"),
    ];

    private static readonly string[] DefaultColumns = ["Years", "Issues", "Publisher", "Cover", "Match"];

    private readonly Action<ComicVineVolumeSearchResult?> _resolve;
    private readonly Action<MatchChoice?>? _resolveChoice;
    private readonly ScrapeOrchestrator.SearchAndRankDelegate _search;
    internal TimeSpan IssueLoadSettle { get; set; } = TimeSpan.FromMilliseconds(300);

    private readonly Func<int, CancellationToken, Task<IReadOnlyList<ComicVineIssueSummary>>>? _loadIssues;
    private readonly Func<int, CancellationToken, Task<ComicVineIssueSummary?>>? _findIssueCover;
    private readonly Func<ComicVineIssueSummary?, string?, CancellationToken, Task<double?>>? _coverSimilarity;
    private readonly IDictionary<string, string> _coverSelectionMemory;
    private readonly Func<ComicProvider, bool>? _switchProvider;
    private readonly bool _forceSeriesArt;
    private readonly bool _requireIssue;
    private readonly ComicFormatKind _bookFormat;
    private readonly ScrapeSettings? _settings;
    private readonly Action<ScrapeSettings>? _saveSettings;
    private readonly Action? _markPermanentlySkipped;
    private readonly List<ComicVineMatchCandidateViewModel> _all = new();
    private CancellationTokenSource? _coverLookupCts;
    private CancellationTokenSource? _coverMatchCts;
    private CancellationTokenSource? _issuesCts;
    private ComicVineIssueSummary? _selectedCoverIssue;
    private bool _settleLoads;
    private bool _closed;
    private int _issueLoadSequence;
    private bool _revertingProvider;
    private bool _rebuilding;

    public bool ShowCovers { get; }

    public bool ShowCoverCarousel => ShowCovers && SelectedCandidate?.CoverCarousel.HasAlternates == true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SkipLabel))]
    private bool _isCtrlHeldOverSkip;

    public string SkipLabel => IsCtrlHeldOverSkip ? "Skip this book (always)" : "Skip this book";

    public string? ResolvedCoverImageUrl => SelectedCandidate?.CoverCarousel.CurrentCoverUrl;

    public static IReadOnlyList<string> ProviderNames { get; } = ComicProviderFactory.ScrapeProviders.Select(ComicProviderFactory.DisplayName).ToList();

    [ObservableProperty]
    private string _providerText = "ComicVine";

    public bool IsVerseDbProvider => string.Equals(ProviderText, "VerseDB", StringComparison.Ordinal);

    public bool CanSwitchProvider => _switchProvider is not null;

    public string Title => $"Which {ProviderText} series is this?";

    partial void OnProviderTextChanged(string? oldValue, string newValue)
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(IsVerseDbProvider));
        if (_revertingProvider || _switchProvider is null)
        {
            return;
        }

        var provider = ComicProviderFactory.Parse(newValue);
        if (!_switchProvider(provider))
        {
            _revertingProvider = true;
            ProviderText = oldValue ?? ComicProviderFactory.DisplayName(ComicProvider.ComicVine);
            _revertingProvider = false;
            SearchStatus = ComicProviderFactory.MissingCredentialsMessage(provider);
            return;
        }

        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            _ = SearchCommand.ExecuteAsync(null);
        }
    }

    public string BookLabel { get; }

    [ObservableProperty]
    private string _searchQuery;

    [ObservableProperty]
    private bool _isSearching;

    [ObservableProperty]
    private string? _searchStatus;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCommand))]
    [NotifyPropertyChangedFor(nameof(ConfirmText))]
    private ComicVineMatchCandidateViewModel? _selectedCandidate;

    public MatchCandidateCollection Candidates { get; } = new();

    public DataGridCollectionView CandidatesView { get; }

    [ObservableProperty]
    private string _scoredAsText = string.Empty;

    [ObservableProperty]
    private string? _scoredNumber;

    [ObservableProperty]
    private int? _scoredYear;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGroupedByKind))]
    [NotifyPropertyChangedFor(nameof(IsGroupedByLikely))]
    [NotifyPropertyChangedFor(nameof(IsUngrouped))]
    private MatchGroupMode _groupMode;

    public bool IsGroupedByKind => GroupMode == MatchGroupMode.Kind;

    public bool IsGroupedByLikely => GroupMode == MatchGroupMode.Likely;

    public bool IsUngrouped => GroupMode == MatchGroupMode.None;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListView))]
    private bool _isGridView;

    public bool IsListView => !IsGridView;

    public ObservableCollection<MatchFacetGroupViewModel> FacetGroups { get; } = new();

    public ObservableCollection<MatchFacetViewModel> ActiveFilters { get; } = new();

    public bool HasActiveFilters => ActiveFilters.Count > 0;

    public string FiltersButtonText => ActiveFilters.Count == 0 ? "Filters" : $"Filters · {ActiveFilters.Count}";

    public IReadOnlyList<MatchColumnViewModel> Columns { get; }

    [ObservableProperty]
    private bool _isFiltersOpen;

    [ObservableProperty]
    private bool _isColumnsOpen;

    [RelayCommand]
    private void ToggleFilters() => IsFiltersOpen = !IsFiltersOpen;

    [RelayCommand]
    private void ToggleColumns() => IsColumnsOpen = !IsColumnsOpen;

    [ObservableProperty]
    private ComicVineMatchCandidateViewModel? _expandedCandidate;

    public ObservableCollection<MatchIssueRowViewModel> SelectedRunIssues { get; } = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCommand))]
    [NotifyPropertyChangedFor(nameof(ConfirmText))]
    private MatchIssueRowViewModel? _selectedIssue;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCommand))]
    private bool _isLoadingIssues;

    [ObservableProperty]
    private string? _issuesStatus;

    [ObservableProperty]
    private bool _isEditingFacts;

    [ObservableProperty]
    private string _editNumber = string.Empty;

    [ObservableProperty]
    private string _editYear = string.Empty;

    public BookFacts? CorrectedFacts { get; private set; }

    [ObservableProperty]
    private string _countsText = string.Empty;

    public string ConfirmText
    {
        get
        {
            if (SelectedCandidate is not { } candidate)
            {
                return "OK";
            }

            string year = string.IsNullOrWhiteSpace(candidate.Volume.StartYear) ? string.Empty : $" ({candidate.Volume.StartYear})";
            string issue = SelectedIssue is { } chosen ? $" #{chosen.NumberText}" : string.Empty;
            return $"Use {candidate.Volume.Name}{year}{issue}";
        }
    }

    public ComicVineMatchReviewDialogViewModel(
        string bookLabel,
        string initialQuery,
        RankedSearch initialCandidates,
        ScrapeOrchestrator.SearchAndRankDelegate search,
        Action<ComicVineVolumeSearchResult?> resolve,
        Func<int, Task<IReadOnlyList<ComicVineIssueSummary>>>? loadIssues = null,
        ComicProvider provider = ComicProvider.ComicVine,
        Func<ComicProvider, bool>? switchProvider = null,
        bool forceSeriesArt = true,
        bool showCovers = true,
        Func<int, CancellationToken, Task<ComicVineIssueSummary?>>? findIssueCover = null,
        Action? markPermanentlySkipped = null,
        IDictionary<string, string>? coverSelectionMemory = null,
        Action<MatchChoice?>? resolveChoice = null,
        ScrapeSettings? settings = null,
        Action<ScrapeSettings>? saveSettings = null,
        ComicFormatKind bookFormat = ComicFormatKind.Regular,
        Func<ComicVineIssueSummary?, string?, CancellationToken, Task<double?>>? coverSimilarity = null,
        bool requireIssue = false,
        Func<int, CancellationToken, Task<IReadOnlyList<ComicVineIssueSummary>>>? loadIssuesWithCancel = null)
    {
        BookLabel = bookLabel;
        _providerText = ComicProviderFactory.DisplayName(provider);
        _switchProvider = switchProvider;
        _searchQuery = initialQuery;
        _search = search;
        _resolve = resolve;
        _resolveChoice = resolveChoice;
        _loadIssues = loadIssuesWithCancel ?? (loadIssues is null ? null : (id, _) => loadIssues(id));
        _forceSeriesArt = forceSeriesArt;
        ShowCovers = showCovers;
        _findIssueCover = findIssueCover;
        _coverSimilarity = coverSimilarity;
        _coverSelectionMemory = coverSelectionMemory ?? new Dictionary<string, string>(StringComparer.Ordinal);
        _markPermanentlySkipped = markPermanentlySkipped;
        _settings = settings;
        _saveSettings = saveSettings;
        _bookFormat = bookFormat;
        _requireIssue = requireIssue;
        _groupMode = settings?.MatchGroupMode ?? MatchGroupMode.Kind;

        var shown = settings?.MatchColumns is { Count: > 0 } saved ? saved.ToHashSet(StringComparer.Ordinal) : DefaultColumns.ToHashSet(StringComparer.Ordinal);
        Columns = PickableColumns.Select(c => new MatchColumnViewModel(c.Key, c.Header, shown.Contains(c.Key), OnColumnsChanged)).ToList();

        CandidatesView = new DataGridCollectionView(Candidates) { Filter = o => o is ComicVineMatchCandidateViewModel c && PassesFilters(c) };
        ActiveFilters.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasActiveFilters));
            OnPropertyChanged(nameof(FiltersButtonText));
        };
        SetCandidates(initialCandidates);
        _settleLoads = true;
    }

    public bool IsColumnVisible(string key) => Columns.FirstOrDefault(c => c.Key == key)?.IsVisible ?? key == "Series";

    private void OnColumnsChanged()
    {
        OnPropertyChanged(nameof(Columns));
        if (_settings is null)
        {
            return;
        }

        _settings.MatchColumns = Columns.Where(c => c.IsVisible).Select(c => c.Key).ToList();
        _saveSettings?.Invoke(_settings);
    }

    private void SetCandidates(RankedSearch ranked)
    {
        _coverMatchCts?.Cancel();
        ScoredNumber = ranked.ScoredNumber;
        ScoredYear = ranked.ScoredYear;
        ScoredAsText = ScoredAs(string.IsNullOrWhiteSpace(ranked.BookLabel) ? BookLabel : ranked.BookLabel, ranked.ScoredYear);

        _all.Clear();
        foreach (var candidate in ranked)
        {
            _all.Add(new ComicVineMatchCandidateViewModel(candidate, Select, _coverSelectionMemory, ProviderText, SearchQuery));
        }

        ExpandedCandidate = null;
        BuildFacets();
        Rebuild(selectFirst: true);
        string wanted = ComicFormatHints.CleanQuery(SearchQuery ?? string.Empty);
        SearchStatus = !string.IsNullOrWhiteSpace(ranked.SearchHint)
            ? ranked.SearchHint
            : ranked.Count == 0
                ? $"{ProviderText} has nothing called “{wanted}”. Try fewer words, or another source."
                : wanted.Length > 0 && !_all.Any(c => Paperbunkr.Data.Metadata.TitleNormalizer.NamesMatch(c.Volume.Name, wanted))
                    ? $"{ProviderText} has no run called “{wanted}”. These are the closest names."
                    : null;
    }

    private static string ScoredAs(string bookLabel, int? year) =>
        $"Scored as {bookLabel} · " + (year is int y ? y.ToString(CultureInfo.InvariantCulture) : "no year");

    private void BuildFacets()
    {
        var previouslyActive = ActiveFilters.Select(f => (f.Group, f.Value)).ToHashSet();
        ActiveFilters.Clear();
        FacetGroups.Clear();
        AddFacetGroup("Publisher", c => string.IsNullOrWhiteSpace(c.Volume.Publisher) ? "Unknown" : c.Volume.Publisher!);
        AddFacetGroup("Started", c => MatchKindLabels.DecadeOf(c.Volume.StartYear));
        AddFacetGroup("Format", c => c.FormatText);
        AddFacetGroup("Length", c => MatchKindLabels.LengthOf(c.Volume.CountOfIssues));

        void AddFacetGroup(string title, Func<ComicVineMatchCandidateViewModel, string> valueOf)
        {
            var facets = _all.GroupBy(valueOf)
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
                .Select(g => new MatchFacetViewModel(title, g.Key, g.Count(), OnFacetChanged))
                .ToList();
            FacetGroups.Add(new MatchFacetGroupViewModel(title, facets));
            foreach (var facet in facets.Where(f => previouslyActive.Contains((f.Group, f.Value))))
            {
                facet.IsActive = true;
            }
        }
    }

    private static string FacetValue(ComicVineMatchCandidateViewModel candidate, string group) => group switch
    {
        "Publisher" => string.IsNullOrWhiteSpace(candidate.Volume.Publisher) ? "Unknown" : candidate.Volume.Publisher!,
        "Started" => MatchKindLabels.DecadeOf(candidate.Volume.StartYear),
        "Format" => candidate.FormatText,
        "Length" => MatchKindLabels.LengthOf(candidate.Volume.CountOfIssues),
        _ => string.Empty,
    };

    private bool PassesFilters(ComicVineMatchCandidateViewModel candidate) =>
        ActiveFilters.GroupBy(f => f.Group).All(group => group.Any(f => FacetValue(candidate, f.Group) == f.Value));

    private void OnFacetChanged()
    {
        var active = FacetGroups.SelectMany(g => g.Facets).Where(f => f.IsActive).ToList();
        if (!active.SequenceEqual(ActiveFilters))
        {
            ActiveFilters.Clear();
            foreach (var facet in active)
            {
                ActiveFilters.Add(facet);
            }
        }

        if (_rebuilding)
        {
            return;
        }

        CandidatesView.Refresh();
        KeepSelectionVisible();
        UpdateCounts();
    }

    [RelayCommand]
    private void ClearFilters()
    {
        foreach (var facet in ActiveFilters.ToList())
        {
            facet.IsActive = false;
        }
    }

    [RelayCommand]
    private void RemoveFilter(MatchFacetViewModel facet) => facet.IsActive = false;

    partial void OnGroupModeChanged(MatchGroupMode value)
    {
        if (_settings is not null)
        {
            _settings.MatchGroupMode = value;
            _saveSettings?.Invoke(_settings);
        }

        Rebuild(selectFirst: false);
    }

    [RelayCommand]
    private void SetGroupMode(string mode) => GroupMode = Enum.TryParse(mode, out MatchGroupMode parsed) ? parsed : MatchGroupMode.Kind;

    [RelayCommand]
    private void ShowList() => IsGridView = false;

    [RelayCommand]
    private void ShowGrid() => IsGridView = true;

    private void Rebuild(bool selectFirst)
    {
        var keep = SelectedCandidate;
        IReadOnlyList<RunKind> kindOrder = RunKindClassifier.GroupOrder(_bookFormat);
        IEnumerable<ComicVineMatchCandidateViewModel> ordered = GroupMode switch
        {
            MatchGroupMode.Kind => _all.OrderBy(c => kindOrder.ToList().IndexOf(c.Kind)).ThenBy(c => c.IsUnlikely).ThenByDescending(c => c.Score),
            MatchGroupMode.Likely => _all.OrderBy(c => c.IsUnlikely).ThenByDescending(c => c.Score),
            _ => _all.OrderByDescending(c => c.Score),
        };

        _rebuilding = true;
        try
        {
            foreach (var candidate in _all)
            {
                candidate.GroupLabel = GroupMode switch
                {
                    MatchGroupMode.Kind => candidate.KindLabel,
                    MatchGroupMode.Likely => candidate.IsUnlikely ? ComicVineMatchCandidateViewModel.UnlikelyGroupLabel : string.Empty,
                    _ => string.Empty,
                };
            }

            bool grouped = GroupMode != MatchGroupMode.None;
            if (CandidatesView.SortDescriptions.Count > 0)
            {
                CandidatesView.SortDescriptions.Clear();
            }

            if (!grouped && CandidatesView.GroupDescriptions.Count > 0)
            {
                CandidatesView.GroupDescriptions.Clear();
            }

            Candidates.ReplaceAll(ordered);

            if (grouped && CandidatesView.GroupDescriptions.Count == 0)
            {
                CandidatesView.GroupDescriptions.Add(new DataGridPathGroupDescription(nameof(ComicVineMatchCandidateViewModel.GroupLabel)));
            }
        }
        finally
        {
            _rebuilding = false;
        }

        var visible = VisibleCandidates();
        SelectedCandidate = !selectFirst && keep is not null && visible.Contains(keep) ? keep : visible.FirstOrDefault();
        UpdateCounts();
    }

    public IReadOnlyList<ComicVineMatchCandidateViewModel> VisibleCandidates() =>
        CandidatesView.Cast<object>().OfType<ComicVineMatchCandidateViewModel>().ToList();

    private void KeepSelectionVisible()
    {
        var visible = VisibleCandidates();
        if (SelectedCandidate is null || !visible.Contains(SelectedCandidate))
        {
            SelectedCandidate = visible.FirstOrDefault();
        }
    }

    private void UpdateCounts()
    {
        int shown = VisibleCandidates().Count;
        string runs = _all.Count == 1 ? "1 run" : $"{_all.Count} runs";
        CountsText = shown == _all.Count ? runs : $"{runs} · {shown} shown";
    }

    public void MoveSelection(int delta)
    {
        var visible = VisibleCandidates();
        if (visible.Count == 0)
        {
            return;
        }

        int index = SelectedCandidate is null ? -1 : visible.ToList().IndexOf(SelectedCandidate);
        int next = index < 0 ? (delta > 0 ? 0 : visible.Count - 1) : Math.Clamp(index + delta, 0, visible.Count - 1);
        SelectedCandidate = visible[next];
    }

    [RelayCommand]
    private void ToggleExpand(ComicVineMatchCandidateViewModel? candidate)
    {
        if (candidate is null)
        {
            return;
        }

        ExpandedCandidate = ReferenceEquals(ExpandedCandidate, candidate) ? null : candidate;
    }

    public void ExpandSelected() => ExpandedCandidate = SelectedCandidate;

    public void CollapseExpanded() => ExpandedCandidate = null;

    partial void OnExpandedCandidateChanged(ComicVineMatchCandidateViewModel? oldValue, ComicVineMatchCandidateViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsExpanded = false;
        }

        if (newValue is not null)
        {
            newValue.IsExpanded = true;
        }
    }

    private void Select(ComicVineMatchCandidateViewModel candidate) => SelectedCandidate = candidate;

    partial void OnSelectedCandidateChanged(ComicVineMatchCandidateViewModel? oldValue, ComicVineMatchCandidateViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.CoverCarousel.PropertyChanged -= OnSelectedCoverChanged;
        }

        foreach (ComicVineMatchCandidateViewModel c in _all)
        {
            c.IsSelected = ReferenceEquals(c, newValue);
        }

        if (newValue is not null)
        {
            newValue.CoverCarousel.PropertyChanged += OnSelectedCoverChanged;
        }

        if (!ReferenceEquals(oldValue, newValue) && !_closed)
        {
            if (_loadIssues is null)
            {
                if (newValue is not null)
                {
                    _ = RefreshCoverAsync(newValue, _settleLoads);
                }
            }
            else
            {
                _ = LoadIssuesAsync(newValue, _settleLoads);
            }
        }

        OnPropertyChanged(nameof(ResolvedCoverImageUrl));
        OnPropertyChanged(nameof(ShowCoverCarousel));
    }

    private void OnSelectedCoverChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ComicVineCoverCarouselViewModel.HasAlternates))
        {
            OnPropertyChanged(nameof(ShowCoverCarousel));
        }

        if (e.PropertyName == nameof(ComicVineCoverCarouselViewModel.CurrentCoverUrl))
        {
            OnPropertyChanged(nameof(ResolvedCoverImageUrl));
        }
    }

    private async Task RefreshCoverAsync(ComicVineMatchCandidateViewModel candidate, bool settle)
    {
        _coverLookupCts?.Cancel();
        _coverMatchCts?.Cancel();
        _selectedCoverIssue = null;
        candidate.SetIssueCoverPreview(null, ProviderText, _forceSeriesArt);
        OnPropertyChanged(nameof(ResolvedCoverImageUrl));

        if (_findIssueCover is null)
        {
            _ = RefreshCoverMatchesAsync();
            return;
        }

        var cts = new CancellationTokenSource();
        _coverLookupCts = cts;
        try
        {
            if (settle && IssueLoadSettle > TimeSpan.Zero)
            {
                await Task.Delay(IssueLoadSettle, cts.Token).ConfigureAwait(true);
            }

            ComicVineIssueSummary? issue = await _findIssueCover(candidate.Volume.Id, cts.Token).ConfigureAwait(true);
            if (!cts.IsCancellationRequested)
            {
                _selectedCoverIssue = issue;
                candidate.SetIssueCoverPreview(issue, ProviderText, _forceSeriesArt);
                OnPropertyChanged(nameof(ResolvedCoverImageUrl));
                _ = RefreshCoverMatchesAsync();
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task LoadIssuesAsync(ComicVineMatchCandidateViewModel? candidate, bool settle)
    {
        int sequence = ++_issueLoadSequence;
        _issuesCts?.Cancel();
        _coverMatchCts?.Cancel();
        SelectedRunIssues.Clear();
        SelectedIssue = null;
        if (candidate is null || _loadIssues is null)
        {
            IsLoadingIssues = false;
            IssuesStatus = null;
            return;
        }

        var cts = new CancellationTokenSource();
        _issuesCts = cts;
        IsLoadingIssues = true;
        IssuesStatus = "Loading issues…";
        IReadOnlyList<ComicVineIssueSummary> issues;
        try
        {
            if (settle && IssueLoadSettle > TimeSpan.Zero)
            {
                await Task.Delay(IssueLoadSettle, cts.Token).ConfigureAwait(true);
            }

            issues = await _loadIssues(candidate.Volume.Id, cts.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (ComicVineException)
        {
            issues = Array.Empty<ComicVineIssueSummary>();
        }

        if (sequence != _issueLoadSequence || cts.IsCancellationRequested)
        {
            return;
        }

        ComicVineIssueSummary? book = ScrapeOrchestrator.FindByNumber(issues, ScoredNumber);
        MatchIssueRowViewModel? bookRow = null;
        foreach (var summary in issues)
        {
            var row = new MatchIssueRowViewModel(summary, ReferenceEquals(summary, book));
            SelectedRunIssues.Add(row);
            if (row.IsBookIssue)
            {
                bookRow = row;
            }
        }

        IsLoadingIssues = false;
        IssuesStatus = issues.Count == 0
            ? "No issues listed for this run"
            : bookRow is not null
                ? $"Your #{ScoredNumber} found"
                : string.IsNullOrWhiteSpace(ScoredNumber) ? "Pick your issue" : $"No #{ScoredNumber} in this run - pick one";
        SelectedIssue = bookRow;
        if (bookRow is null)
        {
            candidate.SetIssueCoverPreview(null, ProviderText, _forceSeriesArt);
            OnPropertyChanged(nameof(ResolvedCoverImageUrl));
        }

        _ = RefreshCoverMatchesAsync();
    }

    partial void OnSelectedIssueChanged(MatchIssueRowViewModel? value)
    {
        if (SelectedCandidate is { } candidate && value is not null)
        {
            candidate.SetIssueCoverPreview(value.Summary, ProviderText, _forceSeriesArt);
            OnPropertyChanged(nameof(ResolvedCoverImageUrl));
            _ = RefreshCoverMatchesAsync();
        }
    }

    public async Task RefreshCoverMatchesAsync()
    {
        if (_coverSimilarity is null || _closed)
        {
            return;
        }

        _coverMatchCts?.Cancel();
        if (SelectedCandidate is not { } target || (_loadIssues is not null && IsLoadingIssues))
        {
            return;
        }

        ComicVineIssueSummary? issue = _loadIssues is not null ? SelectedIssue?.Summary : _selectedCoverIssue;
        string key = issue is null ? "series" : $"issue:{issue.Id}";
        if (target.CoverMatchKey == key)
        {
            return;
        }

        var cts = new CancellationTokenSource();
        _coverMatchCts = cts;
        try
        {
            double? similarity = await _coverSimilarity(issue, target.Volume.ImageUrl, cts.Token).ConfigureAwait(true);
            if (cts.IsCancellationRequested)
            {
                return;
            }

            target.CoverMatchKey = key;
            target.CoverMatch = similarity;
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void StopBackgroundWork()
    {
        _closed = true;
        _issueLoadSequence++;
        _issuesCts?.Cancel();
        _coverLookupCts?.Cancel();
        _coverMatchCts?.Cancel();
    }

    [RelayCommand]
    private void EditFacts()
    {
        EditNumber = ScoredNumber ?? string.Empty;
        EditYear = ScoredYear?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        IsEditingFacts = true;
    }

    [RelayCommand]
    private void CancelEditFacts() => IsEditingFacts = false;

    [RelayCommand]
    private async Task ApplyFacts()
    {
        int? year = int.TryParse(EditYear, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : null;
        CorrectedFacts = new BookFacts(string.IsNullOrWhiteSpace(EditNumber) ? null : EditNumber.Trim(), year);
        IsEditingFacts = false;
        await RunSearchAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task Search() => await RunSearchAsync().ConfigureAwait(true);

    private async Task RunSearchAsync()
    {
        if (string.IsNullOrWhiteSpace(SearchQuery) || IsSearching)
        {
            return;
        }

        IsSearching = true;
        SearchStatus = null;
        try
        {
            var results = await _search(SearchQuery, CancellationToken.None, CorrectedFacts).ConfigureAwait(true);
            SetCandidates(results);
        }
        finally
        {
            IsSearching = false;
        }
    }

    private bool CanConfirm() =>
        SelectedCandidate is not null
        && (!_requireIssue || _loadIssues is null || SelectedIssue is not null || (!IsLoadingIssues && SelectedRunIssues.Count == 0));

    [RelayCommand(CanExecute = nameof(CanConfirm))]
    private void Confirm()
    {
        var choice = new MatchChoice(SelectedCandidate!.Volume, SelectedIssue?.Summary, CorrectedFacts);
        StopBackgroundWork();
        if (_resolveChoice is not null)
        {
            _resolveChoice(choice);
        }
        else
        {
            _resolve(choice.Volume);
        }
    }

    [RelayCommand]
    private void Skip()
    {
        StopBackgroundWork();
        if (_resolveChoice is not null)
        {
            _resolveChoice(null);
        }
        else
        {
            _resolve(null);
        }
    }

    [RelayCommand]
    private void SkipPermanently()
    {
        _markPermanentlySkipped?.Invoke();
        Skip();
    }
}
