using System;
using System.IO;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.ViewModels;

public partial class BackupRowViewModel : ViewModelBase
{
    private static readonly TimeSpan ConfirmWindow = TimeSpan.FromSeconds(3);

    private readonly Action<BackupRowViewModel> _onRestore;
    private DispatcherTimer? _confirmRevertTimer;

    public BackupRowViewModel(string filePath, Action<BackupRowViewModel> onRestore)
    {
        FilePath = filePath;
        FileName = Path.GetFileName(filePath);
        _onRestore = onRestore;

        DisplayDate = File.GetLastWriteTime(filePath).ToString("MMM d, yyyy — h:mm tt");
        DisplaySize = FormatBytes(new FileInfo(filePath).Length);
    }

    public string FilePath { get; }

    public string FileName { get; }

    public string DisplayDate { get; }

    public string DisplaySize { get; }

    [ObservableProperty]
    private string _restoreLabel = "Restore";

    [ObservableProperty]
    private bool _isArmed;

    [RelayCommand]
    private void Restore()
    {
        if (RestoreLabel == "Restore")
        {
            RestoreLabel = "Confirm restore?";
            IsArmed = true;
            _confirmRevertTimer?.Stop();
            _confirmRevertTimer = new DispatcherTimer { Interval = ConfirmWindow };
            _confirmRevertTimer.Tick += (_, _) => CancelPendingConfirm();
            _confirmRevertTimer.Start();
            return;
        }

        CancelPendingConfirm();
        _onRestore(this);
    }

    private void CancelPendingConfirm()
    {
        _confirmRevertTimer?.Stop();
        _confirmRevertTimer = null;
        RestoreLabel = "Restore";
        IsArmed = false;
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes <= 0)
        {
            return "0 MB";
        }

        double gb = bytes / 1024d / 1024d / 1024d;
        if (gb >= 1)
        {
            return $"{gb:0.0} GB";
        }

        double mb = bytes / 1024d / 1024d;
        return $"{mb:0} MB";
    }
}
