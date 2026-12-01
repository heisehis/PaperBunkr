using System;
using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed partial class ActivityJob : ObservableObject
{
    public Guid Id { get; } = Guid.NewGuid();

    public required ActivityJobKind Kind { get; init; }

    public required string Title { get; init; }

    public ActivityTrigger Trigger { get; init; } = ActivityTrigger.Manual;

    public ActivityToastPolicy ToastPolicy { get; init; } = ActivityToastPolicy.Always;

    public DateTime StartedUtc { get; init; } = DateTime.UtcNow;

    public bool IsUpkeep { get; init; }

    [ObservableProperty]
    private bool _upkeepActive;

    [ObservableProperty]
    private ActivityJobStatus _status = ActivityJobStatus.Queued;

    [ObservableProperty]
    private string _detail = string.Empty;

    [ObservableProperty]
    private int? _done;

    [ObservableProperty]
    private int? _total;

    [ObservableProperty]
    private DateTime? _finishedUtc;

    [ObservableProperty]
    private string? _resultSummary;

    [ObservableProperty]
    private ActivityLink? _resultLink;

    public bool IsIndeterminate => Status == ActivityJobStatus.Running && (Done is null || Total is null or 0);

    public bool IsRunning => Status == ActivityJobStatus.Running;

    public bool IsFinished => Status is ActivityJobStatus.Succeeded or ActivityJobStatus.Failed or ActivityJobStatus.Cancelled;

    public double Fraction => Total is > 0 ? Math.Clamp((double)(Done ?? 0) / Total.Value, 0, 1) : 0;

    partial void OnStatusChanged(ActivityJobStatus value)
    {
        OnPropertyChanged(nameof(IsIndeterminate));
        OnPropertyChanged(nameof(IsRunning));
        OnPropertyChanged(nameof(IsFinished));
    }

    partial void OnDoneChanged(int? value)
    {
        OnPropertyChanged(nameof(Fraction));
        OnPropertyChanged(nameof(IsIndeterminate));
    }

    partial void OnTotalChanged(int? value)
    {
        OnPropertyChanged(nameof(Fraction));
        OnPropertyChanged(nameof(IsIndeterminate));
    }
}
