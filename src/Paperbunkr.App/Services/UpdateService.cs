using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using NetSparkleUpdater;
using NetSparkleUpdater.Enums;
using NetSparkleUpdater.Events;
using NetSparkleUpdater.SignatureVerifiers;

namespace Paperbunkr.App.Services;

public class UpdateService
{
    private const string AppcastUrl = "https://github.com/heisehis/PaperBunkr/releases/latest/download/appcast.xml";

    private const string PublicKey = "e/I/0elRAtWpiqhrkwEZTr0afc7TMwb3Z+cBHeTPc3k=";

    private readonly SparkleUpdater _sparkle = new(
        AppcastUrl,
        new Ed25519Checker(SecurityMode.Strict, PublicKey))
    {
        UIFactory = null,
        UserInteractionMode = UserInteractionMode.NotSilent,
        CheckServerFileName = false,
        TmpDownloadFilePath = Paperbunkr.Data.AppDataPaths.Combine("updates"),
    };

    private static void CloseApplication()
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.Shutdown();
            }
            else
            {
                Environment.Exit(0);
            }
        });
    }

    public Task<UpdateInfo> CheckForUpdatesAsync() => _sparkle.CheckForUpdatesQuietly();

    public async Task<string> DownloadUpdatesAsync(AppCastItem item, Action<int>? onProgress = null)
    {
        var downloadCompleted = new TaskCompletionSource<string>();

        void OnProgress(object sender, AppCastItem downloadingItem, ItemDownloadProgressEventArgs e) =>
            onProgress?.Invoke(e.ProgressPercentage);
        void OnFinished(AppCastItem finishedItem, string path) => downloadCompleted.TrySetResult(path);
        void OnError(AppCastItem erroredItem, string? path, Exception exception) => downloadCompleted.TrySetException(exception);

        _sparkle.DownloadMadeProgress += OnProgress;
        _sparkle.DownloadFinished += OnFinished;
        _sparkle.DownloadHadError += OnError;
        try
        {
            await _sparkle.InitAndBeginDownload(item);
            return await downloadCompleted.Task;
        }
        finally
        {
            _sparkle.DownloadMadeProgress -= OnProgress;
            _sparkle.DownloadFinished -= OnFinished;
            _sparkle.DownloadHadError -= OnError;
        }
    }

    public string? ApplyUpdatesAndRestart(AppCastItem item, string downloadPath)
    {
        if (!File.Exists(downloadPath))
        {
            return "The downloaded installer is missing. Check for updates again to re-download it.";
        }

        ValidationResult validation;
        try
        {
            validation = _sparkle.SignatureVerifier.VerifySignatureOfFile(item.DownloadSignature ?? string.Empty, downloadPath);
        }
        catch (Exception)
        {
            validation = ValidationResult.Invalid;
        }

        if (validation != ValidationResult.Valid)
        {
            return "The downloaded installer failed its signature check, so it wasn't run.";
        }

        try
        {
            Process.Start(new ProcessStartInfo(downloadPath, "/PAPERBUNKRUPDATE=1") { UseShellExecute = true });
        }
        catch (Win32Exception ex)
        {
            return $"The installer didn't start: {ex.Message}";
        }

        CloseApplication();
        return null;
    }
}
