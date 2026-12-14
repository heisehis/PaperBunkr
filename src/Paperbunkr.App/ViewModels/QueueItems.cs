using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Paperbunkr.App.ViewModels;

public enum QueueStage
{
    Wanted,
    Upcoming,
    Downloading,
    Failed,
    Arrived,
    Ignored,
}

public enum QueueFilter
{
    All,
    Wanted,
    Upcoming,
    HasCandidates,
    Downloading,
    Failed,
    NeedsDetails,
    Arrived,
    Ignored,
}

public enum QueueSort
{
    Attention,
    Alphabetical,
    RecentlyAdded,

    Affinity,
}

public abstract class QueueItemViewModel : ObservableObject
{
    public abstract string Key { get; }
}

public sealed class CandidateRowViewModel : QueueItemViewModel
{
    public required int Id { get; init; }
    public required int WantedIssueId { get; init; }
    public required string Title { get; init; }
    public required string Detail { get; init; }
    public required string ScoreText { get; init; }
    public bool IsPack { get; init; }
    public required string DownloadUrl { get; init; }
    public override string Key => "c" + Id;
}

public sealed class ScrapeReviewRowViewModel : QueueItemViewModel
{
    public required int Id { get; init; }
    public required string Title { get; init; }
    public required string Reason { get; init; }

    public bool NeedsYourAction { get; init; }
    public string Hint => NeedsYourAction ? "Needs your attention" : "Paperbunkr will retry on its own";
    public RemoteCoverSource Cover { get; init; } = new(null);
    public override string Key => "s" + Id;
}

public sealed partial class QueueGroupViewModel : QueueItemViewModel
{
    public required int WatchedSeriesId { get; init; }
    public override string Key => "g" + WatchedSeriesId;

    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private string? _subtitle;
    [ObservableProperty] private RemoteCoverSource _cover = new(null);
    [ObservableProperty] private bool _isMetron;

    [ObservableProperty] private string _summary = string.Empty;

    [ObservableProperty] private bool _needsAttention;

    [ObservableProperty] private bool _isExpanded;

    [ObservableProperty] private bool _canBulk;

    internal double Affinity { get; set; }

    [ObservableProperty] private string? _affinityWhy;

    private string? _coverUrl;

    internal List<QueueIssueViewModel> Issues { get; set; } = new();

    internal DateTime NewestCreatedAt => Issues.Count == 0 ? DateTime.MinValue : Issues.Max(i => i.CreatedAt);

    internal void Apply(string name, string? subtitle, string? coverUrl, bool isMetron)
    {
        Name = name;
        Subtitle = subtitle;
        IsMetron = isMetron;
        if (!string.Equals(_coverUrl, coverUrl, StringComparison.Ordinal))
        {
            _coverUrl = coverUrl;
            Cover = new RemoteCoverSource(coverUrl);
        }
    }
}

