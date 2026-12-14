using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Daemon.Events;
using Paperbunkr.Data;
using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public sealed partial class WantedScreenViewModel
{
    private const int DownloadStripSize = 4;

    public const string AffinitySortName = "Most likely to read";

    public static IReadOnlyList<string> QueueSortNames { get; } = new[] { "Attention", "A–Z", "Recently added", AffinitySortName };

    private readonly Dictionary<int, QueueIssueViewModel> _issueById = new();
    private readonly Dictionary<int, QueueGroupViewModel> _groupById = new();

    private readonly Dictionary<int, bool> _groupExpansion = new();

    private readonly Dictionary<int, bool> _issueExpansion = new();

    public ObservableCollection<QueueItemViewModel> QueueItems { get; } = new();

    public ObservableCollection<QueueIssueViewModel> DownloadStrip { get; } = new();

    public ObservableCollection<ScrapeReviewRowViewModel> ScrapeReviewRows { get; } = new();

    public IReadOnlyList<QueueChipViewModel> QueueChips { get; } = new[]
    {
        new QueueChipViewModel(QueueFilter.All, "All"),
        new QueueChipViewModel(QueueFilter.Wanted, "Wanted"),
        new QueueChipViewModel(QueueFilter.Upcoming, "Upcoming"),
        new QueueChipViewModel(QueueFilter.HasCandidates, "Has candidates"),
        new QueueChipViewModel(QueueFilter.Downloading, "Downloading"),
        new QueueChipViewModel(QueueFilter.Failed, "Failed"),
        new QueueChipViewModel(QueueFilter.Arrived, "In your library"),
        new QueueChipViewModel(QueueFilter.Ignored, "Ignored"),
        new QueueChipViewModel(QueueFilter.NeedsDetails, "Needs details"),
    };

    private static bool IsDownloadFilter(QueueFilter filter) => filter is QueueFilter.HasCandidates or QueueFilter.Downloading or QueueFilter.Failed or QueueFilter.NeedsDetails;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsNeedsDetailsFilter))]
    private QueueFilter _queueFilter = QueueFilter.All;

    [ObservableProperty] private string _queueSortText = QueueSortNames[0];

    [ObservableProperty] private int _queueCount;

    [ObservableProperty] private string _downloadStripHeading = string.Empty;
    [ObservableProperty] private string _downloadStripMoreText = string.Empty;

    public bool IsNeedsDetailsFilter => QueueFilter == QueueFilter.NeedsDetails;
    public bool HasDownloadStrip => DownloadStrip.Count > 0;
    public bool HasDownloadStripMore => !string.IsNullOrEmpty(DownloadStripMoreText);
    public bool HasScrapeReview => ScrapeReviewRows.Count > 0;

    public string ScrapeReviewHeading => ScrapeReviewRows.Count == 1 ? "1 issue is missing its details" : $"{ScrapeReviewRows.Count} issues are missing their details";

    public bool HasNoQueue => QueueCount == 0 && ScrapeReviewRows.Count == 0;

    public bool HasNoQueueMatches => !HasNoQueue && QueueItems.Count == 0;

    partial void OnQueueFilterChanged(QueueFilter value)
    {
        foreach (var chip in QueueChips)
        {
            chip.IsActive = chip.Filter == value;
        }

        RebuildQueue();
    }

    partial void OnQueueSortTextChanged(string value) => RebuildQueue();

    private QueueSort CurrentSort => QueueSortText switch
    {
        "A–Z" => QueueSort.Alphabetical,
        "Recently added" => QueueSort.RecentlyAdded,
        AffinitySortName => QueueSort.Affinity,
        _ => QueueSort.Attention,
    };

    [RelayCommand]
    private void SetQueueFilter(QueueChipViewModel chip) => QueueFilter = chip.Filter;

    [RelayCommand]
    private void ToggleGroup(QueueGroupViewModel group)
    {
        _groupExpansion[group.WatchedSeriesId] = !group.IsExpanded;
        RebuildQueue();
    }

    [RelayCommand]
    private void ToggleCandidates(QueueIssueViewModel issue)
    {
        _issueExpansion[issue.Id] = !issue.IsExpanded;
        RebuildQueue();
    }

    public void ApplyDownloadProgress(DownloadProgressEvent progress)
    {
        if (_issueById.TryGetValue(progress.WantedIssueId, out var issue) && issue.IsDownloading)
        {
            issue.ApplyLiveProgress(progress.Progress * 100, progress.BytesPerSecond, progress.Eta);
        }
    }

    private void LoadQueue(PaperbunkrDbContext context, DateTime today)
    {
        var candidates = context.ReleaseCandidates.AsNoTracking().OrderByDescending(c => c.Score).ToList()
            .GroupBy(c => c.WantedIssueId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<CandidateRowViewModel>)g.Select(ToCandidateRow).ToList());

        var wanted = new List<WantedIssue>();
        var stages = new Dictionary<int, QueueStage>();
        void Take(IEnumerable<WantedIssue> issues, Func<WantedIssue, QueueStage> stage)
        {
            foreach (var issue in issues)
            {
                wanted.Add(issue);
                stages[issue.Id] = stage(issue);
            }
        }

        Take(WantedService.Due(context, today).Include(w => w.WatchedSeries).ToList(), _ => QueueStage.Wanted);
        Take(WantedService.Upcoming(context, today).Include(w => w.WatchedSeries).ToList(), _ => QueueStage.Upcoming);
        Take(context.WantedIssues.Include(w => w.WatchedSeries)
                .Where(w => w.Status == WantedIssueStatus.Snatched || w.Status == WantedIssueStatus.Downloading || w.Status == WantedIssueStatus.Failed)
                .ToList(),
            w => w.Status == WantedIssueStatus.Failed ? QueueStage.Failed : QueueStage.Downloading);
        var arrivedSince = _utcNow().AddDays(-WeeklyDigest.ArrivedDays);
        Take(context.WantedIssues.Include(w => w.WatchedSeries).Include(w => w.Issue)
                .Where(w => w.Status == WantedIssueStatus.Imported && w.ImportedAt != null && w.ImportedAt >= arrivedSince)
                .ToList()
                .Where(w => w.Issue is null || w.Issue.OpenedTime is null),
            _ => QueueStage.Arrived);
        Take(context.WantedIssues.Include(w => w.WatchedSeries).Where(w => w.Status == WantedIssueStatus.Ignored).ToList(), _ => QueueStage.Ignored);

        var seen = new HashSet<int>();
        var series = new Dictionary<int, WatchedSeries>();
        foreach (var w in wanted)
        {
            var fresh = ToIssue(w, stages[w.Id], candidates.TryGetValue(w.Id, out var list) ? list : Array.Empty<CandidateRowViewModel>());
            seen.Add(w.Id);
            series.TryAdd(w.WatchedSeriesId, w.WatchedSeries!);
            if (_issueById.TryGetValue(w.Id, out var existing))
            {
                existing.Apply(fresh);
            }
            else
            {
                _issueById[w.Id] = fresh;
            }
        }

        foreach (var gone in _issueById.Keys.Where(id => !seen.Contains(id)).ToList())
        {
            _issueById.Remove(gone);
            _issueExpansion.Remove(gone);
        }

        var byGroup = _issueById.Values.GroupBy(i => i.WatchedSeriesId).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var gone in _groupById.Keys.Where(id => !byGroup.ContainsKey(id)).ToList())
        {
            _groupById.Remove(gone);
            _groupExpansion.Remove(gone);
        }

        var affinities = WantedAffinityScorer.Score(context, series.Values, DateTime.UtcNow);

        var cachedCovers = PullListService.CachedCovers(context, series.Values.Where(w => w.Provider == ComicProvider.Metron).Select(w => w.ExternalVolumeId));

        foreach (var (seriesId, issues) in byGroup)
        {
            if (!_groupById.TryGetValue(seriesId, out var group))
            {
                group = new QueueGroupViewModel { WatchedSeriesId = seriesId };
                _groupById[seriesId] = group;
            }

            var watched = series[seriesId];
            group.Apply(
                watched.Name,
                string.Join(" · ", new[] { watched.Publisher, watched.StartYear?.ToString(CultureInfo.InvariantCulture) }.Where(s => !string.IsNullOrEmpty(s))),
                watched.CoverImageUrl
                    ?? issues.OrderBy(i => QueueIssueViewModel.SortKey(i.IssueNumber)).Select(i => i.CoverUrl).FirstOrDefault(u => !string.IsNullOrEmpty(u))
                    ?? (cachedCovers.TryGetValue(watched.ExternalVolumeId, out var cached) ? cached : null),
                watched.Provider == ComicProvider.Metron);
            group.Issues = issues;
            if (affinities.TryGetValue(seriesId, out var affinity))
            {
                group.Affinity = affinity.Score;
                group.AffinityWhy = affinity.Why;
            }

            group.Summary = SummaryFor(issues);
            group.NeedsAttention = issues.Any(i => i.Stage is QueueStage.Failed or QueueStage.Downloading || i.HasCandidateChip);
        }

        LoadScrapeReview(context);
        RebuildQueue();
    }

    private void LoadScrapeReview(PaperbunkrDbContext context)
    {
        var known = ScrapeReviewRows.ToDictionary(r => r.Id);
        var rows = context.WantedIssues.Include(w => w.WatchedSeries)
            .Where(w => w.ScrapeStatus == ScrapeStatus.Failed)
            .OrderBy(w => w.ScrapeLastAttemptAt)
            .ToList()
            .Select(w =>
            {
                var row = new ScrapeReviewRowViewModel
                {
                    Id = w.Id,
                    Title = $"{w.WatchedSeries?.Name} #{w.IssueNumber}",
                    Reason = w.ScrapeError ?? "Couldn't add details.",
                    NeedsYourAction = w.ScrapeFailureIsTerminal,
                    Cover = CoverFor(w),
                };

                return known.TryGetValue(row.Id, out var same) && same.Reason == row.Reason && same.NeedsYourAction == row.NeedsYourAction ? same : row;
            })
            .ToList();
        SyncList(ScrapeReviewRows, rows);
    }

    private void RebuildQueue()
    {
        var issues = _issueById.Values.ToList();
        QueueCount = issues.Count(i => i.Stage != QueueStage.Ignored);

        foreach (var chip in QueueChips)
        {
            chip.IsAllowed = HasDownloadService || !IsDownloadFilter(chip.Filter) || chip.Filter == QueueFilter.NeedsDetails && ScrapeReviewRows.Count > 0;
            chip.Count = chip.Filter switch
            {
                QueueFilter.All => issues.Count(i => Matches(QueueFilter.All, i)),
                QueueFilter.NeedsDetails => ScrapeReviewRows.Count,
                var filter => issues.Count(i => Matches(filter, i)),
            };
            chip.IsActive = chip.Filter == QueueFilter;
        }

        var active = issues.Where(i => i.IsDownloading).OrderBy(i => i.SeriesName, StringComparer.OrdinalIgnoreCase).ThenBy(i => QueueIssueViewModel.SortKey(i.IssueNumber)).ToList();
        SyncList(DownloadStrip, active.Take(DownloadStripSize).ToList());
        DownloadStripHeading = active.Count == 1 ? "Downloading 1 issue" : $"Downloading {active.Count} issues";
        DownloadStripMoreText = active.Count > DownloadStripSize ? $"and {active.Count - DownloadStripSize} more" : string.Empty;

        var desired = new List<QueueItemViewModel>();
        if (QueueFilter == QueueFilter.NeedsDetails)
        {
            desired.AddRange(ScrapeReviewRows);
        }
        else
        {
            foreach (var group in OrderedGroups())
            {
                var listed = group.Issues.Where(i => Matches(QueueFilter, i) && MatchesFind(group.Name + " " + i.IssueLabel))
                    .OrderBy(i => QueueIssueViewModel.SortKey(i.IssueNumber)).ThenBy(i => i.Id).ToList();
                group.CanBulk = listed.Any(i => i.CanEdit);
                if (listed.Count == 0)
                {
                    continue;
                }

                group.IsExpanded = _groupExpansion.TryGetValue(group.WatchedSeriesId, out bool chosen) ? chosen : group.NeedsAttention || QueueFilter != QueueFilter.All;
                desired.Add(group);
                if (!group.IsExpanded)
                {
                    continue;
                }

                foreach (var issue in listed)
                {
                    issue.IsExpanded = _issueExpansion.TryGetValue(issue.Id, out bool open) && open && issue.Candidates.Count > 0;
                    desired.Add(issue);
                    if (issue.IsExpanded)
                    {
                        desired.AddRange(issue.Candidates);
                    }
                }
            }
        }

        SyncList(QueueItems, desired);

        OnPropertyChanged(nameof(HasDownloadStrip));
        OnPropertyChanged(nameof(HasDownloadStripMore));
        OnPropertyChanged(nameof(HasScrapeReview));
        OnPropertyChanged(nameof(ScrapeReviewHeading));
        OnPropertyChanged(nameof(HasNoQueue));
        OnPropertyChanged(nameof(ShowQueueEmpty));
        OnPropertyChanged(nameof(HasNoQueueMatches));
    }

    private IEnumerable<QueueGroupViewModel> OrderedGroups()
    {
        var groups = _groupById.Values;
        return CurrentSort switch
        {
            QueueSort.Alphabetical => groups.OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase),
            QueueSort.RecentlyAdded => groups.OrderByDescending(g => g.NewestCreatedAt).ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase),
            QueueSort.Affinity => groups.OrderByDescending(g => g.Affinity).ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase),
            _ => groups.OrderBy(AttentionRank).ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase),
        };
    }

    private static int AttentionRank(QueueGroupViewModel group) =>
        group.Issues.Any(i => i.IsFailed) ? 0
        : group.Issues.Any(i => i.HasCandidateChip) ? 1
        : group.Issues.Any(i => i.IsDownloading) ? 2
        : 3;

    private static bool Matches(QueueFilter filter, QueueIssueViewModel issue) => filter switch
    {
        QueueFilter.Wanted => issue.Stage == QueueStage.Wanted,
        QueueFilter.Upcoming => issue.Stage == QueueStage.Upcoming,
        QueueFilter.HasCandidates => issue.HasCandidateChip,
        QueueFilter.Downloading => issue.Stage == QueueStage.Downloading,
        QueueFilter.Failed => issue.Stage == QueueStage.Failed,
        QueueFilter.Arrived => issue.Stage == QueueStage.Arrived,
        QueueFilter.Ignored => issue.Stage == QueueStage.Ignored,
        QueueFilter.NeedsDetails => false,
        _ => issue.Stage != QueueStage.Ignored,
    };

    private static string SummaryFor(IReadOnlyCollection<QueueIssueViewModel> issues)
    {
        var parts = new List<string>();
        void Add(int count, string label)
        {
            if (count > 0)
            {
                parts.Add($"{count} {label}");
            }
        }

        Add(issues.Count(i => i.Stage == QueueStage.Wanted), "wanted");
        Add(issues.Count(i => i.HasCandidateChip), "with candidates");
        Add(issues.Count(i => i.Stage == QueueStage.Downloading), "downloading");
        Add(issues.Count(i => i.Stage == QueueStage.Failed), "failed");
        Add(issues.Count(i => i.Stage == QueueStage.Upcoming), "upcoming");
        Add(issues.Count(i => i.Stage == QueueStage.Arrived), "in your library");
        Add(issues.Count(i => i.Stage == QueueStage.Ignored), "ignored");
        return string.Join(" · ", parts);
    }

    [RelayCommand]
    private void ReadArrived(QueueIssueViewModel issue)
    {
        if (issue.LibraryIssueId is int id)
        {
            _openIssue(id);
        }
    }

    [RelayCommand]
    private void WantAgain(QueueIssueViewModel issue) => _post(() =>
    {
        using (var context = _createContext())
        {
            var wanted = context.WantedIssues.FirstOrDefault(w => w.Id == issue.Id);
            if (wanted is not null && wanted.Status == WantedIssueStatus.Ignored)
            {
                wanted.Status = WantedIssueStatus.Wanted;
                context.SaveChanges();
            }
        }

        Refresh();
    });

    [RelayCommand]
    private void Ignore(QueueIssueViewModel issue) => _post(() =>
    {
        using var context = _createContext();
        var wanted = context.WantedIssues.FirstOrDefault(w => w.Id == issue.Id);
        if (wanted is not null)
        {
            wanted.Status = WantedIssueStatus.Ignored;
            context.SaveChanges();
        }

        Refresh();
    });

    [RelayCommand]
    private void Remove(QueueIssueViewModel issue) => _post(() =>
    {
        using var context = _createContext();
        var wanted = context.WantedIssues.FirstOrDefault(w => w.Id == issue.Id);
        if (wanted is not null)
        {
            context.WantedIssues.Remove(wanted);
            context.SaveChanges();
        }

        Refresh();
    });

    [RelayCommand]
    private Task IgnoreGroupAsync(QueueGroupViewModel group) => BulkAsync(group, ignore: true);

    [RelayCommand]
    private Task RemoveGroupAsync(QueueGroupViewModel group) => BulkAsync(group, ignore: false);

    private async Task BulkAsync(QueueGroupViewModel group, bool ignore)
    {
        var ids = group.Issues.Where(i => i.CanEdit && Matches(QueueFilter, i)).Select(i => i.Id).ToList();
        if (ids.Count == 0)
        {
            return;
        }

        string noun = ids.Count == 1 ? "1 issue" : $"{ids.Count} issues";
        bool proceed = await _confirm(
            ignore ? $"Mark {noun} of {group.Name} as already in your library? Paperbunkr will stop looking for them." : $"Stop wanting {noun} of {group.Name}? They go back to the series' missing list.",
            ignore ? "I have all" : "Remove all");
        if (!proceed)
        {
            return;
        }

        _post(() =>
        {
            using (var context = _createContext())
            {
                var wanted = context.WantedIssues.Where(w => ids.Contains(w.Id)).ToList();
                if (ignore)
                {
                    foreach (var w in wanted)
                    {
                        w.Status = WantedIssueStatus.Ignored;
                    }
                }
                else
                {
                    context.WantedIssues.RemoveRange(wanted);
                }

                context.SaveChanges();
            }

            Refresh();
            Notify(ignore ? $"Marked {noun} of {group.Name} as already yours." : $"Stopped wanting {noun} of {group.Name}.", isError: false);
        });
    }

    [RelayCommand]
    private async Task GrabAsync(CandidateRowViewModel candidate, CancellationToken cancellationToken)
    {
        var result = await _grab.GrabAsync(candidate.Id, automatic: false, cancellationToken);
        Notify(result.Message, isError: !result.Success);
        Refresh();
    }

    [RelayCommand]
    private void RejectCandidate(CandidateRowViewModel candidate) => _post(() =>
    {
        _grab.Reject(candidate.Id);
        Refresh();
    });

    [RelayCommand]
    private void RetryDownload(QueueIssueViewModel issue) => _post(() =>
    {
        _grab.Retry(issue.Id);
        Refresh();
    });

    [RelayCommand]
    private async Task CancelDownloadAsync(QueueIssueViewModel issue, CancellationToken cancellationToken)
    {
        var result = await _grab.CancelAsync(issue.Id, deleteFiles: true, cancellationToken);
        Notify(result.Message, isError: !result.Success);
        Refresh();
    }

    [RelayCommand]
    private async Task CopyLinkAsync(CandidateRowViewModel candidate)
    {
        await _copyToClipboard(candidate.DownloadUrl);
        Notify("Link copied. Paste it into your download client.", isError: false);
    }

    [RelayCommand]
    private void RetryScrape(ScrapeReviewRowViewModel row) => _post(() =>
    {
        using (var context = _createContext())
        {
            Paperbunkr.Daemon.Services.ScrapeSweeper.Requeue(context, row.Id);
        }

        Refresh();
    });

    [RelayCommand]
    private void DismissScrape(ScrapeReviewRowViewModel row) => _post(() =>
    {
        using (var context = _createContext())
        {
            Paperbunkr.Daemon.Services.ScrapeSweeper.Dismiss(context, row.Id);
        }

        Refresh();
    });

    [RelayCommand]
    private void RetryAllScrapes() => _post(() =>
    {
        int count;
        using (var context = _createContext())
        {
            var ids = context.WantedIssues.Where(w => w.ScrapeStatus == ScrapeStatus.Failed).Select(w => w.Id).ToList();
            count = ids.Count(id => Paperbunkr.Daemon.Services.ScrapeSweeper.Requeue(context, id));
        }

        Notify(count == 0 ? string.Empty : $"Trying again for {count} issue{(count == 1 ? string.Empty : "s")}.", isError: false);
        Refresh();
    });

    [RelayCommand]
    private void DismissAllScrapes() => _post(() =>
    {
        using (var context = _createContext())
        {
            foreach (var id in context.WantedIssues.Where(w => w.ScrapeStatus == ScrapeStatus.Failed).Select(w => w.Id).ToList())
            {
                Paperbunkr.Daemon.Services.ScrapeSweeper.Dismiss(context, id);
            }
        }

        Refresh();
    });

    private static QueueIssueViewModel ToIssue(WantedIssue wanted, QueueStage stage, IReadOnlyList<CandidateRowViewModel> candidates)
    {
        var issue = new QueueIssueViewModel
        {
            Id = wanted.Id,
            WatchedSeriesId = wanted.WatchedSeriesId,
            SeriesName = wanted.WatchedSeries?.Name ?? string.Empty,
            IssueNumber = wanted.IssueNumber,
            Stage = stage,
            IsMetron = wanted.Provider == ComicProvider.Metron,
            CandidateCount = stage == QueueStage.Wanted ? candidates.Count : 0,
            ProgressPercent = (wanted.DownloadProgress ?? 0) * 100,
        };
        issue.SetInitial(wanted.CoverImageUrl ?? wanted.WatchedSeries?.CoverImageUrl, stage == QueueStage.Wanted ? candidates : Array.Empty<CandidateRowViewModel>(), wanted.CreatedAt, wanted.StoreDate);

        switch (stage)
        {
            case QueueStage.Upcoming:
                issue.Subtitle = wanted.StoreDate is DateTime due ? $"Arrives {due.ToString("MMM d, yyyy", CultureInfo.CurrentCulture)}" : wanted.Name;
                issue.StatusText = "Upcoming";
                break;
            case QueueStage.Wanted:
                issue.Subtitle = wanted.Name;
                issue.StatusText = wanted.LastSearchedAt is null ? "Not searched yet" : "Wanted";
                break;
            case QueueStage.Failed:
                issue.Detail = wanted.FailureReason;
                issue.StatusText = "Failed";
                break;
            case QueueStage.Arrived:
                issue.Subtitle = wanted.ImportedAt is DateTime at ? $"Added {at.ToLocalTime().ToString("MMM d", CultureInfo.CurrentCulture)}" : wanted.Name;
                issue.StatusText = "In your library";
                issue.LibraryIssueId = wanted.IssueId;
                break;
            case QueueStage.Ignored:
                issue.Subtitle = wanted.Name;
                issue.StatusText = "Ignored";
                break;
            default:
                issue.Detail = wanted.GrabbedTitle;
                issue.StatusText = wanted.Status == WantedIssueStatus.Snatched ? "Sent to qBittorrent" : wanted.DownloadProgress is >= 0.9999 ? "Importing…" : "Downloading";
                break;
        }

        return issue;
    }

    private static RemoteCoverSource CoverFor(WantedIssue wanted) => new(wanted.CoverImageUrl ?? wanted.WatchedSeries?.CoverImageUrl);

    private static CandidateRowViewModel ToCandidateRow(ReleaseCandidate candidate) => new()
    {
        Id = candidate.Id,
        WantedIssueId = candidate.WantedIssueId,
        Title = candidate.Title,
        Detail = string.Join(" · ", new[]
        {
            FormatSize(candidate.SizeBytes),
            $"{candidate.Seeders} seeders",
            candidate.Indexer,
        }.Where(s => !string.IsNullOrEmpty(s))),
        ScoreText = candidate.Score.ToString("0", CultureInfo.InvariantCulture),
        IsPack = candidate.IsPack,
        DownloadUrl = candidate.DownloadUrl,
    };

    private static string FormatSize(long bytes) => bytes switch
    {
        <= 0 => string.Empty,
        < 1024L * 1024 * 1024 => $"{bytes / (1024.0 * 1024):0} MB",
        _ => $"{bytes / (1024.0 * 1024 * 1024):0.0} GB",
    };
}
