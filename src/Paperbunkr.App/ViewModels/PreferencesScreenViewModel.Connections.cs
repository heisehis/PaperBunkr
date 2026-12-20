using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.ViewModels;

public partial class PreferencesScreenViewModel
{
    public static class MetronTabKeys
    {
        public const string Account = "account";
        public const string Sync = "sync";
        public const string Activity = "activity";
    }

    private ConnectionStatusStore _connectionStatusStore = new(ConnectionStatusStore.DefaultPath());
    private readonly ConnectionProviderRow _gcdTile = ConnectionProviderRow.CreateGcdTile();
    private readonly ConnectionProviderRow _behaviorTile = ConnectionProviderRow.CreateBehaviorTile();
    private DateTimeOffset? _lastLocalServiceCheckUtc;

    internal Func<DateTimeOffset> ConnectionClock { get; set; } = () => DateTimeOffset.UtcNow;

    internal void UseConnectionStatusStore(ConnectionStatusStore store) => _connectionStatusStore = store;

    public ObservableCollection<ConnectionProviderRow> MetadataTiles { get; private set; } = new();

    public ObservableCollection<ConnectionProviderRow> TrackerTiles { get; private set; } = new();

    public ObservableCollection<ConnectionProviderRow> DownloadTiles => DownloadProviderRows;

    public SettingsTabs MetronTabs { get; } = new(new SettingsTabItem[]
    {
        new(MetronTabKeys.Account, "Account"),
        new(MetronTabKeys.Sync, "Sync"),
        new(MetronTabKeys.Activity, "Activity"),
    });

    private IEnumerable<ConnectionProviderRow> AccountTiles => SourceProviderRows.Concat(TrackerProviderRows).Concat(DownloadProviderRows);

    private IEnumerable<ConnectionProviderRow> AllTiles => MetadataTiles.Concat(TrackerTiles).Concat(DownloadTiles);

