using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Timers;
using Paperbunkr.Data;
using Timer = System.Timers.Timer;

namespace Paperbunkr.App.Services;

public class LiveFolderWatchService : IDisposable
{
    private const int FileReadyMaxAttempts = 5;

    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private readonly LibraryFolderScanner _scanner;
    private readonly Action<string, string> _showToast;
    private readonly Action _onLibraryChanged;
    private readonly Action<int> _onFilesMissing;
    private readonly Action<IReadOnlyList<int>> _onFilesImported;
    private readonly TimeSpan _debounceWindow;
    private readonly TimeSpan _fileReadyRetryDelay;
    private readonly object _pendingLock = new();
    private readonly Dictionary<string, WatcherChangeTypes> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _flushGate = new(1, 1);
    private readonly Timer _debounceTimer;
    private readonly List<FileSystemWatcher> _watchers = new();
    private bool _disposed;

    public LiveFolderWatchService(Action<string, string> showToast, Action onLibraryChanged, Action<int>? onFilesMissing = null, Action<IReadOnlyList<int>>? onFilesImported = null)
        : this(PaperbunkrDb.CreateContext, new LibraryFolderScanner(), showToast, onLibraryChanged, TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(500), onFilesMissing, onFilesImported)
    {
    }

    internal LiveFolderWatchService(
        Func<PaperbunkrDbContext> contextFactory,
        LibraryFolderScanner scanner,
        Action<string, string> showToast,
        Action onLibraryChanged,
        TimeSpan debounceWindow,
        TimeSpan fileReadyRetryDelay,
        Action<int>? onFilesMissing = null,
        Action<IReadOnlyList<int>>? onFilesImported = null)
    {
        _contextFactory = contextFactory;
        _scanner = scanner;
        _showToast = showToast;
        _onLibraryChanged = onLibraryChanged;
        _onFilesMissing = onFilesMissing ?? (_ => { });
        _onFilesImported = onFilesImported ?? (_ => { });
        _debounceWindow = debounceWindow;
        _fileReadyRetryDelay = fileReadyRetryDelay;

        _debounceTimer = new Timer(_debounceWindow.TotalMilliseconds) { AutoReset = false };
        _debounceTimer.Elapsed += OnDebounceElapsed;
    }

    public void Start() => Reload();

    public void Reload()
    {
        StopWatchers();

        using var context = _contextFactory();
        foreach (var folder in context.WatchedFolders.Where(w => w.Watch).Select(w => w.Path).ToList())
        {
            TryAddWatcher(folder);
        }
    }

