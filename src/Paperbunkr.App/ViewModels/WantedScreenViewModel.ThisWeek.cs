using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data;
using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public sealed class OrderRowViewModel
{
    public required int ReleaseId { get; init; }
    public required string Title { get; init; }
    public string? Publisher { get; init; }
    public required string OrderByText { get; init; }
    public RemoteCoverSource Cover { get; init; } = new(null);
    public bool IsToday { get; init; }
}

public sealed class ArrivedRowViewModel
{
    public required int WantedIssueId { get; init; }
    public int? IssueId { get; init; }
    public required string Title { get; init; }
    public required string ArrivedText { get; init; }
    public RemoteCoverSource Cover { get; init; } = new(null);
    public bool CanRead => IssueId is not null;
}

public sealed partial class WantedScreenViewModel
{
    public const int ShelfSize = 12;

    private const string PullSheetEmpty = "Nothing from your pull list needs ordering in the next 7 days.";

    public ObservableCollection<ReleaseRowViewModel> ThisWeekPull { get; } = new();
    public ObservableCollection<ReleaseRowViewModel> ThisWeekNumberOnes { get; } = new();
    public ObservableCollection<OrderRowViewModel> ThisWeekOrderBy { get; } = new();
    public ObservableCollection<ArrivedRowViewModel> ThisWeekArrived { get; } = new();

    [ObservableProperty] private string _thisWeekPullHeading = "From your pull list";
    [ObservableProperty] private string _thisWeekPullMeta = string.Empty;
    [ObservableProperty] private string _thisWeekNumberOnesMeta = string.Empty;
    [ObservableProperty] private bool _followsNothing;
    [ObservableProperty] private bool _hasThisWeekPull;
    [ObservableProperty] private bool _hasThisWeekNumberOnes;
    [ObservableProperty] private bool _hasThisWeekOrderBy;
    [ObservableProperty] private bool _hasThisWeekArrived;
    [ObservableProperty] private string _thisWeekArrivedMeta = string.Empty;

    public bool ShowNoPullThisWeek => ShowThisWeekContent && !FollowsNothing && !HasThisWeekPull;
    public bool ShowFollowSomething => ShowThisWeekContent && FollowsNothing && !HasThisWeekPull;

    private IReadOnlyList<DigestRelease> _orderBy = Array.Empty<DigestRelease>();
    private LibraryMatcher? _library;
    private HashSet<int> _ownedReleaseIds = new();
    private string _thisWeekSignature = string.Empty;

