using System;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class WelcomeOverlayViewModel : ViewModelBase
{
    private readonly IFilePickerService _filePicker;
    private readonly Action _reloadFolderWatch;
    private readonly Action _openMigrationOverlay;
    private readonly Action _requestClose;
    private readonly Action _showWhatsNew;

    public WelcomeOverlayViewModel(IFilePickerService filePicker, Action reloadFolderWatch, Action openMigrationOverlay, Action requestClose, Action showWhatsNew)
    {
        _filePicker = filePicker;
        _reloadFolderWatch = reloadFolderWatch;
        _openMigrationOverlay = openMigrationOverlay;
        _requestClose = requestClose;
        _showWhatsNew = showWhatsNew;
    }

    public string WhatsNewLinkText => $"✨ What's new in {ReleaseVersion.DisplayString} →";

    [ObservableProperty]
    private bool _ceInstallDetected;

    [RelayCommand]
    private async Task AddComicFolder()
    {
        string? path = await _filePicker.PickFolderAsync("Add Comic Library Folder");
        if (path is null)
        {
            return;
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            if (!context.WatchedFolders.Any(w => w.Path == path))
            {
                context.WatchedFolders.Add(new WatchedFolder { Path = path });
                context.SaveChanges();
            }
        }

        _reloadFolderWatch();
        _requestClose();
    }

    [RelayCommand]
    private async Task AddBookFolder()
    {
        string? path = await _filePicker.PickFolderAsync("Add Book Folder");
        if (path is null)
        {
            return;
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            if (!context.BookFolders.Any(f => f.Path == path))
            {
                context.BookFolders.Add(new BookFolder { Path = path });
                context.SaveChanges();
            }
        }

        _requestClose();
    }

    [RelayCommand]
    private void ImportFromCe()
    {
        _openMigrationOverlay();
        _requestClose();
    }

    [RelayCommand]
    private void Skip() => _requestClose();

    [RelayCommand]
    private void ShowWhatsNew() => _showWhatsNew();
}
