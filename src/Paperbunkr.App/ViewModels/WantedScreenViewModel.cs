using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentIcons.Common;
using Paperbunkr.Daemon.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public enum WantedTab
{
    ThisWeek,
    Releases,
    PullList,
    Queue,
}

public sealed partial class WantedScreenViewModel : ViewModelBase
{
    private readonly Func<PaperbunkrDbContext> _createContext;
    private readonly Func<CancellationToken, Task> _searchNow;
    private readonly Action<int> _openSeries;
    private readonly Action _openAcquisitionSettings;
    private readonly Func<ComicProvider, IComicVineClient> _createProvider;
    private readonly Func<string, Task> _copyToClipboard;
    private readonly GrabService _grab;
    private readonly Action<Action> _post;
    private readonly Func<DateTime> _today;
    private readonly Action<string, bool> _notify;
    private readonly Func<string, string, Task<bool>> _confirm;
    private readonly Func<DateTime, DateTime, CancellationToken, Task<bool>> _fetchReleases;
    private readonly Func<CancellationToken, Task> _refreshReleases;
    private readonly Action<int> _openIssue;
    private readonly Action<string?, string, string, Action<string>> _promptText;
    private readonly Func<DateTime> _utcNow;
    private readonly Action _openConnections;

    public WantedScreenViewModel(
        Func<PaperbunkrDbContext> createContext,
        Func<CancellationToken, Task> searchNow,
        Action<int> openSeries,
        Action openAcquisitionSettings,
        Func<string, Task> copyToClipboard,
        GrabService grab,
        Func<ComicProvider, IComicVineClient>? createProvider = null,
        Action<Action>? post = null,
        Func<DateTime>? today = null,
        Action<string, bool>? notify = null,
        Func<string, string, Task<bool>>? confirm = null,
        Func<DateTime, DateTime, CancellationToken, Task<bool>>? fetchReleases = null,
        Func<CancellationToken, Task>? refreshReleases = null,
        Action<int>? openIssue = null,
        Action<string?, string, string, Action<string>>? promptText = null,
        Func<DateTime>? utcNow = null,
        Action? openConnections = null)
    {
        _openConnections = openConnections ?? (() => { });
        _createContext = createContext;
        CatalogDownloads = new CatalogDownloadsViewModel(createContext);
        CatalogDownloads.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CatalogDownloadsViewModel.HasRows))
            {
                OnPropertyChanged(nameof(ShowQueueEmpty));
            }
        };
        _searchNow = searchNow;
        _openSeries = openSeries;
        _openAcquisitionSettings = openAcquisitionSettings;
        _copyToClipboard = copyToClipboard;
        _grab = grab;
        _createProvider = createProvider ?? (provider =>
        {
            using var context = createContext();
            return ComicProviderFactory.Create(context, provider)!;
        });
        _post = post ?? (action => Dispatcher.UIThread.Post(action));
        _today = today ?? (() => DateTime.Today);
        _notify = notify ?? ((_, _) => { });
        _confirm = confirm ?? ((_, _) => Task.FromResult(true));
        _fetchReleases = fetchReleases ?? ((_, _, _) => Task.FromResult(false));
        _refreshReleases = refreshReleases ?? (_ => Task.CompletedTask);
        _openIssue = openIssue ?? (_ => { });
        _promptText = promptText ?? ((_, _, _, _) => { });
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
        _releaseWeekStart = WeekStart(_today());
        _calendarMonth = new DateTime(_releaseWeekStart.AddDays(3).Year, _releaseWeekStart.AddDays(3).Month, 1);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsThisWeekTab), nameof(IsQueueTab), nameof(IsPullListTab), nameof(IsReleasesTab))]
    private WantedTab _activeTab = WantedTab.ThisWeek;

    public bool IsThisWeekTab => ActiveTab == WantedTab.ThisWeek;
    public CatalogDownloadsViewModel CatalogDownloads { get; }

    public bool ShowQueueEmpty => HasNoQueue && !CatalogDownloads.HasRows;

    public bool IsQueueTab => ActiveTab == WantedTab.Queue;
    public bool IsPullListTab => ActiveTab == WantedTab.PullList;
    public bool IsReleasesTab => ActiveTab == WantedTab.Releases;

    [RelayCommand] private void GoThisWeek() => ActiveTab = WantedTab.ThisWeek;
    [RelayCommand] private void GoQueue() => ActiveTab = WantedTab.Queue;
    [RelayCommand] private void GoPullList() => ActiveTab = WantedTab.PullList;
    [RelayCommand] private void GoReleases() => ActiveTab = WantedTab.Releases;

    [ObservableProperty] private bool _isEnabled;
    [ObservableProperty] private bool _hasComicVineKey;

    [ObservableProperty] private bool _hasDownloadClient;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(PrimaryActionText), nameof(StatusChipText))]
    private bool _isSearching;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(PrimaryActionText), nameof(PrimaryActionIcon), nameof(ShowDownloadHint), nameof(IsStatusWarn))]
    private bool _hasDownloadService;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(DownloadHintText))]
    private bool _isDownloadServiceConfigured;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowMetronCard), nameof(ShowThisWeekContent), nameof(StatusChipText), nameof(IsStatusBad), nameof(IsStatusWarn))]
    private bool _hasReleaseSource = true;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowDownloadHint), nameof(IsStatusWarn))]
    private bool _downloadHintDismissed = true;

    public bool ShowDownloadHint => !HasDownloadService && !DownloadHintDismissed;

    public string DownloadHintText => IsDownloadServiceConfigured
        ? "Searching for downloads is switched off, so wanted issues aren't fetched automatically."
        : "Connect a download service to fetch wanted issues automatically.";

    public bool ShowMetronCard => !HasReleaseSource;
    public bool ShowThisWeekContent => HasReleaseSource;

    public string PrimaryActionText => HasDownloadService
        ? (IsSearching ? "Searching…" : "Search now")
        : (IsSearching ? "Refreshing…" : "Refresh releases");

    public Symbol PrimaryActionIcon => HasDownloadService ? Symbol.Search : Symbol.ArrowClockwise;

    [RelayCommand]
    private void DismissDownloadHint()
    {
        DownloadHintDismissed = true;
        using var context = _createContext();
        context.GetOrCreateAppSettings().WantedDownloadHintDismissed = true;
        context.SaveChanges();
    }

    public void Refresh()
    {
        using var context = _createContext();
        var today = _today();

        var owned = WantedService.CloseOwnedDetailed(context);
        foreach (var finished in owned.InFlight)
        {
            string hash = finished.TorrentHash!;
            _ = Task.Run(async () =>
            {
                try
                {
                    await _grab.DiscardIfIncompleteAsync(hash, CancellationToken.None);
                }
                catch (Exception)
                {
                }
            });
        }

        if (owned.Closed.Count > 0)
        {
            Services.WantedNotices.RaiseAcquired(owned.Closed, refreshScreens: false);
        }

        var acquisition = context.GetOrCreateAcquisitionSettings();
        IsEnabled = acquisition.Enabled;
        HasComicVineKey = !string.IsNullOrEmpty(CredentialStore.Get(context, "ComicVine", CredentialKind.ApiKey));
        OnPropertyChanged(nameof(HasSeriesProviderCredentials));
        HasDownloadClient = !string.IsNullOrWhiteSpace(acquisition.QBittorrentUrl);
        IsDownloadServiceConfigured = AcquisitionReadiness.IsDownloadServiceConfigured(context);
        HasDownloadService = AcquisitionReadiness.HasDownloadService(context);
        HasReleaseSource = AcquisitionReadiness.HasReleaseSource(context);
        var appSettings = context.GetOrCreateAppSettings();
        if (HasDownloadService && appSettings.WantedDownloadHintDismissed)
        {
            appSettings.WantedDownloadHintDismissed = false;
            context.SaveChanges();
        }

        DownloadHintDismissed = appSettings.WantedDownloadHintDismissed;
        LoadMetronPullList(context);

        LoadQueue(context, today);
        LoadSeries(context);
        LoadReleases(context, today);
        LoadThisWeek(context, today);
        OnPropertyChanged(nameof(HasNoReleases));
    }

    [RelayCommand]
    private Task PrimaryActionAsync(CancellationToken cancellationToken) =>
        HasDownloadService ? SearchNowAsync(cancellationToken) : RefreshReleasesAsync(cancellationToken);

    [RelayCommand]
    private async Task RefreshReleasesAsync(CancellationToken cancellationToken)
    {
        IsSearching = true;
        try
        {
            await _refreshReleases(cancellationToken);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            IsSearching = false;
            Refresh();
        }
    }

    [RelayCommand]
    private async Task SearchNowAsync(CancellationToken cancellationToken)
    {
        IsSearching = true;
        try
        {
            await _searchNow(cancellationToken);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            IsSearching = false;
            Refresh();
        }
    }

    [RelayCommand]
    private void OpenAcquisitionSettings() => _openAcquisitionSettings();

    [RelayCommand]
    private void OpenConnections() => _openConnections();

    private void Notify(string message, bool isError)
    {
        if (!string.IsNullOrEmpty(message))
        {
            _notify(message, isError);
        }
    }

    private static void Fill<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();
        foreach (var item in items)
        {
            target.Add(item);
        }
    }

    private static void SyncList<T>(ObservableCollection<T> target, IReadOnlyList<T> desired) where T : class
    {
        var keep = new HashSet<T>(desired);
        for (int i = target.Count - 1; i >= 0; i--)
        {
            if (!keep.Contains(target[i]))
            {
                target.RemoveAt(i);
            }
        }

        for (int i = 0; i < desired.Count; i++)
        {
            if (i < target.Count && ReferenceEquals(target[i], desired[i]))
            {
                continue;
            }

            int at = -1;
            for (int j = i + 1; j < target.Count; j++)
            {
                if (ReferenceEquals(target[j], desired[i]))
                {
                    at = j;
                    break;
                }
            }

            if (at >= 0)
            {
                target.Move(at, i);
            }
            else
            {
                target.Insert(i, desired[i]);
            }
        }
    }
}
