using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services.Opds;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public sealed partial class CatalogDownloadRow : ObservableObject
{
    public CatalogDownloadRow(int id) => Id = id;

    public int Id { get; }

    [ObservableProperty] private string _title = string.Empty;
    [ObservableProperty] private string _catalog = string.Empty;
    [ObservableProperty] private string _statusText = string.Empty;
    [ObservableProperty] private double _percent;
    [ObservableProperty] private bool _showProgress;
    [ObservableProperty] private bool _canPause;
    [ObservableProperty] private bool _canResume;
    [ObservableProperty] private bool _canRetry;
    [ObservableProperty] private bool _canCancel;
}

public sealed partial class CatalogDownloadsViewModel : ObservableObject
{
    private readonly Func<PaperbunkrDbContext> _createContext;
    private readonly Action<Action> _post;
    private OpdsDownloadQueue? _queue;

    public CatalogDownloadsViewModel(Func<PaperbunkrDbContext> createContext, Action<Action>? post = null)
    {
        _createContext = createContext;
        _post = post ?? (action => Dispatcher.UIThread.Post(action));
    }

    public ObservableCollection<CatalogDownloadRow> Rows { get; } = new();

    private int _failedSeen;

    public Action? Browse { get; set; }

    public bool HasRows => Rows.Count > 0;

    [ObservableProperty] private string _summary = "Nothing downloading from your catalogs.";
    [ObservableProperty] private bool _hasFinished;

    [ObservableProperty] private bool _isExpanded;

    [RelayCommand]
    private void ToggleExpanded() => IsExpanded = !IsExpanded;

    public void Attach(OpdsDownloadQueue queue)
    {
        if (_queue is not null)
        {
            _queue.Changed -= OnQueueChanged;
            _queue.Progress -= OnQueueProgress;
        }

        _queue = queue;
        queue.Changed += OnQueueChanged;
        queue.Progress += OnQueueProgress;
        Refresh();
    }

    public void Refresh()
    {
        if (_queue is null)
        {
            return;
        }

        var jobs = _queue.List();
        Dictionary<int, string> catalogs;
        using (var context = _createContext())
        {
            catalogs = context.OpdsCatalogs.ToDictionary(c => c.Id, c => c.Name);
        }

        var known = Rows.ToDictionary(r => r.Id);
        for (int i = 0; i < jobs.Count; i++)
        {
            var job = jobs[i];
            var row = known.TryGetValue(job.Id, out var existing) ? existing : new CatalogDownloadRow(job.Id);
            Apply(row, job, catalogs.TryGetValue(job.CatalogId, out var name) ? name : "Removed catalog");
            int at = Rows.IndexOf(row);
            if (at < 0)
            {
                Rows.Insert(i, row);
            }
            else if (at != i)
            {
                Rows.Move(at, i);
            }
        }

        while (Rows.Count > jobs.Count)
        {
            Rows.RemoveAt(Rows.Count - 1);
        }

        int waiting = jobs.Count(j => j.Status is OpdsDownloadJobStatus.Queued or OpdsDownloadJobStatus.Running);
        int failed = jobs.Count(j => j.Status == OpdsDownloadJobStatus.Failed);
        Summary = jobs.Count == 0 ? "Nothing downloading from your catalogs."
            : string.Join(" · ", new[]
            {
                waiting > 0 ? $"{waiting} to go" : null,
                failed > 0 ? $"{failed} failed" : null,
                waiting == 0 && failed == 0 ? $"{jobs.Count} in the list" : null,
            }.Where(s => s is not null));
        HasFinished = jobs.Any(j => j.Status is OpdsDownloadJobStatus.Done or OpdsDownloadJobStatus.Cancelled);
        if (failed > _failedSeen)
        {
            IsExpanded = true;
        }

        _failedSeen = failed;
        OnPropertyChanged(nameof(HasRows));
    }

    private static void Apply(CatalogDownloadRow row, OpdsDownloadJob job, string catalog)
    {
        row.Title = job.Title;
        row.Catalog = catalog;
        row.Percent = job.BytesTotal is long total && total > 0 ? job.BytesDone * 100.0 / total : 0;
        row.ShowProgress = job.Status is OpdsDownloadJobStatus.Running or OpdsDownloadJobStatus.Paused;
        row.CanPause = job.Status is OpdsDownloadJobStatus.Queued or OpdsDownloadJobStatus.Running;
        row.CanResume = job.Status == OpdsDownloadJobStatus.Paused;
        row.CanRetry = job.Status == OpdsDownloadJobStatus.Failed;
        row.CanCancel = job.Status is not (OpdsDownloadJobStatus.Done or OpdsDownloadJobStatus.Cancelled);
        row.StatusText = job.Status switch
        {
            OpdsDownloadJobStatus.Running => "Downloading",
            OpdsDownloadJobStatus.Queued => job.Error is null ? "Waiting" : $"Trying again soon. {job.Error}",
            OpdsDownloadJobStatus.Paused => "Paused",
            OpdsDownloadJobStatus.Failed => job.Error ?? "Failed",
            OpdsDownloadJobStatus.Done => "In your library",
            _ => "Cancelled",
        };
    }

    private void OnQueueChanged(object? sender, EventArgs e) => _post(Refresh);

    private void OnQueueProgress(object? sender, OpdsJobProgress progress) => _post(() =>
    {
        var row = Rows.FirstOrDefault(r => r.Id == progress.JobId);
        if (row is not null && progress.Total is long total && total > 0)
        {
            row.ShowProgress = true;
            row.Percent = progress.Done * 100.0 / total;
        }
    });

    [RelayCommand]
    private void Pause(CatalogDownloadRow row) => _queue?.Pause(row.Id);

    [RelayCommand]
    private void Resume(CatalogDownloadRow row) => _queue?.Resume(row.Id);

    [RelayCommand]
    private void Retry(CatalogDownloadRow row) => _queue?.Retry(row.Id);

    [RelayCommand]
    private void Cancel(CatalogDownloadRow row) => _queue?.Cancel(row.Id);

    [RelayCommand]
    private void ClearFinished() => _queue?.ClearFinished();

    [RelayCommand]
    private void BrowseCatalogs() => Browse?.Invoke();
}
