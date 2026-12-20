using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.Services.Reader;
using Paperbunkr.App.Services.Reader.Store;

namespace Paperbunkr.App.ViewModels;

public sealed partial class QuickReaderViewModel : ObservableObject
{
    private static readonly TimeSpan ToastLifetime = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan TrackerDrainLimit = TimeSpan.FromSeconds(3);

    private readonly RecentReaderFiles _recent;
    private readonly DrainingTrackerSync _trackerSync = new();
    private DispatcherTimer? _toastTimer;
    private int _openGeneration;

    public QuickReaderViewModel(IInputService input, RecentReaderFiles? recent = null)
    {
        _recent = recent ?? new RecentReaderFiles();
        Reader = new ReaderScreenViewModel(() => CloseRequested?.Invoke(), input, new ReadingEventRecorder(), _trackerSync);
        Reader.ToastRequested += ShowToast;
        Reader.EnqueueMetadataWriteBack = MarkOwedWrite;
        Reader.EnableNextIssueStaging();
        Reader.LibraryActionCommand = new RelayCommand(() =>
        {
            if (FilePath is { } path)
            {
                LibraryRequested?.Invoke(path);
            }
        });
    }

    public ReaderScreenViewModel Reader { get; }

    public string? FilePath { get; private set; }

    public bool IsInLibrary { get; private set; }

    public event Action? CloseRequested;

    public event Action<string>? LibraryRequested;

    [ObservableProperty]
    private string _title = "Paperbunkr";

    [ObservableProperty]
    private string? _toastTitle;

    [ObservableProperty]
    private string? _toastMessage;

    [ObservableProperty]
    private bool _hasToast;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsUpgrading))]
    private string? _upgradeStatus;

    public bool IsUpgrading => UpgradeStatus is not null;

    public void ShowError(string title, string message) => ShowToast(new ToastRequest(title, message, ToastSeverity.Error));

    public void Open(string path, LibraryLookupResult? lookup = null)
    {
        path = Path.GetFullPath(path);
        lookup ??= LibraryLookup.Find(path);
        FilePath = path;
        Title = $"{Path.GetFileNameWithoutExtension(path)} - Paperbunkr";
        IsInLibrary = lookup.Outcome is LibraryLookupOutcome.Found or LibraryLookupOutcome.FoundSchemaMismatch;
        Reader.LibraryActionLabel = IsInLibrary ? "Open in library" : "Add to library";

        int generation = ++_openGeneration;
        if (lookup is { Outcome: LibraryLookupOutcome.Found, IssueId: { } issueId })
        {
            OpenLibraryBook(path, issueId, lookup, generation);
            return;
        }

        var store = new FileReaderStore(path, lookup.Settings, _recent, lookup.LastPageRead, lookup.Direction);
        Reader.Store = store;
        Reader.LoadIssue(store.OpenedId);
    }

    private void OpenLibraryBook(string path, int issueId, LibraryLookupResult lookup, int generation)
    {
        int? startPage = lookup.Settings?.OpenLastPage == false ? 0 : lookup.LastPageRead;
        var preview = new FileReaderStore(path, recent: _recent, startPage: startPage, startDirection: lookup.Direction, provisional: true,
            settings: lookup.Settings);
        Reader.Store = preview;
        Reader.LoadIssue(preview.OpenedId);
        int shownPage = Reader.CurrentPageNumber;

        var watch = System.Diagnostics.Stopwatch.StartNew();
        _ = Task.Run(() => LibraryReaderStore.Instance.Prepare(issueId)).ContinueWith(prepared => Dispatcher.UIThread.Post(() =>
        {
            if (generation != _openGeneration)
            {
                return;
            }

            if (prepared.Exception is { } failure)
            {
                DiagnosticsService.LogMilestone($"Library not ready: {failure.GetBaseException().Message}");
                ShowError("Couldn't reach your library", "You can keep reading; progress isn't being saved.");
                return;
            }

            AttachLibrary(issueId, shownPage);
            DiagnosticsService.LogMilestone($"Quick reader connected to the library after {watch.ElapsedMilliseconds}ms");
        }));
    }

    private void AttachLibrary(int issueId, int shownPage)
    {
        int page = Reader.CurrentPageNumber;
        int? turnedTo = page == shownPage ? null : page;
        Reader.Store = LibraryReaderStore.Instance;
        Reader.LoadIssue(issueId, startPage: turnedTo);
        if (turnedTo is int moved)
        {
            LibraryReaderStore.Instance.UpdateIssue(issueId, issue => issue.LastPageRead = moved);
        }
    }

    public async Task ShutdownAsync()
    {
        _openGeneration++;
        Reader.SuspendReading();
        await _trackerSync.DrainAsync(TrackerDrainLimit);
    }

    private void ShowToast(ToastRequest toast)
    {
        ToastTitle = toast.Title;
        ToastMessage = toast.Message;
        HasToast = true;
        if (_toastTimer is null)
        {
            _toastTimer = new DispatcherTimer { Interval = ToastLifetime };
            _toastTimer.Tick += (_, _) =>
            {
                _toastTimer.Stop();
                HasToast = false;
            };
        }

        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private static void MarkOwedWrite(int issueId)
    {
        using var context = PaperbunkrDb.CreateContext();
        if (context.Issues.Find(issueId) is { } issue)
        {
            issue.EmbeddedDirty = true;
            context.SaveChanges();
        }
    }

    private sealed class DrainingTrackerSync : ITrackerAutoSyncService
    {
        private readonly List<Task> _pending = new();
        private TrackerAutoSyncService? _inner;

        private TrackerAutoSyncService Inner => _inner ??= new TrackerAutoSyncService(new ActivityService(), new SilentToastHost());

        public event Action? RetryQueueChanged
        {
            add { }
            remove { }
        }

        public void Start()
        {
        }

        public void Stop()
        {
        }

        public IReadOnlyList<TrackerRetryQueueItem> GetRetryQueue() => Inner.GetRetryQueue();

        public Task RetryNowAsync(int retryId) => Inner.RetryNowAsync(retryId);

        public void DismissRetry(int retryId) => Inner.DismissRetry(retryId);

        public Task OnIssueFinishedInReaderAsync(int seriesId) => Track(Task.Run(() => Inner.OnIssueFinishedInReaderAsync(seriesId)));

        public Task OnIssuesMarkedReadAsync(IReadOnlyCollection<int> seriesIds) => Track(Task.Run(() => Inner.OnIssuesMarkedReadAsync(seriesIds)));

        public Task<TrackerPullResult> PullSeriesAsync(int seriesId) => Inner.PullSeriesAsync(seriesId);

        public Task DrainAsync(TimeSpan limit) => Task.WhenAny(Task.WhenAll(_pending), Task.Delay(limit));

        private Task Track(Task task)
        {
            _pending.Add(task);
            return task;
        }
    }

    private sealed class SilentToastHost : IToastHost
    {
        public void Show(ToastRequest toast)
        {
        }

        public void Close(ToastRequest toast)
        {
        }
    }
}
