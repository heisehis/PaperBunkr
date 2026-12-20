using System;
using System.Collections.Generic;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public enum ConnectionDialogKind
{
    OAuth,

    Token,

    Credential,

    CredentialWithClient,

    Prowlarr,

    QBittorrent,

    Gcd,

    TrackerBehavior,
}

public partial class ConnectionProviderRow : ObservableObject
{
    public required string Id { get; init; }

    public required string DisplayName { get; init; }

    public required ConnectionDialogKind Kind { get; init; }

    public bool RequiresClientSecret { get; init; }

    public required string PrimaryActionLabel { get; init; }

    public required string HelpText { get; init; }

    public ConnectionGroup Group { get; init; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status))]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    [NotifyPropertyChangedFor(nameof(StatusIsGood))]
    [NotifyPropertyChangedFor(nameof(StatusIsWarn))]
    [NotifyPropertyChangedFor(nameof(StatusIsError))]
    [NotifyPropertyChangedFor(nameof(NeedsAttention))]
    [NotifyPropertyChangedFor(nameof(CanDisconnect))]
    [NotifyPropertyChangedFor(nameof(ActionLabel))]
    private bool _isConnected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status))]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    [NotifyPropertyChangedFor(nameof(StatusIsGood))]
    [NotifyPropertyChangedFor(nameof(StatusIsWarn))]
    [NotifyPropertyChangedFor(nameof(StatusIsError))]
    [NotifyPropertyChangedFor(nameof(NeedsAttention))]
    [NotifyPropertyChangedFor(nameof(ActivityText))]
    [NotifyPropertyChangedFor(nameof(ActionLabel))]
    private ConnectionCheck? _lastCheck;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status))]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    [NotifyPropertyChangedFor(nameof(StatusIsGood))]
    private bool _isSyncing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    private string _infoText = string.Empty;

    [ObservableProperty]
    private bool _isSelected;

    public Paperbunkr.App.ViewModels.TwoStepConfirm? DisconnectConfirm { get; set; }

    public IReadOnlyList<string> Powers => Id switch
    {
        "ComicVine" => new[] { "Scrape", "Smart fill", "Wanted" },
        "Metron" => new[] { "Scrape", "Pull list", "Sync" },
        "Gcd" => new[] { "Continuity", "Events", "Dates" },
        "Prowlarr" => new[] { "Wanted", "Acquisition" },
        "qBittorrent" => new[] { "Downloads" },
        "TrackerBehavior" => new[] { "All trackers" },
        "MangaBaka" => new[] { "Progress", "Classify" },
        "MangaDex" => new[] { "Progress", "Chapter checks" },
        _ => new[] { "Progress" },
    };

    public string LimitText => Id switch
    {
        "ComicVine" => "200 requests an hour",
        "Metron" => "18 requests a minute",
        _ => string.Empty,
    };

    public bool HasLimit => LimitText.Length > 0;

    public string ActionLabel => Status switch
    {
        ConnectionStatus.NotSetUp => "Connect",
        ConnectionStatus.Expired or ConnectionStatus.Unreachable => "Fix",
        ConnectionStatus.Info => "Options",
        _ => "Manage",
    };

    public string UsedByLabel => Id switch
    {
        "ComicVine" or "Metron" => "Used by Scrape settings",
        "Prowlarr" or "qBittorrent" => "Used by Acquisition settings",
        "Gcd" => "Used by Library Health",
        _ => string.Empty,
    };

    public bool HasUsedBy => UsedByLabel.Length > 0;

    public bool IsAccount => Kind is not (ConnectionDialogKind.TrackerBehavior or ConnectionDialogKind.Gcd);

    public bool IsMetron => Id == "Metron";

    public bool IsVerseDB => Id == "VerseDB";

    public bool IsBrandTile => Kind != ConnectionDialogKind.TrackerBehavior;

    public ConnectionStatus Status => Kind == ConnectionDialogKind.TrackerBehavior
        ? ConnectionStatus.Info
        : ConnectionStatusResolver.Resolve(IsConnected, LastCheck, IsSyncing);

    public string StatusText
    {
        get
        {
            var status = Status;
            if (!string.IsNullOrEmpty(InfoText) && status is ConnectionStatus.Info or ConnectionStatus.NotSetUp or ConnectionStatus.Connected or ConnectionStatus.Syncing)
            {
                return InfoText;
            }

            return ConnectionStatusResolver.DefaultText(status);
        }
    }

    public bool StatusIsGood => Status is ConnectionStatus.Connected or ConnectionStatus.Syncing;

    public bool StatusIsWarn => Status == ConnectionStatus.Expired;

    public bool StatusIsError => Status == ConnectionStatus.Unreachable;

    public bool NeedsAttention => Status is ConnectionStatus.Expired or ConnectionStatus.Unreachable;

    public bool CanDisconnect => IsConnected && DisconnectCommand is not null;

    public string ActivityText
    {
        get
        {
            string age = ConnectionStatusResolver.AgeText(LastCheck?.CheckedUtc, DateTimeOffset.UtcNow);
            return string.IsNullOrWhiteSpace(LastCheck?.Detail) ? $"Last checked: {age}" : $"Last checked: {age} · {LastCheck!.Detail}";
        }
    }

    public void RefreshActivityText() => OnPropertyChanged(nameof(ActivityText));

    [ObservableProperty]
    private string _clientId = string.Empty;

    [ObservableProperty]
    private string _clientSecret = string.Empty;

    [ObservableProperty]
    private string _pastedValue = string.Empty;

    public string PasteWatermark { get; init; } = string.Empty;

    [ObservableProperty]
    private string _secretValue = string.Empty;

    [ObservableProperty]
    private string _username = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLoginFields))]
    private bool _isLegacyLoginExpanded;

    public bool ShowLoginFields => !IsMetron || IsLegacyLoginExpanded;

    [ObservableProperty]
    private string _testStatus = string.Empty;

    [RelayCommand]
    private void ToggleLegacyLogin() => IsLegacyLoginExpanded = !IsLegacyLoginExpanded;

    public ICommand? TestCommand { get; set; }

    public ICommand? ConnectCommand { get; set; }

    public ICommand? CompleteCommand { get; set; }

    public ICommand? SaveCommand { get; set; }

    public ICommand? PrimaryCommand { get; set; }

    public ICommand? DisconnectCommand
    {
        get => _disconnectCommand;
        set
        {
            _disconnectCommand = value;
            OnPropertyChanged(nameof(CanDisconnect));
        }
    }

    private ICommand? _disconnectCommand;

    public static List<ConnectionProviderRow> CreateSourceProviders() => new()
    {
        new()
        {
            Id = "ComicVine", DisplayName = "ComicVine", Group = ConnectionGroup.Metadata, Kind = ConnectionDialogKind.Token,
            PrimaryActionLabel = "Save", HelpText = "Get one free at comicvine.gamespot.com/api",
        },
        new()
        {
            Id = "Metron", DisplayName = "Metron", Group = ConnectionGroup.Metadata, Kind = ConnectionDialogKind.Credential,
            PrimaryActionLabel = "Save", HelpText = "Paste the API token from your account settings on metron.cloud.",
        },
        new()
        {
            Id = "VerseDB", DisplayName = "VerseDB", Group = ConnectionGroup.Metadata, Kind = ConnectionDialogKind.Token,
            PrimaryActionLabel = "Save", HelpText = "Create a personal API token at versedb.com with read:public and lookup:barcode abilities. Your token is stored encrypted.",
        },
    };

    public static List<ConnectionProviderRow> CreateDownloadProviders() => new()
    {
        new()
        {
            Id = "Prowlarr", DisplayName = "Prowlarr", Group = ConnectionGroup.Downloads, Kind = ConnectionDialogKind.Prowlarr,
            PrimaryActionLabel = "Save", HelpText = "Your own Prowlarr finds releases. Find the API key in Prowlarr under Settings → General; it is stored encrypted.",
        },
        new()
        {
            Id = "qBittorrent", DisplayName = "qBittorrent", Group = ConnectionGroup.Downloads, Kind = ConnectionDialogKind.QBittorrent,
            PrimaryActionLabel = "Save", HelpText = "Approved releases are sent here. Paperbunkr puts them in its own category and only ever touches torrents in it.",
        },
    };

    public static List<ConnectionProviderRow> CreateTrackerProviders() => new()
    {
        new()
        {
            Id = nameof(TrackingService.AniList), DisplayName = "AniList", Group = ConnectionGroup.Trackers, Kind = ConnectionDialogKind.OAuth,
            PrimaryActionLabel = "Connect", PasteWatermark = "Paste token here",
            HelpText = "Register your own app at anilist.co/settings/developer, then paste its Client ID.",
        },
        new()
        {
            Id = nameof(TrackingService.MyAnimeList), DisplayName = "MyAnimeList", Group = ConnectionGroup.Trackers, Kind = ConnectionDialogKind.OAuth,
            PrimaryActionLabel = "Connect", PasteWatermark = "Paste code here",
            HelpText = "Register your own app at myanimelist.net/apiconfig/create (needs manual approval), then paste its Client ID. The page after sign-in will fail to load - that's expected. Copy the \"code\" value from its address bar.",
        },
        new()
        {
            Id = nameof(TrackingService.Shikimori), DisplayName = "Shikimori", Group = ConnectionGroup.Trackers, Kind = ConnectionDialogKind.OAuth,
            RequiresClientSecret = true, PrimaryActionLabel = "Connect", PasteWatermark = "Paste code here",
            HelpText = "Register your own app at shikimori.one/oauth/applications, then paste its Client ID and Secret. Shikimori will show you a code to copy - paste it back here.",
        },
        new()
        {
            Id = nameof(TrackingService.Bangumi), DisplayName = "Bangumi", Group = ConnectionGroup.Trackers, Kind = ConnectionDialogKind.Token,
            PrimaryActionLabel = "Save",
            HelpText = "Generate a Personal Access Token at bgm.tv/dev/app, then paste it here - no browser sign-in needed.",
        },
        new()
        {
            Id = nameof(TrackingService.MangaBaka), DisplayName = "MangaBaka", Group = ConnectionGroup.Trackers, Kind = ConnectionDialogKind.Token,
            PrimaryActionLabel = "Save",
            HelpText = "Generate a Personal Access Token at mangabaka.org - My profile - Settings - API and Apps, then paste it here. The token has full access to your MangaBaka account - keep it private.",
        },
        new()
        {
            Id = nameof(TrackingService.MangaUpdates), DisplayName = "MangaUpdates", Group = ConnectionGroup.Trackers, Kind = ConnectionDialogKind.Credential,
            PrimaryActionLabel = "Connect",
            HelpText = "Sign in with your mangaupdates.com account. Your password is used once to connect and is never stored - only the session it returns is.",
        },
        new()
        {
            Id = nameof(TrackingService.Kitsu), DisplayName = "Kitsu", Group = ConnectionGroup.Trackers, Kind = ConnectionDialogKind.Credential,
            PrimaryActionLabel = "Connect",
            HelpText = "Sign in with your kitsu.app account. Your password is used once to connect and is never stored - only the session it returns is.",
        },
        new()
        {
            Id = nameof(TrackingService.MangaDex), DisplayName = "MangaDex", Group = ConnectionGroup.Trackers, Kind = ConnectionDialogKind.CredentialWithClient,
            PrimaryActionLabel = "Connect",
            HelpText = "Register a Personal Client at mangadex.org - Settings - API Clients, then paste its Client ID/Secret alongside your mangadex.org username and password. Your password is used once to connect and is never stored - only the session it returns is.",
        },
    };

    public static ConnectionProviderRow CreateGcdTile() => new()
    {
        Id = "Gcd", DisplayName = "Grand Comics DB", Group = ConnectionGroup.Metadata, Kind = ConnectionDialogKind.Gcd,
        PrimaryActionLabel = "Download",
        HelpText = "An optional download that links series which continue each other and orders story events by on-sale date. Nothing goes online until you press Download or Check for update.",
    };

    public static ConnectionProviderRow CreateBehaviorTile() => new()
    {
        Id = "TrackerBehavior", DisplayName = "Behavior", Group = ConnectionGroup.Trackers, Kind = ConnectionDialogKind.TrackerBehavior,
        PrimaryActionLabel = string.Empty,
        HelpText = "How tracker accounts are used. Each option is read fresh when it applies, so a change takes effect without a restart.",
    };
}