    private void LoadThisWeek(PaperbunkrDbContext context, DateTime today)
    {
        var digest = WeeklyDigest.Build(context, today, _utcNow());
        _library = new LibraryMatcher(context);
        var ownedReleases = digest.PullList.Concat(digest.NewNumberOnes)
            .Where(d => _library.OwnsRelease(d.Release, d.Series?.YearBegan, null))
            .Select(d => d.Release.Id).ToHashSet();
        _ownedReleaseIds = ownedReleases;
        FollowsNothing = !context.WatchedSeries.Any(w => w.WatchFutureReleases);

        var wednesday = digest.WeekStart.AddDays(2);
        ThisWeekPullHeading = $"From your pull list · {wednesday.ToString("ddd MMM d", CultureInfo.CurrentCulture)}";
        var meta = new List<string> { digest.PullList.Count == 1 ? "1 issue" : $"{digest.PullList.Count} issues" };
        if (digest.Cost is { } cost)
        {
            meta.Add(WeeklyDigest.FormatCost(cost));
        }

        ThisWeekPullMeta = digest.PullList.Count == 0 ? string.Empty : string.Join(" · ", meta);
        ThisWeekNumberOnesMeta = digest.NewNumberOnes.Count == 1 ? "1 new series" : $"{digest.NewNumberOnes.Count} new series";
        ThisWeekArrivedMeta = digest.Arrived.Count == 1 ? "1 issue" : $"{digest.Arrived.Count} issues";
        _orderBy = digest.OrderBy;
        BuildStage(context, digest, today);

        string signature = string.Join("|",
            string.Join(",", digest.PullList.Select(d => $"{d.Release.Id}:{d.IsRequested}:{d.IsFollowed}")),
            string.Join(",", digest.NewNumberOnes.Select(d => $"{d.Release.Id}:{d.IsRequested}:{d.IsFollowed}")),
            string.Join(",", digest.OrderBy.Select(d => d.Release.Id)),
            string.Join(",", digest.Arrived.Select(w => w.Id)),
            string.Join(",", _metronPullSeries.OrderBy(i => i)),
            string.Join(",", _ownedReleaseIds.OrderBy(i => i)));
        if (signature != _thisWeekSignature)
        {
            _thisWeekSignature = signature;
            Fill(ThisWeekPull, digest.PullList.Take(ShelfSize).Select(ToReleaseRow));
            Fill(ThisWeekNumberOnes, digest.NewNumberOnes.Take(ShelfSize).Select(ToReleaseRow));
            var culture = CultureInfo.CurrentCulture;
            Fill(ThisWeekOrderBy, digest.OrderBy.Select(d => new OrderRowViewModel
            {
                ReleaseId = d.Release.Id,
                Title = $"{d.Release.SeriesName} #{d.Release.IssueNumber}",
                Publisher = d.Series?.Publisher,
                OrderByText = d.Release.FocDate is DateTime foc ? (foc.Date == today.Date ? "Order today" : $"Order by {foc.ToString("ddd MMM d", culture)}") : string.Empty,
                Cover = new RemoteCoverSource(d.Release.CoverImageUrl),
                IsToday = d.Release.FocDate is DateTime due && due.Date == today.Date,
            }));
            Fill(ThisWeekArrived, digest.Arrived.Select(w => new ArrivedRowViewModel
            {
                WantedIssueId = w.Id,
                IssueId = w.IssueId,
                Title = $"{w.WatchedSeries?.Name} #{w.IssueNumber}",
                ArrivedText = w.ImportedAt is DateTime at ? $"Added to your library {at.ToLocalTime().ToString("ddd MMM d", culture)}" : "In your library",
                Cover = new RemoteCoverSource(w.CoverImageUrl ?? w.WatchedSeries?.CoverImageUrl),
            }));
        }

        HasThisWeekPull = ThisWeekPull.Count > 0;
        HasThisWeekNumberOnes = ThisWeekNumberOnes.Count > 0;
        HasThisWeekOrderBy = ThisWeekOrderBy.Count > 0;
        HasThisWeekArrived = ThisWeekArrived.Count > 0;
        OnPropertyChanged(nameof(ShowNoPullThisWeek));
        OnPropertyChanged(nameof(ShowFollowSomething));
    }

    partial void OnHasReleaseSourceChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowNoPullThisWeek));
        OnPropertyChanged(nameof(ShowFollowSomething));
    }

    private ReleaseRowViewModel ToReleaseRow(DigestRelease d) => new()
    {
        ReleaseId = d.Release.Id,
        SeriesId = d.Release.SeriesId,
        Title = $"{d.Release.SeriesName} #{d.Release.IssueNumber}",
        Subtitle = d.Series?.Publisher,
        Cover = new RemoteCoverSource(d.Release.CoverImageUrl),
        IsFollowed = d.IsFollowed,
        IsTaken = d.IsRequested || _ownedReleaseIds.Contains(d.Release.Id),
        IsOwned = _ownedReleaseIds.Contains(d.Release.Id),
        IsHidden = d.Release.IsHidden,
        FocDate = d.Release.FocDate,
        IsNewNumberOne = NewIssueRules.IsNewNumberOne(d.Release.IssueNumber, d.Series?.SeriesType),
        IsOnMetronPullList = OnMetronPullList(d.Release) || (d.Twin is not null && OnMetronPullList(d.Twin)),
        ProviderBadge = d.Badge,
    };

    [RelayCommand]
    private async Task SeeAllPullAsync()
    {
        ReleasesFollowedOnly = true;
        ReleaseChip = ReleaseChipAll;
        ActiveTab = WantedTab.Releases;
        await ThisWeekAsync();
    }

    [RelayCommand]
    private async Task SeeAllNumberOnesAsync()
    {
        ReleasesFollowedOnly = false;
        ReleaseChip = ReleaseChipNewSeries;
        ActiveTab = WantedTab.Releases;
        await ThisWeekAsync();
    }

    [RelayCommand]
    private async Task CopyPullSheetAsync()
    {
        string text = PullSheetFormatter.Format(_orderBy, _today());
        await _copyToClipboard(text);
        Notify(_orderBy.Count == 0 ? PullSheetEmpty : _orderBy.Count == 1 ? "Copied the pull sheet (1 issue)." : $"Copied the pull sheet ({_orderBy.Count} issues).", isError: false);
    }

    [RelayCommand]
    private void ReadArrivedRow(ArrivedRowViewModel row)
    {
        if (row.IssueId is int id)
        {
            _openIssue(id);
        }
    }
}
