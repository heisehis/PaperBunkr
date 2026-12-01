using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.ViewModels;

public partial class SplashViewModel : ObservableObject
{
    public static readonly TimeSpan MinimumVisible = TimeSpan.FromMilliseconds(1100);

    private readonly Func<TimeSpan, Task> _delay;

    public SplashViewModel()
        : this(Task.Delay)
    {
    }

    internal SplashViewModel(Func<TimeSpan, Task> delay)
    {
        _delay = delay;
        StatusMessage = "Starting Paperbunkr…";
    }

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private string _statusMessage;

    public string VersionText => $"Paperbunkr {ReleaseVersion.DisplayString}";

    public void ReportPhase(int index, int total, string message)
    {
        if (total <= 0)
        {
            return;
        }

        Progress = Math.Clamp(index / (double)total, 0d, 1d);
        if (!string.IsNullOrWhiteSpace(message))
        {
            StatusMessage = message;
        }
    }

    public async Task EnforceMinimumVisibleAsync(DateTime shownAtUtc)
    {
        TimeSpan elapsed = DateTime.UtcNow - shownAtUtc;
        TimeSpan remaining = MinimumVisible - elapsed;
        if (remaining > TimeSpan.Zero)
        {
            await _delay(remaining);
        }
    }
}
