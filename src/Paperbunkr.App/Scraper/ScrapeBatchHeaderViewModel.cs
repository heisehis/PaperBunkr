using System;
using System.IO;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.ComicVine.Scraping;

namespace Paperbunkr.App.Scraper;

public sealed partial class ScrapeBatchHeaderViewModel : ObservableObject
{
    private const int BooksBeforeEstimate = 3;

    private readonly Action _onCancel;
    private readonly Action? _onPause;
    private readonly Action? _onResume;
    private readonly Func<DateTime> _clock;
    private readonly DateTime _startedAt;
    private TimeSpan _pausedFor;
    private DateTime? _pausedAt;

    [ObservableProperty]
    private int _total;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressLabel))]
    private int _currentIndex;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressLabel))]
    private ScrapePhase _phase = ScrapePhase.Single;

    [ObservableProperty]
    private string _currentBookLabel = string.Empty;

    [ObservableProperty]
    private Bitmap? _currentCover;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressLabel))]
    [NotifyPropertyChangedFor(nameof(PauseLabel))]
    private bool _isPaused;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AppliedText))]
    private int _appliedCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NeedsYouText))]
    [NotifyPropertyChangedFor(nameof(HasNeedsYou))]
    private int _needsYouCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoMatchText))]
    [NotifyPropertyChangedFor(nameof(HasNoMatch))]
    private int _noMatchCount;

    [ObservableProperty]
    private string? _timeLeftText;

    public bool CanPause => _onPause is not null;

    public string PauseLabel => IsPaused ? "Resume" : "Pause";

    public string AppliedText => $"{AppliedCount} applied";

    public string NeedsYouText => $"{NeedsYouCount} need you";

    public bool HasNeedsYou => NeedsYouCount > 0;

    public string NoMatchText => $"{NoMatchCount} no match";

    public bool HasNoMatch => NoMatchCount > 0;

    public string ProgressLabel
    {
        get
        {
            string where = Phase switch
            {
                ScrapePhase.AutoMatching => $"Auto-matching {CurrentIndex} of {Total}",
                ScrapePhase.Reviewing => $"Reviewing {CurrentIndex} of {Total}",
                _ => $"Book {CurrentIndex} of {Total}",
            };
            return IsPaused ? $"Paused · {where}" : where;
        }
    }

    public ScrapeBatchHeaderViewModel(int total, Action onCancel, Action? onPause = null, Action? onResume = null, Func<DateTime>? clock = null)
    {
        _total = total;
        _onCancel = onCancel;
        _onPause = onPause;
        _onResume = onResume;
        _clock = clock ?? (() => DateTime.UtcNow);
        _startedAt = _clock();
    }

    public void ReportProgress(ScrapePhase phase, int total, int index, string bookLabel, byte[]? coverBytes)
    {
        void ApplyProgress()
        {
            Phase = phase;
            Total = total;
            CurrentIndex = index;
            CurrentBookLabel = bookLabel;
            CurrentCover = DecodeOrNull(coverBytes);
            TimeLeftText = EstimateTimeLeft(phase, total, index);
        }

        OnUiThread(ApplyProgress);
    }

    public void RecordOutcome(ScrapeBookOutcome outcome) => OnUiThread(() =>
    {
        switch (outcome.Kind)
        {
            case ScrapeOutcomeKind.Applied:
                AppliedCount++;
                break;
            case ScrapeOutcomeKind.NoMatchFound or ScrapeOutcomeKind.Failed:
                NoMatchCount++;
                break;
        }

        if (Phase == ScrapePhase.Reviewing && NeedsYouCount > 0)
        {
            NeedsYouCount--;
        }
    });

    public void RecordDeferred() => OnUiThread(() => NeedsYouCount++);

    private string? EstimateTimeLeft(ScrapePhase phase, int total, int index)
    {
        int finished = index - 1;
        if (phase == ScrapePhase.Reviewing || finished < BooksBeforeEstimate || finished >= total)
        {
            return null;
        }

        TimeSpan working = _clock() - _startedAt - _pausedFor;
        TimeSpan left = TimeSpan.FromTicks(working.Ticks / finished * (total - finished));
        return left.TotalMinutes < 1 ? "less than a minute left" : $"about {Math.Ceiling(left.TotalMinutes):0} min left";
    }

    private static void OnUiThread(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            action();
        }
        else
        {
            Dispatcher.UIThread.Post(action);
        }
    }

    private static Bitmap? DecodeOrNull(byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0)
        {
            return null;
        }

        try
        {
            using var stream = new MemoryStream(bytes);
            return new Bitmap(stream);
        }
        catch (Exception)
        {
            return null;
        }
    }

    [RelayCommand]
    private void TogglePause()
    {
        if (_onPause is null)
        {
            return;
        }

        if (IsPaused)
        {
            if (_pausedAt is DateTime pausedAt)
            {
                _pausedFor += _clock() - pausedAt;
            }

            _pausedAt = null;
            IsPaused = false;
            _onResume?.Invoke();
        }
        else
        {
            _pausedAt = _clock();
            IsPaused = true;
            _onPause();
        }
    }

    [RelayCommand]
    private void Cancel() => _onCancel();
}
