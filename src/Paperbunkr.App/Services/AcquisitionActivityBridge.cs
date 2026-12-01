using System;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Avalonia.Threading;
using Paperbunkr.App.Models;
using Paperbunkr.Daemon.Events;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public sealed class AcquisitionActivityBridge : IDisposable
{
    private readonly IActivityService _activity;
    private readonly ChannelReader<DaemonEvent> _reader;
    private readonly Action<Action> _post;
    private readonly Func<ActivityLink?> _resultLink;
    private readonly CancellationTokenSource _cts = new();
    private readonly Action? _onWantedChanged;
    private readonly Action<DownloadProgressEvent>? _onDownloadProgress;
    private IActivityJobHandle? _job;
    private IActivityJobHandle? _downloadJob;
    private int _importedInRun;
    private int _failedInRun;
    private Task? _pump;

    public AcquisitionActivityBridge(IActivityService activity, ChannelReader<DaemonEvent> reader, Action<Action>? post = null, Func<ActivityLink?>? resultLink = null, Action? onWantedChanged = null,
        Action<DownloadProgressEvent>? onDownloadProgress = null)
    {
        _onWantedChanged = onWantedChanged;
        _onDownloadProgress = onDownloadProgress;
        _activity = activity;
        _reader = reader;
        _post = post ?? (action => Dispatcher.UIThread.Post(action));
        _resultLink = resultLink ?? (() => null);
    }

    public void Start()
    {
        _pump ??= Task.Run(async () =>
        {
            try
            {
                await foreach (var daemonEvent in _reader.ReadAllAsync(_cts.Token).ConfigureAwait(false))
                {
                    _post(() => Handle(daemonEvent));
                }
            }
            catch (OperationCanceledException)
            {
            }
        });
    }

    public void Handle(DaemonEvent daemonEvent)
    {
        switch (daemonEvent)
        {
            case CycleStartedEvent started:
                EndJobIfOpen();
                _job = _activity.StartJob(
                    ActivityJobKind.Acquisition,
                    "Checking for comics",
                    cancellable: false,
                    trigger: started.Manual ? ActivityTrigger.Manual : ActivityTrigger.Scheduled,
                    toastPolicy: started.Manual ? ActivityToastPolicy.Always : ActivityToastPolicy.FailuresOnly);
                break;

            case CycleProgressEvent progress:
                _job?.Report(progress.Done, progress.Total, progress.Detail);
                break;

            case CycleCompletedEvent completed:
                _job?.Succeed(completed.Summary, _resultLink(), completed.IssuesSearched);
                EndJobIfOpen();
                break;

            case CycleFailedEvent failed:
                _job?.Fail(failed.Message);
                EndJobIfOpen();
                break;

            case DaemonAlertEvent alert:
                _activity.RaiseAlert(new ActivityAlert
                {
                    Severity = alert.Severity switch
                    {
                        DaemonAlertSeverity.Error => ActivityAlertSeverity.Error,
                        DaemonAlertSeverity.Warning => ActivityAlertSeverity.Warning,
                        _ => ActivityAlertSeverity.Info,
                    },
                    Title = alert.Title,
                    Detail = alert.Detail,
                    DedupeKey = alert.Key,
                    ActionLabel = "Open settings",
                    ActionLink = new ActivityLink(ActivityLinkKind.Preferences, "Acquisition"),
                });
                break;

            case NewReleasesEvent releases:
                _activity.RaiseAlert(new ActivityAlert
                {
                    Severity = ActivityAlertSeverity.Info,
                    Title = releases.Count == 1 ? "1 new release from a series you follow" : $"{releases.Count} new releases from series you follow",
                    Detail = string.Join(", ", releases.Labels) + (releases.Count > releases.Labels.Count ? $" and {releases.Count - releases.Labels.Count} more" : string.Empty),
                    DedupeKey = $"acquisition-new-releases-{releases.At.UtcTicks}",
                    ActionLabel = "Open Wanted",
                    ActionLink = new ActivityLink(ActivityLinkKind.WantedScreen),
                });
                _onWantedChanged?.Invoke();
                break;

            case IssueSnatchedEvent:
                _onWantedChanged?.Invoke();
                break;

            case DownloadProgressEvent progress:
                _onDownloadProgress?.Invoke(progress);
                _onWantedChanged?.Invoke();
                break;

            case DownloadsChangedEvent downloads:
                if (downloads.Active > 0)
                {
                    _downloadJob ??= _activity.StartJob(ActivityJobKind.Acquisition, "Downloading comics", cancellable: false, trigger: ActivityTrigger.Scheduled);
                    _downloadJob.Report((int)Math.Round(downloads.AverageProgress * 100), 100, downloads.Detail);
                }
                else if (_downloadJob is not null)
                {
                    var summary = _failedInRun == 0
                        ? $"{_importedInRun} comic{(_importedInRun == 1 ? "" : "s")} imported."
                        : $"{_importedInRun} imported, {_failedInRun} failed.";
                    _downloadJob.Succeed(summary, _resultLink(), _importedInRun, _failedInRun);
                    _downloadJob.Dispose();
                    _downloadJob = null;
                    _importedInRun = 0;
                    _failedInRun = 0;
                }

                _onWantedChanged?.Invoke();
                break;

            case IssueImportedEvent:
                _importedInRun++;
                _onWantedChanged?.Invoke();
                break;

            case IssueFailedEvent failed:
                _failedInRun++;
                _activity.RaiseAlert(new ActivityAlert
                {
                    Severity = ActivityAlertSeverity.Warning,
                    Title = $"Couldn't get {failed.Label}",
                    Detail = failed.Reason,
                    DedupeKey = $"acquisition-failed-{failed.WantedIssueId}",
                    ActionLabel = "Open Wanted",
                    ActionLink = new ActivityLink(ActivityLinkKind.WantedScreen),
                });
                _onWantedChanged?.Invoke();
                break;

            case IssueScrapeFailedEvent scrapeFailed:
                _activity.RaiseAlert(new ActivityAlert
                {
                    Severity = ActivityAlertSeverity.Warning,
                    Title = $"Couldn't add details to {scrapeFailed.Label}",
                    Detail = scrapeFailed.WillRetry ? $"{scrapeFailed.Reason} Paperbunkr will try again." : scrapeFailed.Reason,
                    DedupeKey = $"acquisition-scrape-failed-{scrapeFailed.WantedIssueId}",
                    ActionLabel = "Open Wanted",
                    ActionLink = new ActivityLink(ActivityLinkKind.WantedScreen),
                });
                _onWantedChanged?.Invoke();
                break;

            case IssueScrapedEvent scraped:
            {
                var stale = _activity.Alerts.FirstOrDefault(a => a.DedupeKey == $"acquisition-scrape-failed-{scraped.WantedIssueId}");
                if (stale is not null)
                {
                    _activity.DismissAlert(stale.Id);
                }

                _onWantedChanged?.Invoke();
                break;
            }

            case DaemonAlertClearedEvent cleared:
                var existing = _activity.Alerts.FirstOrDefault(a => a.DedupeKey == cleared.Key);
                if (existing is not null)
                {
                    _activity.DismissAlert(existing.Id);
                }

                break;
        }
    }

    private void EndJobIfOpen()
    {
        _job?.Dispose();
        _job = null;
    }

    public void Dispose()
    {
        _cts.Cancel();
        EndJobIfOpen();
        _downloadJob?.Dispose();
        _downloadJob = null;
        _cts.Dispose();
    }
}