    private void TryAddWatcher(string path)
    {
        try
        {
            if (!Directory.Exists(path))
            {
                return;
            }

            var watcher = new FileSystemWatcher(path)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName,
            };
            watcher.Created += OnCreatedOrDeleted;
            watcher.Deleted += OnCreatedOrDeleted;
            watcher.Renamed += OnRenamed;
            watcher.EnableRaisingEvents = true;
            _watchers.Add(watcher);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
        }
    }

    private void StopWatchers()
    {
        foreach (var watcher in _watchers)
        {
            try
            {
                watcher.EnableRaisingEvents = false;
                watcher.Dispose();
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException)
            {
            }
        }

        _watchers.Clear();
    }

    private void OnCreatedOrDeleted(object? sender, FileSystemEventArgs e)
    {
        if (FileWriteBackCoordinator.IsSuppressed(e.FullPath))
        {
            return;
        }

        lock (_pendingLock)
        {
            _pending[e.FullPath] = e.ChangeType;
        }

        _debounceTimer.Stop();
        _debounceTimer.Start();
    }

    private void OnRenamed(object? sender, RenamedEventArgs e)
    {
        if (FileWriteBackCoordinator.IsSuppressed(e.OldFullPath) || FileWriteBackCoordinator.IsSuppressed(e.FullPath))
        {
            return;
        }

        try
        {
            using var context = _contextFactory();
            bool changed = false;

            if (Directory.Exists(e.FullPath))
            {
                var affected = context.Issues
                    .Where(i => i.FilePath != null)
                    .ToList()
                    .Where(i => i.FilePath!.StartsWith(e.OldFullPath, StringComparison.OrdinalIgnoreCase));

                foreach (var issue in affected)
                {
                    issue.FilePath = e.FullPath + issue.FilePath!.Substring(e.OldFullPath.Length);
                    issue.FileIsMissing = false;
                    issue.MissingAcknowledged = false;
                    changed = true;
                }
            }
            else
            {
                var issue = context.Issues.FirstOrDefault(i => i.FilePath == e.OldFullPath);
                if (issue is not null)
                {
                    issue.FilePath = e.FullPath;
                    issue.FileIsMissing = false;
                    issue.MissingAcknowledged = false;
                    changed = true;
                }
            }

            if (changed)
            {
                context.SaveChanges();
                _onLibraryChanged();
            }
        }
        catch (PathTooLongException)
        {
        }
    }

    private void OnDebounceElapsed(object? sender, ElapsedEventArgs e) => _ = FlushAsync();

    private async Task FlushAsync()
    {
        Dictionary<string, WatcherChangeTypes> batch;
        lock (_pendingLock)
        {
            if (_pending.Count == 0)
            {
                return;
            }

            batch = new Dictionary<string, WatcherChangeTypes>(_pending, StringComparer.OrdinalIgnoreCase);
            _pending.Clear();
        }

        await _flushGate.WaitAsync();
        try
        {
            var createdPaths = batch.Where(kv => kv.Value == WatcherChangeTypes.Created).Select(kv => kv.Key).ToList();
            var deletedPaths = batch.Where(kv => kv.Value == WatcherChangeTypes.Deleted).Select(kv => kv.Key).ToList();

            if (createdPaths.Count > 0)
            {
                await ImportCreatedFilesAsync(createdPaths);
            }

            if (deletedPaths.Count > 0)
            {
                MarkMissing(deletedPaths);
                _onLibraryChanged();
            }
        }
        finally
        {
            _flushGate.Release();
        }
    }

    private async Task ImportCreatedFilesAsync(List<string> createdPaths)
    {
        var readyFiles = await WaitForFilesReadyAsync(createdPaths);
        if (readyFiles.Count == 0)
        {
            return;
        }

        var result = await _scanner.ImportNewFilesAsync(readyFiles, new Progress<(int Done, int Total)>());
        if (result.IssuesAdded == 0)
        {
            return;
        }

        await new CoverThumbnailService(_contextFactory).GenerateAllAsync(new Progress<(int Done, int Total)>());

        _showToast(
            "New comics found",
            $"{result.IssuesAdded} new issue{(result.IssuesAdded == 1 ? "" : "s")} added across {result.SeriesTouched} series.");
        _onFilesImported(result.AddedIssueIds);
        _onLibraryChanged();
    }

    private async Task<List<string>> WaitForFilesReadyAsync(List<string> paths)
    {
        var ready = new List<string>();
        foreach (var path in paths)
        {
            for (int attempt = 0; attempt < FileReadyMaxAttempts; attempt++)
            {
                if (!File.Exists(path))
                {
                    break;
                }

                try
                {
                    using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                    ready.Add(path);
                    break;
                }
                catch (IOException)
                {
                    await Task.Delay(_fileReadyRetryDelay);
                }
            }
        }

        return ready;
    }

    private void MarkMissing(List<string> deletedPaths)
    {
        var pathSet = new HashSet<string>(deletedPaths, StringComparer.OrdinalIgnoreCase);

        using var context = _contextFactory();
        var issues = context.Issues
            .Where(i => i.FilePath != null && !i.FileIsMissing)
            .ToList()
            .Where(i => pathSet.Contains(i.FilePath!))
            .Where(i => !File.Exists(i.FilePath!) && !Directory.Exists(i.FilePath!))
            .ToList();

        if (issues.Count == 0)
        {
            return;
        }

        foreach (var issue in issues)
        {
            issue.FileIsMissing = true;
        }

        context.SaveChanges();
        _onFilesMissing(issues.Count);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _debounceTimer.Elapsed -= OnDebounceElapsed;
        _debounceTimer.Dispose();
        StopWatchers();
        _flushGate.Dispose();
    }
}
