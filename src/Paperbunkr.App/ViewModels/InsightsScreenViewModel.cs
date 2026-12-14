using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public partial class InsightsScreenViewModel : ViewModelBase
{
    private readonly Action<int> _goReaderForIssue;
    private readonly Action<int> _goDetailForSeries;
    private readonly Action<int, BookFormat> _goReaderForBook;
    private readonly Func<DateTime> _nowUtc;
    private InsightsSnapshot? _cache;

    private readonly Action _openNewGoalDialog;

    public InsightsScreenViewModel(
        Action<int> goReaderForIssue,
        Action<int> goDetailForSeries,
        Action<string> goLibraryWithSearch,
        Action openNewGoalDialog,
        IDialogService dialogs,
        IReadingEventRecorder? readingEventRecorder = null,
        Func<DateTime>? nowUtc = null,
        IActivityService? activity = null,
        Action<int, BookFormat>? goReaderForBook = null,
        Action<int>? goBookDetailForBook = null,
        HistoryTabViewModel? history = null,
        InsightsPreferences? preferences = null,
        Action? openDuplicateReview = null)
    {
        _goReaderForIssue = goReaderForIssue;
        _goDetailForSeries = goDetailForSeries;
        _goReaderForBook = goReaderForBook ?? ((_, _) => { });
        _nowUtc = nowUtc ?? (() => DateTime.UtcNow);
        _openNewGoalDialog = openNewGoalDialog;
        Activity = activity;
        Stats = new StatsScreenViewModel(goLibraryWithSearch, readingEventRecorder, nowUtc);
        Recap = new RecapViewModel(readingEventRecorder, nowUtc);
        Goals = new GoalsViewModel(dialogs, readingEventRecorder, nowUtc) { Activity = activity };
        History = history ?? new HistoryTabViewModel(
            goReaderForIssue, goDetailForSeries, goReaderForBook ?? ((_, _) => { }), goBookDetailForBook ?? (_ => { }),
            dialogs, readingEventRecorder, activity, nowUtc: nowUtc);
        History.Preferences = preferences;
        Stats.OpenDuplicateReview = openDuplicateReview;
        Stats.GoDetailForSeries = goDetailForSeries;
        Stats.Activity = activity;

        if (readingEventRecorder is not null)
        {
            readingEventRecorder.ReadingEventRecorded += () =>
            {
                _cache = null;
                _refreshGeneration++;
                if (IsActive)
                {
                    Refresh();
                }
            };
        }
    }

    public bool IsActive { get; set; }

    public IActivityService? Activity { get; }

    public StatsScreenViewModel Stats { get; }

    public RecapViewModel Recap { get; }

    public GoalsViewModel Goals { get; }

    public HistoryTabViewModel History { get; }

    [RelayCommand]
    private void AddGoal() => _openNewGoalDialog();

    [ObservableProperty]
    private bool _isTrendsTabSelected;

    [ObservableProperty]
    private bool _isRecapTabSelected;

    [ObservableProperty]
    private bool _isHistoryTabSelected;

    partial void OnIsTrendsTabSelectedChanged(bool value)
    {
        if (value)
        {
            IsRecapTabSelected = false;
            IsHistoryTabSelected = false;
        }

        Stats.IsActive = value;
        if (value)
        {
            Stats.Refresh();
        }

        OnPropertyChanged(nameof(IsTodayTabSelected));
    }

    partial void OnIsRecapTabSelectedChanged(bool value)
    {
        if (value)
        {
            IsTrendsTabSelected = false;
            IsHistoryTabSelected = false;
        }

        Recap.IsActive = value;
        if (value)
        {
            Recap.Refresh();
        }

        OnPropertyChanged(nameof(IsTodayTabSelected));
    }

    partial void OnIsHistoryTabSelectedChanged(bool value)
    {
        if (value)
        {
            IsTrendsTabSelected = false;
            IsRecapTabSelected = false;
        }

        History.IsActive = value;
        if (value)
        {
            History.Refresh();
        }

        OnPropertyChanged(nameof(IsTodayTabSelected));
    }

    public bool IsTodayTabSelected => !IsTrendsTabSelected && !IsHistoryTabSelected && !IsRecapTabSelected;

    [RelayCommand]
    private void SelectTodayTab()
    {
        IsTrendsTabSelected = false;
        IsHistoryTabSelected = false;
        IsRecapTabSelected = false;
        _pluginWidgets = null;
        OnPropertyChanged(nameof(PluginWidgets));
        OnPropertyChanged(nameof(HasPluginWidgets));
    }

    private IReadOnlyList<Paperbunkr.App.Plugins.PluginView>? _pluginWidgets;

    public IReadOnlyList<Paperbunkr.App.Plugins.PluginView> PluginWidgets =>
        _pluginWidgets ??= Paperbunkr.App.Plugins.PluginHostService.Current?.GetInsightsWidgets() ?? Array.Empty<Paperbunkr.App.Plugins.PluginView>();

    public bool HasPluginWidgets => PluginWidgets.Count > 0;

    [RelayCommand]
    private void SelectTrendsTab() => IsTrendsTabSelected = true;

    [RelayCommand]
    private void SelectHistoryTab() => IsHistoryTabSelected = true;

    [RelayCommand]
    private void SelectRecapTab()
    {
        if (IsRecapAvailable)
        {
            IsRecapTabSelected = true;
        }
    }

    public bool IsRecapAvailable => IsWithinYearEndWindow(_nowUtc());

    internal static bool IsWithinYearEndWindow(DateTime nowUtc)
    {
        var local = nowUtc.ToLocalTime();
        return local.Month == 12;
    }

    [ObservableProperty]
    private InsightsSnapshot? _snapshot;

    [ObservableProperty]
    private string? _recommendationsSeedName;

    public ObservableCollection<InsightsRecommendationCard> Recommendations { get; } = new();

    public bool HasRecommendations => Recommendations.Count > 0;

    public InsightsRecommendationCard? PrimaryRecommendation => Recommendations.Count > 0 ? Recommendations[0] : null;

    public IReadOnlyList<InsightsRecommendationCard> SecondaryRecommendations => Recommendations.Skip(1).ToList();

    public bool HasSecondaryRecommendations => SecondaryRecommendations.Count > 0;

    public ObservableCollection<AttentionRow> ContinueRows { get; } = new();
    public ObservableCollection<AttentionRow> AlmostDoneRows { get; } = new();
    public ObservableCollection<AttentionRow> DiveInRows { get; } = new();
    public ObservableCollection<GapRow> GapRows { get; } = new();

    public int ContinueCount => Snapshot?.Continue.Count ?? 0;
    public int AlmostDoneCount => Snapshot?.AlmostDone.Count ?? 0;
    public int DiveInCount => Snapshot?.DiveIn.Count ?? 0;
    public int GapCount => Snapshot?.Gaps.Count ?? 0;

    public bool ContinueEmpty => ContinueCount == 0;
    public bool AlmostDoneEmpty => AlmostDoneCount == 0;
    public bool DiveInEmpty => DiveInCount == 0;
    public bool GapEmpty => GapCount == 0;

    public bool ReadingAllClear => ContinueEmpty && AlmostDoneEmpty && DiveInEmpty;

    public bool ReadingSectionEmpty => AlmostDoneEmpty && DiveInEmpty;

    public AttentionRow? PrimaryContinueRow => ContinueRows.Count > 0 ? ContinueRows[0] : null;

    public bool HasSpotlight => PrimaryContinueRow is not null || PrimaryRecommendation is not null;

    public bool SpotlightIsContinue => PrimaryContinueRow is not null;

    public string SpotlightHeading => PrimaryContinueRow is not null
        ? "CONTINUE READING"
        : string.IsNullOrWhiteSpace(RecommendationsSeedName) ? "RECOMMENDED FOR YOU" : $"BECAUSE YOU FINISHED {RecommendationsSeedName}".ToUpperInvariant();

    public string SpotlightTitle => PrimaryContinueRow?.Title ?? PrimaryRecommendation?.Card.Name ?? string.Empty;

    public string SpotlightSubtitle => PrimaryContinueRow?.Subtitle ?? PrimaryRecommendation?.Explanation ?? string.Empty;

    public string? SpotlightCoverKey => PrimaryContinueRow?.CoverKey ?? PrimaryRecommendation?.Card.CoverKey;

    public int SpotlightSeriesId => PrimaryContinueRow?.SeriesId ?? PrimaryRecommendation?.Card.SeriesId ?? 0;

    public double SpotlightProgress => PrimaryContinueRow is { } row ? _progressBySeriesId.GetValueOrDefault(row.SeriesId) : 0;

    private Dictionary<int, double> _progressBySeriesId = new();

    public string RecommendationsHeading => $"Because you finished {RecommendationsSeedName}".ToUpper(System.Globalization.CultureInfo.CurrentCulture);

    public string SpotlightActionLabel => PrimaryContinueRow is not null ? "Continue reading" : "View series";

    [RelayCommand]
    private void OpenSpotlight()
    {
        if (PrimaryContinueRow is { } row)
        {
            OpenContinue(row);
        }
        else if (PrimaryRecommendation is { } recommendation)
        {
            OpenSeries(recommendation.Card.SeriesId);
        }
    }

    public bool HeroRowEmpty => !Goals.HasGoals && ContinueEmpty && !HasRecommendations;

    public string GapLine => GapCount == 0
        ? "No near-complete runs with holes."
        : $"{GapCount} near-complete {(GapCount == 1 ? "run has" : "runs have")} a few issues missing.";

    private DropOffWatch? _dropOffCache;

    public ObservableCollection<AttentionRow> DropOffRows { get; } = new();

    public bool HasDropOff => DropOffRows.Count > 0;

    [ObservableProperty]
    private string _dropOffHeadline = string.Empty;

    private void PopulateDropOff(TodayLoad load)
    {
        DropOffRows.Clear();
        if (load.DropOff is { } watch)
        {
            foreach (var s in watch.AtRisk)
            {
                string subtitle = s.IssuesRead == 0 ? "On the first issue" : s.IssuesRead == 1 ? "1 issue read" : $"{s.IssuesRead} issues read";
                DropOffRows.Add(new AttentionRow(s.SeriesName, subtitle, s.NextIssueId, s.SeriesId, load.CoverKeys.GetValueOrDefault(s.SeriesId)));
            }

            DropOffHeadline = watch.Headline;
        }

        OnPropertyChanged(nameof(HasDropOff));
    }

    private sealed record TodayLoad(
        InsightsSnapshot Snapshot,
        DropOffWatch? DropOff,
        Dictionary<int, string?> CoverKeys,
        string? RecommendationsSeedName,
        IReadOnlyList<InsightsRecommendationCard> Recommendations,
        IReadOnlyList<ReadingDay> Days,
        HashSet<int> TrackedSeriesIds,
        Dictionary<int, double> Progress);

    private int _refreshGeneration;

    public void Refresh()
    {
        _refreshGeneration++;
        ApplyToday(BuildToday(_cache, _dropOffCache, _nowUtc()));
    }

    public async Task RefreshAsync()
    {
        int generation = ++_refreshGeneration;
        try
        {
            var cache = _cache;
            var dropOffCache = _dropOffCache;
            var now = _nowUtc();
            var load = await Task.Run(() => BuildToday(cache, dropOffCache, now)).ConfigureAwait(true);
            if (generation == _refreshGeneration)
            {
                ApplyToday(load);
            }
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Insights async load failed ({ex.GetType().Name}: {ex.Message}) - loading synchronously.");
            if (generation == _refreshGeneration)
            {
                Refresh();
            }
        }
    }

    private static TodayLoad BuildToday(InsightsSnapshot? cachedSnapshot, DropOffWatch? cachedDropOff, DateTime nowUtc)
    {
        using var context = PaperbunkrDb.CreateContext();
        var snapshot = cachedSnapshot;
        var dropOff = cachedDropOff;
        if (snapshot is null)
        {
            snapshot = InsightsResolver.Build(context, nowUtc);

            try
            {
                dropOff = DropOffResolver.Build(context, nowUtc);
            }
            catch (Exception ex)
            {
                dropOff = null;
                DiagnosticsService.LogMilestone($"Insights: drop-off watch failed ({ex.GetType().Name}: {ex.Message}).");
            }
        }

        Dictionary<int, string?> coverKeys;
        var seriesIds = snapshot.Continue.Select(s => s.SeriesId)
            .Concat(snapshot.AlmostDone.Select(s => s.SeriesId))
            .Concat(snapshot.DiveIn.Select(s => s.SeriesId))
            .Concat(snapshot.Gaps.Select(g => g.SeriesId))
            .Concat(dropOff?.AtRisk.Select(s => s.SeriesId) ?? Enumerable.Empty<int>())
            .Distinct()
            .ToList();
        var shownSeries = seriesIds.Count == 0
            ? new List<Series>()
            : context.Series
                .AsNoTracking()
                .Include(s => s.Issues)
                .Where(s => seriesIds.Contains(s.Id))
                .ToList();
        coverKeys = shownSeries.ToDictionary(s => s.Id, s => SeriesCardSample.FromSeries(s).CoverKey);
        var progress = shownSeries.ToDictionary(s => s.Id, s => s.Issues.Count == 0 ? 0 : s.Issues.Count(i => i.HasBeenRead()) / (double)s.Issues.Count);

        var cards = new List<InsightsRecommendationCard>();
        string? seedName = null;
        var seed = InsightsRecommendationResolver.GetSeedWithRecommendations(context);
        if (seed is not null)
        {
            var targetIds = seed.Recommendations.Select(r => r.TargetSeriesId).ToList();
            var targetSeriesById = context.Series
                .Include(s => s.Issues)
                .Where(s => targetIds.Contains(s.Id))
                .ToDictionary(s => s.Id);

            foreach (var recommendation in seed.Recommendations)
            {
                if (targetSeriesById.TryGetValue(recommendation.TargetSeriesId, out var target))
                {
                    cards.Add(new InsightsRecommendationCard(SeriesCardSample.FromSeries(target), recommendation.Explanation));
                }
            }

            seedName = cards.Count > 0 ? seed.SeedSeriesName : null;
        }

        var days = ReadingDaysResolver.Build(context, nowUtc);
        var gapSeriesIds = snapshot.Gaps.Select(g => g.SeriesId).ToList();
        var tracked = context.WatchedSeries.AsNoTracking()
            .Where(w => w.SeriesId != null && gapSeriesIds.Contains(w.SeriesId.Value))
            .Select(w => w.SeriesId!.Value)
            .ToHashSet();

        return new TodayLoad(snapshot, dropOff, coverKeys, seedName, cards, days, tracked, progress);
    }

    private void ApplyToday(TodayLoad load)
    {
        _cache = load.Snapshot;
        _dropOffCache = load.DropOff;

        PopulateDropOff(load);

        Snapshot = load.Snapshot;
        PopulateLists(load);
        Goals.Refresh();

        Recommendations.Clear();
        foreach (var card in load.Recommendations)
        {
            Recommendations.Add(card);
        }

        RecommendationsSeedName = load.RecommendationsSeedName;
        _progressBySeriesId = load.Progress;
        ApplyDays(load.Days);

        foreach (var name in new[]
        {
            nameof(HasRecommendations), nameof(PrimaryRecommendation), nameof(SecondaryRecommendations), nameof(HasSecondaryRecommendations),
            nameof(ContinueCount), nameof(AlmostDoneCount), nameof(DiveInCount), nameof(GapCount),
            nameof(ContinueEmpty), nameof(AlmostDoneEmpty), nameof(DiveInEmpty), nameof(GapEmpty),
            nameof(ReadingAllClear), nameof(ReadingSectionEmpty), nameof(GapLine), nameof(PrimaryContinueRow), nameof(HeroRowEmpty),
            nameof(HasSpotlight), nameof(SpotlightIsContinue), nameof(SpotlightHeading), nameof(SpotlightTitle), nameof(SpotlightSubtitle),
            nameof(SpotlightCoverKey), nameof(SpotlightActionLabel), nameof(SpotlightSeriesId), nameof(SpotlightProgress), nameof(RecommendationsHeading),
        })
        {
            OnPropertyChanged(name);
        }

        if (IsTrendsTabSelected)
        {
            Stats.Refresh();
        }

        if (IsHistoryTabSelected)
        {
            History.Refresh();
        }

        if (IsRecapTabSelected)
        {
            Recap.Refresh();
        }
    }

    private void PopulateLists(TodayLoad load)
    {
        var snap = load.Snapshot;
        var coverKeyBySeriesId = load.CoverKeys;

        ContinueRows.Clear();
        foreach (var s in snap.Continue)
        {
            ContinueRows.Add(new AttentionRow(s.SeriesName, s.Subtitle, s.ResumeIssueId, s.SeriesId, coverKeyBySeriesId.GetValueOrDefault(s.SeriesId)));
        }

        AlmostDoneRows.Clear();
        foreach (var s in snap.AlmostDone)
        {
            AlmostDoneRows.Add(new AttentionRow(s.SeriesName, s.Subtitle, null, s.SeriesId, coverKeyBySeriesId.GetValueOrDefault(s.SeriesId)));
        }

        DiveInRows.Clear();
        foreach (var s in snap.DiveIn)
        {
            DiveInRows.Add(new AttentionRow(s.SeriesName, s.Subtitle, null, s.SeriesId, coverKeyBySeriesId.GetValueOrDefault(s.SeriesId)));
        }

        GapRows.Clear();
        foreach (var g in snap.Gaps)
        {
            GapRows.Add(BuildGapRow(g, coverKeyBySeriesId.GetValueOrDefault(g.SeriesId), load.TrackedSeriesIds.Contains(g.SeriesId)));
        }
    }

    private static string FormatMissing(IReadOnlyList<int> missing)
    {
        var shown = missing.Take(6).Select(n => "#" + n);
        string s = string.Join(", ", shown);
        return missing.Count > 6 ? $"{s} +{missing.Count - 6}" : s;
    }

    [RelayCommand]
    private void OpenContinue(AttentionRow? row)
    {
        if (row?.ResumeIssueId is { } id)
        {
            _goReaderForIssue(id);
        }
        else if (row is not null)
        {
            _goDetailForSeries(row.SeriesId);
        }
    }

    [RelayCommand]
    private void OpenSeries(int seriesId) => _goDetailForSeries(seriesId);
}

