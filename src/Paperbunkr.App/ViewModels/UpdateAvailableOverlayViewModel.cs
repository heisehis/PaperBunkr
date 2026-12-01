using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetSparkleUpdater;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.ViewModels;

public partial class UpdateAvailableOverlayViewModel : ViewModelBase
{
    private readonly Func<AppCastItem, Task> _onDownload;
    private readonly Action _requestClose;

    public UpdateAvailableOverlayViewModel(Func<AppCastItem, Task> onDownload, Action requestClose)
    {
        _onDownload = onDownload;
        _requestClose = requestClose;
    }

    [ObservableProperty]
    private AppCastItem? _info;

    public string VersionText => Info is null ? string.Empty : $"v{Info.Version}";

    public string? ReleaseNotesUrl => Info?.Version is { Length: > 0 } version ? ProjectLinks.ReleaseNotes(version) : null;

    public void Show(AppCastItem info)
    {
        Info = info;
        OnPropertyChanged(nameof(VersionText));
        OnPropertyChanged(nameof(ReleaseNotesUrl));
    }

    [RelayCommand]
    private void OpenReleaseNotes() => ExternalLinks.TryOpenWeb(ReleaseNotesUrl);

    [RelayCommand]
    private async Task Download()
    {
        if (Info is not null)
        {
            await _onDownload(Info);
        }

        _requestClose();
    }

    [RelayCommand]
    private void NotNow() => _requestClose();

    [ObservableProperty]
    private bool _dontCheckOnStartup;

    partial void OnDontCheckOnStartupChanged(bool value)
    {
        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();
        settings.CheckForUpdatesOnStartup = !value;
        context.SaveChanges();
    }
}
