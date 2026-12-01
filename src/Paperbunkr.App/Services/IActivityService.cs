using System;
using System.Collections.ObjectModel;
using System.Threading;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public interface IActivityService
{
    ReadOnlyObservableCollection<ActivityJob> ActiveJobs { get; }

    ReadOnlyObservableCollection<ActivityJob> RecentJobs { get; }

    ReadOnlyObservableCollection<ActivityAlert> Alerts { get; }

    bool PanelIsOpen { get; set; }

    event EventHandler? Changed;

    event Action<ToastRequest>? CompletionToastRequested;

    IActivityJobHandle StartJob(ActivityJobKind kind, string title, bool cancellable = true, ActivityTrigger trigger = ActivityTrigger.Manual, ActivityToastPolicy toastPolicy = ActivityToastPolicy.Always, bool startQueued = false);

    IActivityUpkeepHandle RegisterUpkeep(string title);

    void CancelJob(Guid jobId);

    void RaiseAlert(ActivityAlert alert);

    void DismissAlert(Guid alertId);

    void DismissAllAlerts();

    void ClearFinished();

    void StopAll();
}

public interface IActivityJobHandle : IDisposable
{
    ActivityJob Job { get; }

    CancellationToken CancellationToken { get; }

    void Begin();

    void Report(int done, int total, string? detail = null);

    void Report(string detail);

    void Succeed(string summary, ActivityLink? link = null, int? itemsProcessed = null, int? itemsFailed = null);

    void Fail(string summary, ActivityLink? link = null, Exception? ex = null);
}

public interface IActivityUpkeepHandle
{
    void SetActive(string detail);

    void SetIdle();
}