public sealed record AttentionRow(string Title, string Subtitle, int? ResumeIssueId, int SeriesId, string? CoverKey)
{
    public string ShortSubtitle
    {
        get
        {
            int cut = Subtitle.IndexOf(" · ", StringComparison.Ordinal);
            return cut > 0 ? Subtitle[..cut] : Subtitle;
        }
    }
}

public sealed partial class GapRow : ObservableObject
{
    public GapRow(string title, string missing, int seriesId, string? coverKey)
    {
        Title = title;
        Missing = missing;
        SeriesId = seriesId;
        CoverKey = coverKey;
    }

    public string Title { get; }

    public string Missing { get; }

    public int SeriesId { get; }

    public string? CoverKey { get; }

    public IReadOnlyList<int> MissingNumbers { get; init; } = Array.Empty<int>();

    public IReadOnlyList<GapSlot> Slots { get; init; } = Array.Empty<GapSlot>();

    public bool IsTracked { get; init; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActionLabel))]
    [NotifyPropertyChangedFor(nameof(CanAct))]
    private bool _isRequested;

    public string ActionLabel => IsRequested ? "Wanted" : IsTracked ? $"Want {MissingNumbers.Count}" : "Track…";

    public string ActionTip => IsTracked
        ? $"Add the missing issues of {Title} to Wanted"
        : $"Open {Title} and match it with a provider under Missing issues";

    public bool CanAct => !IsRequested;
}

public sealed record InsightsRecommendationCard(SeriesCardSample Card, string Explanation);
