using System;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.ViewModels;

public sealed partial class StatusBarViewModel : ViewModelBase
{
    private readonly IActivityService _activity;
    private readonly Func<(int Comics, long Bytes)> _libraryStatsProvider;
    private DateTime _lastStatsRefreshUtc = DateTime.MinValue;

    public StatusBarViewModel(IActivityService activity, Func<(int Comics, long Bytes)> libraryStatsProvider, Action toggleActivityCenter)
    {
        _activity = activity;
        _libraryStatsProvider = libraryStatsProvider;
        _activity.Changed += (_, _) => Recompute();
        ToggleActivityCenterCommand = new RelayCommand(toggleActivityCenter);
        RefreshLibraryStats();
        Recompute();
    }

    [ObservableProperty]
    private string _contextText = "";

    [ObservableProperty]
    private bool _hasActiveJobs;

    [ObservableProperty]
    private string _indicatorText = "";

    [ObservableProperty]
    private int _unreadAlertCount;

    [ObservableProperty]
    private bool _hasAlerts;

    [ObservableProperty]
    private double _overallProgress;

    [ObservableProperty]
    private bool _isProgressIndeterminate;

    [ObservableProperty]
    private bool _hasSingleJob;

    [ObservableProperty]
    private string _singleJobPercentText = "";

    public bool ShowChipRing => HasActiveJobs && HasSingleJob && !IsProgressIndeterminate;

    public bool ShowPulseDot => HasActiveJobs && !ShowChipRing;

    public IRelayCommand ToggleActivityCenterCommand { get; }

    public void RefreshLibraryStats(bool force = false)
    {
        if (!force && DateTime.UtcNow - _lastStatsRefreshUtc < TimeSpan.FromSeconds(3))
        {
            return;
        }

        _lastStatsRefreshUtc = DateTime.UtcNow;
        _ = Task.Run(() =>
        {
            try
            {
                var (comics, bytes) = _libraryStatsProvider();
                string text = $"{comics:N0} issue{(comics == 1 ? "" : "s")} · {FormatBytes(bytes)}";
                Avalonia.Threading.Dispatcher.UIThread.Post(() => ContextText = text);
            }
            catch
            {
            }
        });
    }

    private void Recompute()
    {
        var running = _activity.ActiveJobs.Where(j => !j.IsUpkeep && j.IsRunning).ToList();
        HasActiveJobs = running.Count > 0;

        HasSingleJob = running.Count == 1;
        IsProgressIndeterminate = running.Count > 0 && running.Any(j => j.IsIndeterminate);
        OverallProgress = ComputeProgress(running);
        SingleJobPercentText = HasSingleJob && !IsProgressIndeterminate ? $"{Math.Round(OverallProgress * 100):0}%" : "";
        OnPropertyChanged(nameof(ShowChipRing));
        OnPropertyChanged(nameof(ShowPulseDot));

        if (running.Count == 0)
        {
            IndicatorText = "";
        }
        else if (running.Any(j => j.IsIndeterminate))
        {
            IndicatorText = $"{running.Count} running";
        }
        else
        {
            int done = running.Sum(j => j.Done ?? 0);
            int total = running.Sum(j => j.Total ?? 0);
            IndicatorText = total > 0 ? $"{done:N0} / {total:N0}" : $"{running.Count} running";
        }

        UnreadAlertCount = _activity.Alerts.Count;
        HasAlerts = UnreadAlertCount > 0;

        RefreshLibraryStats();
    }

    public static double ComputeProgress(System.Collections.Generic.IReadOnlyList<ActivityJob> running)
    {
        if (running.Count == 0 || running.Any(j => j.IsIndeterminate))
        {
            return 0;
        }

        int total = running.Sum(j => j.Total ?? 0);
        return total > 0 ? Math.Clamp(running.Sum(j => j.Done ?? 0) / (double)total, 0, 1) : 0;
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes <= 0)
        {
            return "0 MB";
        }

        double gb = bytes / 1024d / 1024d / 1024d;
        if (gb >= 1)
        {
            return $"{gb:0.0} GB";
        }

        double mb = bytes / 1024d / 1024d;
        return $"{mb:0} MB";
    }
}