    private void InitConnectionTiles()
    {
        MetadataTiles = new ObservableCollection<ConnectionProviderRow>(SourceProviderRows.Append(_gcdTile));
        TrackerTiles = new ObservableCollection<ConnectionProviderRow>(TrackerProviderRows.Append(_behaviorTile));

        foreach (var row in AllTiles)
        {
            row.PropertyChanged += OnTilePropertyChanged;
            if (row.DisconnectCommand is { } disconnect)
            {
                row.DisconnectConfirm = new TwoStepConfirm(() => disconnect.Execute(null), "Disconnect", "Confirm disconnect?");
            }
        }

        _behaviorTile.InfoText = "7 options";
        GcdData.PropertyChanged += (_, _) => RefreshInfoTiles();
        MetronSync.PropertyChanged += (_, _) => RefreshInfoTiles();
        MetronTabs.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SettingsTabs.SelectedKey))
            {
                RaiseConnectionPaneVisibility();
            }
        };

        RefreshInfoTiles();
    }

    private void LoadStoredChecks()
    {
        var stored = _connectionStatusStore.Load();
        foreach (var row in AccountTiles)
        {
            if (row.IsConnected && row.LastCheck is null && stored.TryGetValue(row.Id, out var check))
            {
                row.LastCheck = check;
            }
        }
    }

    private void RefreshInfoTiles()
    {
        if (GcdData is null || MetronSync is null)
        {
            return;
        }

        _gcdTile.IsConnected = GcdData.IsInstalled;
        _gcdTile.InfoText = GcdData.IsInstalled ? $"Data {GcdData.InstalledDumpDate}" : "Not downloaded";
        MetronRow.IsSyncing = MetronRow.IsConnected && MetronSync.IsEnabled;
    }

    private void OnTilePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is ConnectionProviderRow row && e.PropertyName == nameof(ConnectionProviderRow.IsConnected))
        {
            if (!row.IsConnected)
            {
                row.DisconnectConfirm?.Cancel();
                if (row.LastCheck is not null)
                {
                    row.LastCheck = null;
                    _connectionStatusStore.Remove(row.Id);
                }
            }
            else if (row.LastCheck is { Ok: false })
            {
                row.LastCheck = null;
                _connectionStatusStore.Remove(row.Id);
            }

            if (row.IsMetron)
            {
                RefreshInfoTiles();
            }
        }

        UpdateConnectionSummary();
    }

    public string ConnectionSummaryText
    {
        get
        {
            int total = AccountTiles.Count();
            int connected = AccountTiles.Count(r => r.IsConnected);
            return $"{connected} of {total} connected";
        }
    }

    public ConnectionProviderRow? AttentionRow => AccountTiles.FirstOrDefault(r => r.NeedsAttention);

    public bool HasAttention => AttentionRow is not null;

    public string AttentionTitle
    {
        get
        {
            int count = AccountTiles.Count(r => r.NeedsAttention);
            return count == 1 ? "1 needs attention" : $"{count} need attention";
        }
    }

    public string AttentionText
    {
        get
        {
            var row = AttentionRow;
            if (row is null)
            {
                return string.Empty;
            }

            string detail = string.IsNullOrWhiteSpace(row.LastCheck?.Detail) ? row.StatusText : row.LastCheck!.Detail!;
            return $"{row.DisplayName}: {detail}";
        }
    }

    private void UpdateConnectionSummary()
    {
        OnPropertyChanged(nameof(ConnectionSummaryText));
        OnPropertyChanged(nameof(AttentionRow));
        OnPropertyChanged(nameof(HasAttention));
        OnPropertyChanged(nameof(AttentionTitle));
        OnPropertyChanged(nameof(AttentionText));
    }

    [RelayCommand]
    private void OpenUsedBy(ConnectionProviderRow? row)
    {
        if (row is null)
        {
            return;
        }

        CloseConnectionDialog();
        ActiveSection = row.Id switch
        {
            "ComicVine" or "Metron" => PreferencesSection.OrganizeScrape,
            "Prowlarr" or "qBittorrent" => PreferencesSection.Acquisition,
            _ => PreferencesSection.Library,
        };
    }

    [RelayCommand]
    private async Task TestAllConnectionsAsync()
    {
        foreach (var row in AccountTiles.Where(r => r.Id is "Metron"))
        {
            await TestConnectionAsync(row);
        }

        if (Acquisition is not null)
        {
            await Acquisition.TestProwlarrCommand.ExecuteAsync(null);
            await Acquisition.TestQBittorrentCommand.ExecuteAsync(null);
        }
    }

    [RelayCommand]
    private void OpenAttentionRow()
    {
        if (AttentionRow is { } row)
        {
            OpenConnectionDialog(row);
        }
    }

    partial void OnSelectedConnectionProviderChanged(ConnectionProviderRow? oldValue, ConnectionProviderRow? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsSelected = false;
            oldValue.DisconnectConfirm?.Cancel();
        }

        if (newValue is not null)
        {
            newValue.IsSelected = true;
            newValue.RefreshActivityText();
            if (newValue.IsMetron)
            {
                MetronTabs.Select(MetronTabKeys.Account);
            }
        }

        RaiseConnectionPaneVisibility();
    }

    public bool IsMetronSelected => SelectedConnectionProvider?.IsMetron == true;

    public bool ShowCredentialBody => SelectedConnectionProvider is { Kind: ConnectionDialogKind.Credential } row
        && (!row.IsMetron || MetronTabs.SelectedKey == MetronTabKeys.Account);

    public bool ShowVerseDbSyncBody => SelectedConnectionProvider?.IsVerseDB == true;

    public bool ShowMetronSyncBody => IsMetronSelected && MetronTabs.SelectedKey == MetronTabKeys.Sync;

    public bool ShowMetronActivityBody => IsMetronSelected && MetronTabs.SelectedKey == MetronTabKeys.Activity;

    public bool ShowGcdBody => SelectedConnectionProvider?.Kind == ConnectionDialogKind.Gcd;

    public bool ShowBehaviorBody => SelectedConnectionProvider?.Kind == ConnectionDialogKind.TrackerBehavior;

    public bool ShowAccountActivity => SelectedConnectionProvider is { IsAccount: true, IsMetron: false };

    public bool ShowTestButton => SelectedConnectionProvider?.IsAccount == true;

    private void RaiseConnectionPaneVisibility()
    {
        OnPropertyChanged(nameof(IsMetronSelected));
        OnPropertyChanged(nameof(ShowCredentialBody));
        OnPropertyChanged(nameof(ShowMetronSyncBody));
        OnPropertyChanged(nameof(ShowVerseDbSyncBody));
        OnPropertyChanged(nameof(ShowMetronActivityBody));
        OnPropertyChanged(nameof(ShowGcdBody));
        OnPropertyChanged(nameof(ShowBehaviorBody));
        OnPropertyChanged(nameof(ShowAccountActivity));
        OnPropertyChanged(nameof(ShowTestButton));
    }

    private static readonly Regex AuthFailureWords = new(
        @"401|403|unauthori[sz]ed|forbidden|api key|password|credential|log ?in|sign ?in|token",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static ConnectionFailure ClassifyFailure(string? message) =>
        !string.IsNullOrWhiteSpace(message) && AuthFailureWords.IsMatch(message) ? ConnectionFailure.Auth : ConnectionFailure.Unreachable;

    [RelayCommand]
    private async Task TestConnectionAsync(ConnectionProviderRow? row)
    {
        row ??= SelectedConnectionProvider;
        if (row is null || !row.IsAccount)
        {
            return;
        }

        if (!row.IsConnected)
        {
            ConnectionDialogStatus = $"{row.DisplayName} is not set up yet, so there is nothing to test.";
            return;
        }

        switch (row.Kind)
        {
            case ConnectionDialogKind.Prowlarr:
                await RunLocalServiceTestAsync(row, Acquisition.TestProwlarrCommand);
                break;
            case ConnectionDialogKind.QBittorrent:
                await RunLocalServiceTestAsync(row, Acquisition.TestQBittorrentCommand);
                break;
            default:
                ConnectionDialogStatus = $"{row.DisplayName}'s sign-in is saved. This service has no read-only check, so it is verified the first time it is used.";
                break;
        }
    }

    private async Task RunLocalServiceTestAsync(ConnectionProviderRow row, IAsyncRelayCommand test)
    {
        await test.ExecuteAsync(null);

        bool ok = !Acquisition.HasErrorStatus;
        string detail = Acquisition.StatusMessage ?? string.Empty;
        var now = ConnectionClock();
        var check = ok ? ConnectionCheck.Success(now, detail) : ConnectionCheck.Failed(ClassifyFailure(detail), now, detail);

        row.LastCheck = check;
        _connectionStatusStore.Record(row.Id, check);
        ConnectionDialogStatus = detail;
    }

    private async Task CheckLocalServicesAsync()
    {
        var now = ConnectionClock();
        if (_lastLocalServiceCheckUtc is { } last && now - last < TimeSpan.FromMinutes(5))
        {
            return;
        }

        _lastLocalServiceCheckUtc = now;
        foreach (var row in DownloadProviderRows.Where(r => r.IsConnected).ToList())
        {
            try
            {
                await TestConnectionAsync(row);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                row.LastCheck = ConnectionCheck.Failed(ConnectionFailure.Unreachable, now, ex.Message);
            }
        }
    }

    private void RevealConnectionAnchor(string anchorKey)
    {
        switch (anchorKey)
        {
            case "connections.gcdData":
                OpenConnectionDialog(_gcdTile);
                break;
            case "connections.metronSync":
                OpenConnectionDialog(MetronRow);
                MetronTabs.Select(MetronTabKeys.Sync);
                break;
            case "connections.trackingBehavior":
                OpenConnectionDialog(_behaviorTile);
                break;
        }
    }
}
