using Microsoft.EntityFrameworkCore;
using Paperbunkr.Daemon.Clients;
using Paperbunkr.Daemon.Events;
using Paperbunkr.Daemon.Import;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Daemon.Services;

public sealed class DownloadTracker(
    Func<PaperbunkrDbContext> createContext,
    Func<PaperbunkrDbContext, IDownloadClient?> createClient,
    IImportProcessor? importer,
    IEventPublisher events)
{
    public const string ClientAlert = "acquisition-downloadclient";
    public const string ImportAlert = "acquisition-import";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private int _lastActive = -1;

    public bool HasPendingReport => _lastActive > 0;

    public bool HasActiveDownloads()
    {
        using var context = createContext();
        return context.WantedIssues.Any(w => w.Status == WantedIssueStatus.Snatched || w.Status == WantedIssueStatus.Downloading);
    }

    public async Task TickAsync(CancellationToken cancellationToken)
    {
        if (!await _gate.WaitAsync(0, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            await TickCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task TickCoreAsync(CancellationToken cancellationToken)
    {
        using var context = createContext();
        var active = context.WantedIssues
            .Include(w => w.WatchedSeries)
            .Where(w => (w.Status == WantedIssueStatus.Snatched || w.Status == WantedIssueStatus.Downloading) && w.TorrentHash != null)
            .ToList();

        if (active.Count == 0)
        {
            ReportActive(0, 0, null);
            return;
        }

        var client = createClient(context);
        if (client is null)
        {
            return;
        }

        IReadOnlyList<DownloadStatus> statuses;
        try
        {
            statuses = await client.GetStatusAsync(active.Select(w => w.TorrentHash!).ToList(), cancellationToken).ConfigureAwait(false);
        }
        catch (DownloadClientException ex)
        {
            events.Publish(new DaemonAlertEvent(ClientAlert, DaemonAlertSeverity.Warning, "qBittorrent couldn't be reached", ex.Message));
            return;
        }

        events.Publish(new DaemonAlertClearedEvent(ClientAlert));
        var byHash = statuses.ToDictionary(s => s.Hash, StringComparer.OrdinalIgnoreCase);

        int running = 0;
        double progressSum = 0;
        string? detail = null;

        foreach (var wanted in active)
        {
            cancellationToken.ThrowIfCancellationRequested();

            context.Entry(wanted).Reload();
            if (wanted.Status is not (WantedIssueStatus.Snatched or WantedIssueStatus.Downloading))
            {
                continue;
            }

            var label = $"{wanted.WatchedSeries?.Name} #{wanted.IssueNumber}";

            if (!byHash.TryGetValue(wanted.TorrentHash!, out var status))
            {
                Fail(context, wanted, label, "The torrent was removed from qBittorrent before it finished.", BlocklistReason.DownloadFailed);
                continue;
            }

            switch (status.State)
            {
                case DownloadState.Error:
                case DownloadState.Missing:
                    Fail(context, wanted, label, status.State == DownloadState.Missing ? "qBittorrent lost the downloaded files." : "qBittorrent reported an error for this download.", BlocklistReason.DownloadFailed);
                    break;

                case DownloadState.Completed:
                    await ImportAsync(context, client, wanted, label, status, cancellationToken).ConfigureAwait(false);
                    break;

                default:
                    wanted.Status = WantedIssueStatus.Downloading;
                    wanted.DownloadProgress = status.Progress;
                    context.SaveChanges();
                    running++;
                    progressSum += status.Progress;
                    detail = label;
                    events.Publish(new DownloadProgressEvent(wanted.Id, label, status.Progress, status.BytesPerSecond, status.Eta));
                    break;
            }
        }

        ReportActive(running, running == 0 ? 0 : progressSum / running, detail);
    }

    private async Task ImportAsync(PaperbunkrDbContext context, IDownloadClient client, WantedIssue wanted, string label, DownloadStatus status, CancellationToken cancellationToken)
    {
        wanted.DownloadProgress = 1;

        if (importer is null)
        {
            wanted.Status = WantedIssueStatus.Downloading;
            context.SaveChanges();
            return;
        }

        ImportOutcome outcome;
        try
        {
            var files = await client.GetFilesAsync(status.Hash, cancellationToken).ConfigureAwait(false);
            outcome = await importer.ImportAsync(wanted.Id, status, files, cancellationToken).ConfigureAwait(false);
        }
        catch (DownloadClientException ex)
        {
            events.Publish(new DaemonAlertEvent(ClientAlert, DaemonAlertSeverity.Warning, "qBittorrent couldn't be reached", ex.Message));
            return;
        }

        if (outcome.IsDeferred)
        {
            events.Publish(new DaemonAlertEvent(ImportAlert, DaemonAlertSeverity.Warning, "A finished download can't be imported yet", outcome.Failure));
            return;
        }

        events.Publish(new DaemonAlertClearedEvent(ImportAlert));

        if (!outcome.Success)
        {
            Fail(context, wanted, label, outcome.Failure ?? "Nothing usable was found in the download.", outcome.FailureReason ?? BlocklistReason.Unreadable);
            return;
        }

        if (outcome.Unmatched.Count > 0)
        {
            events.Publish(new DaemonAlertEvent($"{ImportAlert}-unmatched-{wanted.Id}", DaemonAlertSeverity.Info,
                $"{outcome.Unmatched.Count} file(s) in \"{status.Name}\" matched nothing you wanted", string.Join(", ", outcome.Unmatched.Take(3))));
        }

        if (outcome.RemoveTorrent)
        {
            try { await client.RemoveAsync(status.Hash, deleteFiles: true, cancellationToken).ConfigureAwait(false); }
            catch (DownloadClientException) {  }
        }

        context.Entry(wanted).Reload();
    }

    private void Fail(PaperbunkrDbContext context, WantedIssue wanted, string label, string reason, BlocklistReason blocklistReason)
    {
        BlocklistService.Add(context, wanted.GrabbedTitle ?? wanted.WatchedSeries?.Name ?? label, wanted.TorrentHash, blocklistReason, reason);
        wanted.Status = WantedIssueStatus.Failed;
        wanted.FailureReason = reason;
        wanted.DownloadProgress = null;
        context.SaveChanges();
        events.Publish(new IssueFailedEvent(wanted.Id, label, reason));
    }

    private void ReportActive(int active, double averageProgress, string? detail)
    {
        if (active == 0 && _lastActive <= 0)
        {
            _lastActive = 0;
            return;
        }

        _lastActive = active;
        events.Publish(new DownloadsChangedEvent(active, averageProgress, detail));
    }
}
