using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public sealed partial class MetronSyncSettingsViewModel : ObservableObject
{
    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private readonly IActivityService _activity;
    private readonly Func<Func<PaperbunkrDbContext>, MetronAccountSync?> _createSync;
    private readonly Func<Func<Task>, Task> _runInBackground;
    private bool _loading;

    public MetronSyncSettingsViewModel(
        Func<PaperbunkrDbContext> contextFactory,
        IActivityService activity,
        Func<Func<PaperbunkrDbContext>, MetronAccountSync?>? createSync = null,
        Func<Func<Task>, Task>? runInBackground = null)
    {
        _contextFactory = contextFactory;
        _activity = activity;
        _createSync = createSync ?? MetronAccountSyncRunner.Create;
        _runInBackground = runInBackground ?? (work => Task.Run(work));
        Refresh();
    }

    [ObservableProperty]
    private bool _isEnabled;

    [ObservableProperty]
    private bool _syncPullList;

    [ObservableProperty]
    private bool _syncReading;

    [ObservableProperty]
    private bool _syncCollection;

    [ObservableProperty]
    private bool _syncWishList;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRun))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private string? _statusText;

    public bool HasStatus => !string.IsNullOrEmpty(StatusText);

    public bool CanRun => !IsBusy;

    public void Refresh()
    {
        using var context = _contextFactory();
        var settings = context.GetOrCreateAppSettings();
        _loading = true;
        try
        {
            IsEnabled = settings.MetronSyncEnabled;
            SyncPullList = settings.MetronSyncPullList;
            SyncReading = settings.MetronSyncReading;
            SyncCollection = settings.MetronSyncCollection;
            SyncWishList = settings.MetronSyncWishList;
        }
        finally
        {
            _loading = false;
        }
    }

    public Action<bool>? SetScheduledTaskEnabled { get; set; }

    partial void OnIsEnabledChanged(bool value)
    {
        if (_loading)
        {
            return;
        }

        Persist(s => s.MetronSyncEnabled = value);
        SetScheduledTaskEnabled?.Invoke(value);
    }

    partial void OnSyncPullListChanged(bool value) => Persist(s => s.MetronSyncPullList = value);

    partial void OnSyncCollectionChanged(bool value) => Persist(s => s.MetronSyncCollection = value);

    partial void OnSyncWishListChanged(bool value) => Persist(s => s.MetronSyncWishList = value);

    partial void OnSyncReadingChanged(bool value)
    {
        if (_loading)
        {
            return;
        }

        using var context = _contextFactory();
        context.GetOrCreateAppSettings().MetronSyncReading = value;
        context.SaveChanges();
        if (value)
        {
            MetronAccountSync.StartReadingFromNow(context);
        }
    }

    private void Persist(Action<AppSettings> apply)
    {
        if (_loading)
        {
            return;
        }

        using var context = _contextFactory();
        apply(context.GetOrCreateAppSettings());
        context.SaveChanges();
    }

    [RelayCommand]
    private Task SyncNow() => RunAsync("Syncing with Metron", async (sync, ct) =>
    {
        if (!IsEnabled)
        {
            return (MetronAccountSyncRunner.SwitchedOffMessage, false);
        }

        var report = await sync.RunAsync(ct).ConfigureAwait(false);
        return (report.Summary, report.Failed);
    });

    [RelayCommand]
    private Task SendReadingHistory() => RunAsync("Sending reading history to Metron", async (sync, ct) =>
    {
        if (!IsEnabled || !SyncReading)
        {
            return ("Turn on Metron account sync and its Reading switch first.", false);
        }

        using (var context = _contextFactory())
        {
            MetronAccountSync.SendReadingHistory(context);
        }

        var report = await sync.RunAsync(ct).ConfigureAwait(false);
        return (report.Summary, report.Failed);
    });

    [RelayCommand]
    private Task ImportFromMetron() => RunAsync("Importing from Metron", async (sync, ct) =>
    {
        var report = await sync.ImportAsync(ct).ConfigureAwait(false);
        return (report.Summary, false);
    });

    private async Task RunAsync(string title, Func<MetronAccountSync, CancellationToken, Task<(string Summary, bool Failed)>> work)
    {
        if (IsBusy)
        {
            return;
        }

        if (_createSync(_contextFactory) is not { } sync)
        {
            StatusText = MetronAccountSyncRunner.NoLoginMessage;
            return;
        }

        IsBusy = true;
        StatusText = title + "…";
        using var job = _activity.StartJob(ActivityJobKind.SyncMetadata, title, startQueued: HeavyJobLane.Shared.WouldWait);
        try
        {
            using var laneSlot = HeavyJobLane.Activate(await HeavyJobLane.Shared.EnterAsync(userStarted: true, job.CancellationToken));
            job.Begin();
            (string summary, bool failed) = (string.Empty, false);
            await _runInBackground(async () => (summary, failed) = await work(sync, job.CancellationToken).ConfigureAwait(false));
            StatusText = summary;
            if (failed)
            {
                job.Fail(summary);
            }
            else
            {
                job.Succeed(summary);
            }
        }
        catch (OperationCanceledException)
        {
            StatusText = "Cancelled.";
            job.Fail("Cancelled.");
        }
        catch (Exception ex)
        {
            string message = ex.GetBaseException().Message;
            StatusText = message;
            job.Fail(message, ex: ex);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
