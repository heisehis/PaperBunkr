using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public sealed record CommunityDisagreementRow(int SeriesId, string Name, string Text);

public partial class StatsScreenViewModel
{
    public const int MinCommunityComparable = 3;

    private readonly LazySlot _communitySlot = new();

    [ObservableProperty]
    private CommunityComparison _community = CommunityComparison.Empty;

    public event Action<CommunityComparison>? CommunityChanged;

    public bool HasCommunityChart => Community.ComparableSeries >= MinCommunityComparable;

    public bool CommunityIsEmpty => !HasCommunityChart;

    public IReadOnlyList<CommunityDisagreementRow> CommunityHigherRows => Community.HigherThanCommunity.Select(ToDisagreementRow).ToList();

    public IReadOnlyList<CommunityDisagreementRow> CommunityLowerRows => Community.LowerThanCommunity.Select(ToDisagreementRow).ToList();

    public string CommunityCoverageText => Community.RatedSeries == 0
        ? "Rate a few series and they appear here."
        : $"{Community.ComparableSeries:N0} of {Community.RatedSeries:N0} rated series have community data. "
          + "Manga uses AniList, MangaBaka and MangaDex scores; comics use Metron's issue ratings (ComicVine reports none).";

    public string CommunityEmptyText => Community.RatedSeries == 0
        ? "You haven't rated any series yet."
        : $"Only {Community.ComparableSeries:N0} of your {Community.RatedSeries:N0} rated series have community data, and the chart needs {MinCommunityComparable}. "
          + "Use Fetch community ratings to look up the rest.";

    partial void OnCommunityChanged(CommunityComparison value)
    {
        foreach (var name in new[]
        {
            nameof(HasCommunityChart), nameof(CommunityIsEmpty), nameof(CommunityHigherRows), nameof(CommunityLowerRows),
            nameof(CommunityCoverageText), nameof(CommunityEmptyText),
        })
        {
            OnPropertyChanged(name);
        }

        CommunityChanged?.Invoke(value);
    }

    private static CommunityDisagreementRow ToDisagreementRow(CommunityComparisonRow row) =>
        new(row.SeriesId, row.SeriesName,
            string.Create(CultureInfo.InvariantCulture, $"You {row.User:0} · Community {row.Community:0} ({row.Delta:+0;-0})"));

    [RelayCommand]
    private void OpenCommunitySeries(CommunityDisagreementRow? row)
    {
        if (row is not null)
        {
            GoDetailForSeries?.Invoke(row.SeriesId);
        }
    }

    private void LoadCommunity() =>
        _ = LoadSlotAsync(
            _communitySlot,
            () =>
            {
                using var c = PaperbunkrDb.CreateContext();
                return (Comparison: CommunityComparisonResolver.Build(c), Fetchable: CommunityRatingBackfillService.Candidates(c).Count);
            },
            v =>
            {
                CommunityFetchCandidates = v.Fetchable;
                Community = v.Comparison;
            });

    public IActivityService? Activity { get; set; }

    public Func<Paperbunkr.Data.Entities.ExternalMetadataProvider, IMetadataProvider?> CommunityProviderFor { get; set; } = MetadataProviderCatalog.For;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanFetchCommunity), nameof(FetchCommunityLabel))]
    [NotifyCanExecuteChangedFor(nameof(FetchCommunityRatingsCommand))]
    private int _communityFetchCandidates;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanFetchCommunity), nameof(FetchCommunityLabel))]
    [NotifyCanExecuteChangedFor(nameof(FetchCommunityRatingsCommand))]
    private bool _isFetchingCommunity;

    public bool CanFetchCommunity => !IsFetchingCommunity && CommunityFetchCandidates > 0;

    public string FetchCommunityLabel => IsFetchingCommunity
        ? "Fetching…"
        : CommunityFetchCandidates > 0 ? $"Fetch community ratings ({CommunityFetchCandidates:N0})" : "Community ratings are up to date";

    private CancellationTokenSource? _communityFetch;

    [RelayCommand(CanExecute = nameof(CanFetchCommunity))]
    private async Task FetchCommunityRatingsAsync()
    {
        if (IsFetchingCommunity)
        {
            return;
        }

        IsFetchingCommunity = true;
        _communityFetch = new CancellationTokenSource();
        var job = Activity?.StartJob(Paperbunkr.Data.Entities.ActivityJobKind.SyncMetadata, "Fetching community ratings");
        try
        {
            using var linked = job is null
                ? CancellationTokenSource.CreateLinkedTokenSource(_communityFetch.Token)
                : CancellationTokenSource.CreateLinkedTokenSource(_communityFetch.Token, job.CancellationToken);
            var progress = new InlineProgress(p => job?.Report(p.Done, p.Total));
            var result = await CommunityRatingBackfillService.RunAsync(PaperbunkrDb.CreateContext, CommunityProviderFor, progress, linked.Token);
            job?.Succeed(
                result.StoppedEarly
                    ? $"Stopped after {result.Stored:N0} of {result.Total:N0}: a provider stopped answering. Fetch again later to continue."
                    : $"Fetched {result.Stored:N0} community rating{(result.Stored == 1 ? string.Empty : "s")}"
                      + (result.NoScore > 0 ? $"; {result.NoScore:N0} had no score yet." : "."),
                itemsProcessed: result.Stored);
        }
        catch (OperationCanceledException)
        {
            job?.Succeed("Cancelled.");
        }
        catch (Exception ex)
        {
            job?.Fail("Couldn't fetch community ratings.", ex: ex);
        }
        finally
        {
            job?.Dispose();
            _communityFetch.Dispose();
            _communityFetch = null;
            IsFetchingCommunity = false;
        }

        InvalidateCommunity();
    }

    private sealed class InlineProgress : IProgress<(int Done, int Total)>
    {
        private readonly Action<(int Done, int Total)> _report;

        public InlineProgress(Action<(int Done, int Total)> report) => _report = report;

        public void Report((int Done, int Total) value) => _report(value);
    }

    public void InvalidateCommunity()
    {
        _communitySlot.Loaded = false;
        _communitySlot.Generation++;
        if (IsTopListsGroupSelected)
        {
            LoadCommunity();
        }
    }
}
