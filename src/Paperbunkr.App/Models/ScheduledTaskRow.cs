using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed partial class ScheduledTaskRow : ObservableObject
{
    public required string TaskId { get; init; }

    public required string DisplayName { get; init; }

    public required string Description { get; init; }

    public required ActivityJobKind ActivityKind { get; init; }

    public TimeSpan? FixedInterval { get; init; }

    public bool IsFixedSchedule => FixedInterval is not null;

    public bool IsEditableSchedule => !IsFixedSchedule;

    public string FixedScheduleLabel => FixedInterval is TimeSpan every ? $"Every {(int)every.TotalMinutes} minutes" : "";

    [ObservableProperty]
    private bool _enabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ModeText))]
    private ScheduleMode _mode;

    [ObservableProperty]
    private int _intervalHours;

    [ObservableProperty]
    private TimeSpan _dailyAtTime;

    [ObservableProperty]
    private DateTime? _lastRunUtc;

    [ObservableProperty]
    private ScheduledRunStatus? _lastRunStatus;

    [ObservableProperty]
    private string _nextRunLabel = "";

    [ObservableProperty]
    private bool _isRunning;

    [ObservableProperty]
    private bool _isQueued;

    public string ModeText
    {
        get => Mode.ToString();
        set { if (Enum.TryParse<ScheduleMode>(value, out var parsed)) Mode = parsed; }
    }

    public string[] ModeNames { get; } = Enum.GetNames<ScheduleMode>();

    public bool IsIntervalMode => IsEditableSchedule && Mode == ScheduleMode.Interval;

    public bool IsDailyMode => IsEditableSchedule && Mode == ScheduleMode.DailyAt;

    public string LastRunLabel => LastRunUtc is DateTime t
        ? RelativeTime(t) + (LastRunStatus == ScheduledRunStatus.Failed ? " (failed)" : "")
        : "Never run";

    public bool IsActive => IsRunning || IsQueued;

    public string RunButtonLabel => IsRunning ? "Running" : IsQueued ? "Queued" : "Run now";

    public IAsyncRelayCommand? RunNowCommand { get; set; }

    partial void OnModeChanged(ScheduleMode value)
    {
        OnPropertyChanged(nameof(IsIntervalMode));
        OnPropertyChanged(nameof(IsDailyMode));
    }

    partial void OnLastRunUtcChanged(DateTime? value) => OnPropertyChanged(nameof(LastRunLabel));

    partial void OnLastRunStatusChanged(ScheduledRunStatus? value) => OnPropertyChanged(nameof(LastRunLabel));

    partial void OnIsRunningChanged(bool value)
    {
        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(RunButtonLabel));
    }

    partial void OnIsQueuedChanged(bool value)
    {
        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(RunButtonLabel));
    }

    private static string RelativeTime(DateTime utc)
    {
        var delta = DateTime.UtcNow - utc;
        if (delta < TimeSpan.FromMinutes(1))
        {
            return "just now";
        }

        if (delta < TimeSpan.FromHours(1))
        {
            return $"{(int)delta.TotalMinutes} min ago";
        }

        if (delta < TimeSpan.FromDays(1))
        {
            return $"{(int)delta.TotalHours} h ago";
        }

        return $"{(int)delta.TotalDays} d ago";
    }
}
