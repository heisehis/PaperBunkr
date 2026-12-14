using System;
using System.Collections.Generic;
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

    private readonly Action<string>? _applyLook;

    public sealed record Look(string Key, string Name, Avalonia.Media.IBrush Surface, Avalonia.Media.IBrush Accent, System.Windows.Input.ICommand Apply);

    public IReadOnlyList<Look> Looks { get; }

    private static Avalonia.Media.IBrush Brush(string hex) => new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(hex)).ToImmutable();

    [ObservableProperty]
    private string _activeLookKey = "default";

    [RelayCommand]
    private void ApplyLook(string? key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return;
        }

        ActiveLookKey = key;
        _applyLook?.Invoke(key);
    }

    public WelcomeOverlayViewModel(IFilePickerService filePicker, Action reloadFolderWatch, Action openMigrationOverlay, Action requestClose, Action showWhatsNew, Action<string>? applyLook = null)
    {
        _applyLook = applyLook;
        System.Windows.Input.ICommand Command(string key) => new RelayCommand(() => ApplyLook(key));
        Looks = new[]
        {
            new Look("default", "Default", Brush("#0F0D0B"), Brush("#F7931E"), Command("default")),
            new Look("newsprint:paper", "Newsprint", Brush("#ECE5D4"), Brush("#B3261E"), Command("newsprint:paper")),
            new Look("arcade:dark", "Arcade", Brush("#1A1033"), Brush("#FF71CE"), Command("arcade:dark")),
            new Look("blueprint:cyanotype", "Blueprint", Brush("#0C3A6B"), Brush("#FFD54A"), Command("blueprint:cyanotype")),
        };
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
