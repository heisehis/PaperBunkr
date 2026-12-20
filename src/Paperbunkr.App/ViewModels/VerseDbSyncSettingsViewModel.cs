using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public sealed partial class VerseDbSyncSettingsViewModel : ObservableObject
{
    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private readonly IActivityService _activity;
    private readonly Func<Func<PaperbunkrDbContext>, VerseDbAccountSync?> _createSync;
    private readonly Func<Func<Task>, Task> _runInBackground;
    private bool _loading;

    public VerseDbSyncSettingsViewModel(
        Func<PaperbunkrDbContext> contextFactory,
        IActivityService activity,
        Func<Func<PaperbunkrDbContext>, VerseDbAccountSync?>? createSync = null,
        Func<Func<Task>, Task>? runInBackground = null)
    {
        _contextFactory = contextFactory;
        _activity = activity;
        _createSync = createSync ?? VerseDbAccountSyncRunner.Create;
        _runInBackground = runInBackground ?? (work => Task.Run(work));
        Refresh();
    }

    [ObservableProperty]
    private bool _isEnabled;

    [ObservableProperty]
    private bool _syncReading;

    [ObservableProperty]
    private bool _syncCollection;

    [ObservableProperty]
    private bool _syncWishList;

    [ObservableProperty]
    private bool _syncPullList;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRun))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private string? _statusText;

    public bool HasStatus => !string.IsNullOrEmpty(StatusText);

    public bool CanRun => !IsBusy;

    public Action<bool>? SetScheduledTaskEnabled { get; set; }

    public void Refresh()
    {
        using var context = _contextFactory();
        var settings = context.GetOrCreateAppSettings();
        _loading = true;
        try
        {
            IsEnabled = settings.VerseDbSyncEnabled;
            SyncReading = settings.VerseDbSyncReading;
            SyncCollection = settings.VerseDbSyncCollection;
            SyncWishList = settings.VerseDbSyncWishList;
            SyncPullList = settings.VerseDbSyncPullList;
        }
        finally
        {
            _loading = false;
        }
    }

    partial void OnIsEnabledChanged(bool value)
    {
        if (_loading) return;
        Persist(s => s.VerseDbSyncEnabled = value);
        SetScheduledTaskEnabled?.Invoke(value);
    }

    partial void OnSyncReadingChanged(bool value) => Persist(s => s.VerseDbSyncReading = value);

    partial void OnSyncCollectionChanged(bool value) => Persist(s => s.VerseDbSyncCollection = value);

    partial void OnSyncWishListChanged(bool value) => Persist(s => s.VerseDbSyncWishList = value);

    partial void OnSyncPullListChanged(bool value) => Persist(s => s.VerseDbSyncPullList = value);

    private void Persist(Action<AppSettings> apply)
    {
        if (_loading) return;
        using var context = _contextFactory();
        apply(context.GetOrCreateAppSettings());
        context.SaveChanges();
    }

    [RelayCommand]
    private Task SyncNow() => RunAsync("Syncing with VerseDB", async (sync, ct) =>
    {
        var report = await sync.RunAsync(ct).ConfigureAwait(false);
        return (report.Summary, report.Failed);
    });

    [RelayCommand]
    private Task ImportFromVerseDb() => RunAsync("Importing from VerseDB", async (sync, ct) =>
    {
        var report = await sync.ImportAsync(ct).ConfigureAwait(false);
        return (report.Summary, report.Failed);
    });

    private async Task RunAsync(string title, Func<VerseDbAccountSync, CancellationToken, Task<(string Summary, bool Failed)>> work)
    {
        if (IsBusy) return;

        if (_createSync(_contextFactory) is not { } sync)
        {
            StatusText = VerseDbAccountSyncRunner.NoTokenMessage;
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