public sealed partial class QueueIssueViewModel : QueueItemViewModel
{
    public required int Id { get; init; }
    public required int WatchedSeriesId { get; init; }
    public override string Key => "i" + Id;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Title), nameof(IssueLabel))]
    private string _seriesName = string.Empty;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Title), nameof(IssueLabel))]
    private string _issueNumber = string.Empty;

    [ObservableProperty] private string? _subtitle;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsFailed), nameof(IsDownloading), nameof(ShowProgress), nameof(CanEdit), nameof(HasCandidateChip), nameof(IsArrived), nameof(IsIgnored))]
    private QueueStage _stage;

    [ObservableProperty] private string _statusText = string.Empty;
    [ObservableProperty] private bool _isMetron;
    [ObservableProperty] private RemoteCoverSource _cover = new(null);

    [ObservableProperty, NotifyPropertyChangedFor(nameof(CandidateText), nameof(HasCandidateChip))]
    private int _candidateCount;

    [ObservableProperty] private string? _detail;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(ProgressText))]
    private double _progressPercent;

    [ObservableProperty] private bool _isExpanded;

    private string? _coverUrl;
    private long _bytesPerSecond;
    private TimeSpan? _eta;

    public DateTime CreatedAt { get; private set; }
    public DateTime? StoreDate { get; private set; }

    internal string? CoverUrl => _coverUrl;

    public IReadOnlyList<CandidateRowViewModel> Candidates { get; private set; } = Array.Empty<CandidateRowViewModel>();

    public string Title => $"{SeriesName} #{IssueNumber}";
    public string IssueLabel => $"#{IssueNumber}";
    public string StageLabel => Stage switch
    {
        QueueStage.Wanted => "Wanted",
        QueueStage.Upcoming => "Upcoming",
        QueueStage.Downloading => "Downloading",
        QueueStage.Failed => "Failed",
        QueueStage.Arrived => "In your library",
        _ => "Ignored",
    };

    public bool IsFailed => Stage == QueueStage.Failed;
    public bool IsArrived => Stage == QueueStage.Arrived;
    public bool IsIgnored => Stage == QueueStage.Ignored;
    public int? LibraryIssueId { get; internal set; }
    public bool IsDownloading => Stage == QueueStage.Downloading;
    public bool ShowProgress => IsDownloading;

    public bool CanEdit => Stage is QueueStage.Wanted or QueueStage.Upcoming;

    public bool HasCandidateChip => Stage == QueueStage.Wanted && CandidateCount > 0;
    public string CandidateText => CandidateCount == 1 ? "1 candidate" : $"{CandidateCount} candidates";

    public string ProgressText
    {
        get
        {
            var parts = new List<string> { $"{ProgressPercent:0}%" };
            if (_bytesPerSecond > 0)
            {
                parts.Add(FormatSpeed(_bytesPerSecond));
            }

            if (_eta is TimeSpan eta)
            {
                parts.Add(FormatEta(eta));
            }

            return string.Join(" · ", parts);
        }
    }

    internal void Apply(QueueIssueViewModel fresh)
    {
        SeriesName = fresh.SeriesName;
        IssueNumber = fresh.IssueNumber;
        Subtitle = fresh.Subtitle;
        StatusText = fresh.StatusText;
        IsMetron = fresh.IsMetron;
        Detail = fresh.Detail;
        CreatedAt = fresh.CreatedAt;
        StoreDate = fresh.StoreDate;
        CandidateCount = fresh.CandidateCount;
        LibraryIssueId = fresh.LibraryIssueId;

        var known = Candidates.ToDictionary(c => c.Id);
        Candidates = fresh.Candidates.Select(c => known.TryGetValue(c.Id, out var same) ? same : c).ToList();

        if (!string.Equals(_coverUrl, fresh._coverUrl, StringComparison.Ordinal))
        {
            _coverUrl = fresh._coverUrl;
            Cover = fresh.Cover;
        }

        if (fresh.Stage != Stage)
        {
            _bytesPerSecond = 0;
            _eta = null;
        }

        Stage = fresh.Stage;
        ProgressPercent = fresh.ProgressPercent;
        OnPropertyChanged(nameof(ProgressText));
    }

    internal void SetInitial(string? coverUrl, IReadOnlyList<CandidateRowViewModel> candidates, DateTime createdAt, DateTime? storeDate)
    {
        _coverUrl = coverUrl;
        Cover = new RemoteCoverSource(coverUrl);
        Candidates = candidates;
        CreatedAt = createdAt;
        StoreDate = storeDate;
    }

    internal void ApplyLiveProgress(double percent, long bytesPerSecond, TimeSpan? eta)
    {
        _bytesPerSecond = bytesPerSecond;
        _eta = eta;
        ProgressPercent = percent;
        OnPropertyChanged(nameof(ProgressText));
    }

    internal static string FormatSpeed(long bytesPerSecond) => bytesPerSecond switch
    {
        < 1024L * 1024 => $"{bytesPerSecond / 1024.0:0} KB/s",
        _ => $"{bytesPerSecond / (1024.0 * 1024):0.0} MB/s",
    };

    internal static string FormatEta(TimeSpan eta) => eta.TotalHours >= 1
        ? $"{(int)eta.TotalHours}h {eta.Minutes}m"
        : eta.TotalMinutes >= 1 ? $"{(int)Math.Ceiling(eta.TotalMinutes)}m" : $"{Math.Max(1, (int)eta.TotalSeconds)}s";

    internal static (double Number, string Text) SortKey(string issueNumber) =>
        double.TryParse(issueNumber, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) ? (n, issueNumber) : (double.MaxValue, issueNumber);
}

public sealed partial class QueueChipViewModel : ObservableObject
{
    public QueueChipViewModel(QueueFilter filter, string label)
    {
        Filter = filter;
        Label = label;
    }

    public QueueFilter Filter { get; }
    public string Label { get; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsVisible), nameof(Text))]
    private int _count;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsVisible))]
    private bool _isActive;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsVisible))]
    private bool _isAllowed = true;

    public bool IsVisible => Filter == QueueFilter.All || IsActive || (IsAllowed && Count > 0);

    public string Text => $"{Label} {Count}";
}
