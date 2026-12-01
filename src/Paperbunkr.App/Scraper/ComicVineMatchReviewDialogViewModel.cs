using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.ComicVine.Scraping;
using Paperbunkr.Data.Entities;
using System.Collections.ObjectModel;
using System.Threading;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.Scraper;

public sealed partial class ComicVineMatchCandidateViewModel : ObservableObject
{
    private readonly Action<ComicVineMatchCandidateViewModel> _select;

    public ComicVineVolumeSearchResult Volume { get; }
    public double Score { get; }
    public ComicVineCoverCarouselViewModel CoverCarousel { get; }

    [ObservableProperty]
    private bool _isSelected;

    public string? CoverImageUrl => Volume.ImageUrl;

    public string IssueCountLabel => Volume.CountOfIssues switch
    {
        1 => "1 issue",
        int count => $"{count} issues",
        null => string.Empty,
    };

    public ComicVineMatchCandidateViewModel(ComicVineVolumeSearchResult volume, double score, Action<ComicVineMatchCandidateViewModel> select,
        IDictionary<string, string>? coverSelectionMemory = null, string coverMemoryScope = "ComicVine")
    {
        Volume = volume;
        Score = score;
        _select = select;
        CoverCarousel = new ComicVineCoverCarouselViewModel(coverSelectionMemory);
        CoverCarousel.SetCovers(new[] { volume.ImageUrl }, $"{coverMemoryScope}:volume:{volume.Id}");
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
    private readonly Action<ComicVineVolumeSearchResult?> _resolve;
    private readonly ScrapeOrchestrator.SearchAndRankDelegate _search;
    private readonly Func<int, Task<IReadOnlyList<ComicVineIssueSummary>>>? _loadIssues;
    private readonly Func<int, CancellationToken, Task<ComicVineIssueSummary?>>? _findIssueCover;
    private readonly IDictionary<string, string> _coverSelectionMemory;
    private readonly Func<ComicProvider, bool>? _switchProvider;
    private readonly bool _forceSeriesArt;
    private readonly Action? _markPermanentlySkipped;
    private CancellationTokenSource? _coverLookupCts;
    private bool _revertingProvider;

    public bool ShowCovers { get; }

    public bool ShowCoverCarousel => ShowCovers && SelectedCandidate?.CoverCarousel.HasAlternates == true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SkipLabel))]
    private bool _isCtrlHeldOverSkip;

    public string SkipLabel => IsCtrlHeldOverSkip ? "Skip this book (always)" : "Skip this book";

    public string? ResolvedCoverImageUrl => SelectedCandidate?.CoverCarousel.CurrentCoverUrl;

    public static IReadOnlyList<string> ProviderNames { get; } = ComicProviderFactory.All.Select(ComicProviderFactory.DisplayName).ToList();

    [ObservableProperty]
    private string _providerText = "ComicVine";

    public bool CanSwitchProvider => _switchProvider is not null;

    public string Title => $"Which {ProviderText} series is this?";

    partial void OnProviderTextChanged(string? oldValue, string newValue)
    {
        OnPropertyChanged(nameof(Title));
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
    private ComicVineIssueReviewDialogViewModel? _issuePeek;

    [ObservableProperty]
    private string _searchQuery;

    [ObservableProperty]
    private bool _isSearching;

    [ObservableProperty]
    private string? _searchStatus;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCommand))]
    [NotifyCanExecuteChangedFor(nameof(ShowIssuesCommand))]
    private ComicVineMatchCandidateViewModel? _selectedCandidate;

    public ObservableCollection<ComicVineMatchCandidateViewModel> Candidates { get; } = new();

    public ComicVineMatchReviewDialogViewModel(
        string bookLabel,
        string initialQuery,
        IReadOnlyList<(ComicVineVolumeSearchResult Volume, double Score)> initialCandidates,
        ScrapeOrchestrator.SearchAndRankDelegate search,
        Action<ComicVineVolumeSearchResult?> resolve,
        Func<int, Task<IReadOnlyList<ComicVineIssueSummary>>>? loadIssues = null,
        ComicProvider provider = ComicProvider.ComicVine,
        Func<ComicProvider, bool>? switchProvider = null,
        bool forceSeriesArt = true,
        bool showCovers = true,
        Func<int, CancellationToken, Task<ComicVineIssueSummary?>>? findIssueCover = null,
        Action? markPermanentlySkipped = null,
        IDictionary<string, string>? coverSelectionMemory = null)
    {
        BookLabel = bookLabel;
        _providerText = ComicProviderFactory.DisplayName(provider);
        _switchProvider = switchProvider;
        _searchQuery = initialQuery;
        _search = search;
        _resolve = resolve;
        _loadIssues = loadIssues;
        _forceSeriesArt = forceSeriesArt;
        ShowCovers = showCovers;
        _findIssueCover = findIssueCover;
        _coverSelectionMemory = coverSelectionMemory ?? new Dictionary<string, string>(StringComparer.Ordinal);
        _markPermanentlySkipped = markPermanentlySkipped;
        SetCandidates(initialCandidates);
    }

    private void SetCandidates(IReadOnlyList<(ComicVineVolumeSearchResult Volume, double Score)> ranked)
    {
        Candidates.Clear();
        SelectedCandidate = null;
        foreach (var candidate in ranked.OrderByDescending(c => c.Score))
        {
            Candidates.Add(new ComicVineMatchCandidateViewModel(candidate.Volume, candidate.Score, Select, _coverSelectionMemory, ProviderText));
        }

        if (Candidates.Count > 0)
        {
            Select(Candidates[0]);
        }

        SearchStatus = ranked.Count == 0 ? "No matches found - try a different search." : null;
    }

    private void Select(ComicVineMatchCandidateViewModel candidate) => SelectedCandidate = candidate;

    partial void OnSelectedCandidateChanged(ComicVineMatchCandidateViewModel? oldValue, ComicVineMatchCandidateViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.CoverCarousel.PropertyChanged -= OnSelectedCoverChanged;
        }

        foreach (ComicVineMatchCandidateViewModel c in Candidates)
        {
            c.IsSelected = ReferenceEquals(c, newValue);
        }

        if (newValue is not null)
        {
            newValue.CoverCarousel.PropertyChanged += OnSelectedCoverChanged;
            _ = RefreshCoverAsync(newValue);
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

    private async Task RefreshCoverAsync(ComicVineMatchCandidateViewModel candidate)
    {
        _coverLookupCts?.Cancel();
        candidate.SetIssueCoverPreview(null, ProviderText, _forceSeriesArt);
        OnPropertyChanged(nameof(ResolvedCoverImageUrl));

        if (_findIssueCover is null)
        {
            return;
        }

        var cts = new CancellationTokenSource();
        _coverLookupCts = cts;
        try
        {
            ComicVineIssueSummary? issue = await _findIssueCover(candidate.Volume.Id, cts.Token).ConfigureAwait(true);
            if (!cts.IsCancellationRequested)
            {
                candidate.SetIssueCoverPreview(issue, ProviderText, _forceSeriesArt);
                OnPropertyChanged(nameof(ResolvedCoverImageUrl));
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    [RelayCommand]
    private async Task Search()
    {
        if (string.IsNullOrWhiteSpace(SearchQuery) || IsSearching)
        {
            return;
        }

        IsSearching = true;
        SearchStatus = null;
        try
        {
            var results = await _search(SearchQuery, CancellationToken.None).ConfigureAwait(true);
            SetCandidates(results);
        }
        finally
        {
            IsSearching = false;
        }
    }

    private bool CanConfirm() => SelectedCandidate is not null;

    [RelayCommand(CanExecute = nameof(CanConfirm))]
    private void Confirm() => _resolve(SelectedCandidate!.Volume);

    [RelayCommand]
    private void Skip() => _resolve(null);

    [RelayCommand]
    private void SkipPermanently()
    {
        _markPermanentlySkipped?.Invoke();
        _resolve(null);
    }

    private bool CanShowIssues() => SelectedCandidate is not null && _loadIssues is not null;

    [RelayCommand(CanExecute = nameof(CanShowIssues))]
    private async Task ShowIssues()
    {
        IReadOnlyList<ComicVineIssueSummary> issues = await _loadIssues!(SelectedCandidate!.Volume.Id).ConfigureAwait(true);
        IssuePeek = new ComicVineIssueReviewDialogViewModel(
            BookLabel, issues, preSelected: null, readOnlyPeek: true, _ => IssuePeek = null, ShowCovers,
            coverSelectionMemory: _coverSelectionMemory, coverMemoryScope: ProviderText);
    }
}
