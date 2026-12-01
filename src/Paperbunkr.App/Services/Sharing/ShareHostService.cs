using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.App.Models;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Sharing;
using Paperbunkr.Sharing;
using Paperbunkr.Sharing.Server;

namespace Paperbunkr.App.Services.Sharing;

public sealed class ShareHostService : IAsyncDisposable
{
    private readonly ShareSettingsStore _store;
    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private readonly IActivityService _activity;
    private readonly CertificateManager _certificates;
    private readonly Action<ShareServerOptions>? _configure;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private ShareServer? _server;
    private DbShareCatalogSource? _catalog;
    private ArchivePageSource? _pages;
    private IActivityJobHandle? _job;
    private Guid? _startFailureAlertId;
    private Paperbunkr.Sharing.Discovery.ShareDiscovery.Advertiser? _advertiser;

    public ShareHostService(
        ShareSettingsStore store,
        Func<PaperbunkrDbContext> contextFactory,
        IActivityService activity,
        string certificateDirectory,
        Action<ShareServerOptions>? configure = null)
    {
        _store = store;
        _contextFactory = contextFactory;
        _activity = activity;
        _certificates = new CertificateManager(certificateDirectory);
        _configure = configure;
        Settings = store.Load();
    }

    public ShareSettings Settings { get; private set; }

    public bool IsRunning => _server is not null;

    public int Port => _server?.Port ?? Settings.Port;

    public string? LastError { get; private set; }

    public int ConnectedClients => _server?.Sessions.ActiveCount ?? 0;

    public bool HasPassword => !string.IsNullOrEmpty(Settings.PasswordHash);

    public bool IsAdvertising => _advertiser?.IsAdvertising == true;

    public string CertificateFingerprint => _certificates.Fingerprint;

    public event Action? StateChanged;

    public async Task StartIfEnabledAsync()
    {
        if (Settings.Enabled)
        {
            await StartAsync().ConfigureAwait(false);
        }
    }

    public async Task StartAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            await StartCoreAsync().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task StopAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            await StopCoreAsync("Stopped sharing").ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAndApplyAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            _store.Save(Settings);
            _catalog?.Invalidate();

            if (_server is not null)
            {
                await StopCoreAsync("Restarting sharing", quiet: true).ConfigureAwait(false);
            }

            if (Settings.Enabled)
            {
                await StartCoreAsync().ConfigureAwait(false);
            }
            else
            {
                LastError = null;
                Notify();
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public void SetPassword(string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);
        Settings.PasswordHash = PasswordHasher.Hash(password);
        _store.Save(Settings);
        Notify();
    }

    public async Task RegenerateCertificateAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            bool wasRunning = _server is not null;
            if (wasRunning)
            {
                await StopCoreAsync("Restarting sharing", quiet: true).ConfigureAwait(false);
            }

            _certificates.Regenerate();

            if (wasRunning)
            {
                await StartCoreAsync().ConfigureAwait(false);
            }
            else
            {
                Notify();
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public void InvalidateCatalog() => _catalog?.Invalidate();

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
        _gate.Dispose();
    }

    private async Task StartCoreAsync()
    {
        if (_server is not null)
        {
            return;
        }

        if (!HasPassword)
        {
            Fail("Set a sharing password before turning sharing on.");
            return;
        }

        var options = new ShareServerOptions
        {
            Port = Settings.Port,
            BindAddress = IPAddress.Any,
            DisplayName = string.IsNullOrWhiteSpace(Settings.DisplayName) ? Environment.MachineName : Settings.DisplayName,
            InstanceId = Settings.InstanceId,
            PasswordHash = Settings.PasswordHash,
        };
        _configure?.Invoke(options);

        _catalog = new DbShareCatalogSource(_contextFactory, () => Settings.Scope);
        _pages = new ArchivePageSource(_contextFactory);
        var server = new ShareServer(options, _catalog, _pages, _certificates.GetOrCreate());
        server.Limiter.LockedOut += OnLockedOut;
        server.SessionStarted += _ => Notify();

        try
        {
            await server.StartAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            server.Limiter.LockedOut -= OnLockedOut;
            await server.DisposeAsync().ConfigureAwait(false);
            _pages.Dispose();
            _pages = null;
            _catalog = null;
            Fail($"Couldn't start sharing on port {Settings.Port}: {ex.Message}");
            return;
        }

        _server = server;
        LastError = null;
        _advertiser = new Paperbunkr.Sharing.Discovery.ShareDiscovery.Advertiser(options.InstanceId, options.DisplayName, server.Port);
        if (_startFailureAlertId is Guid stale)
        {
            _activity.DismissAlert(stale);
            _startFailureAlertId = null;
        }

        _job = _activity.StartJob(ActivityJobKind.Sharing, "Sharing library", cancellable: true, ActivityTrigger.Manual, ActivityToastPolicy.Never);
        _job.Begin();
        _job.Report($"Serving on port {server.Port}");
        _job.CancellationToken.Register(() => _ = StopAsync());
        Notify();
    }

    private async Task StopCoreAsync(string summary, bool quiet = false)
    {
        ShareServer? server = _server;
        if (server is null)
        {
            return;
        }

        _server = null;
        _advertiser?.Dispose();
        _advertiser = null;
        server.Limiter.LockedOut -= OnLockedOut;
        await server.DisposeAsync().ConfigureAwait(false);
        _pages?.Dispose();
        _pages = null;
        _catalog = null;

        IActivityJobHandle? job = _job;
        _job = null;
        job?.Succeed(summary);
        Notify();
    }

    private void OnLockedOut(string client)
    {
        _activity.RaiseAlert(new ActivityAlert
        {
            Severity = ActivityAlertSeverity.Warning,
            Title = "Repeated failed sign-ins to your shared library",
            Detail = $"{client} entered the wrong password several times and is locked out for a while. If that isn't someone you expect, change the sharing password.",
            ActionLabel = "Open Sharing",
            ActionLink = new ActivityLink(ActivityLinkKind.Preferences, "Sharing"),
            DedupeKey = $"sharing-lockout-{client}",
        });
    }

    private void Fail(string message)
    {
        LastError = message;
        var alert = new ActivityAlert
        {
            Severity = ActivityAlertSeverity.Error,
            Title = "Sharing didn't start",
            Detail = message,
            ActionLabel = "Open Sharing",
            ActionLink = new ActivityLink(ActivityLinkKind.Preferences, "Sharing"),
            DedupeKey = SharingAlertKey,
        };
        _startFailureAlertId = alert.Id;
        _activity.RaiseAlert(alert);
        Notify();
    }

    private const string SharingAlertKey = "sharing-start-failed";

    private void Notify() => StateChanged?.Invoke();
}
