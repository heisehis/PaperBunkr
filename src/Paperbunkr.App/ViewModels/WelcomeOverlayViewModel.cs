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

    public sealed partial class Look : ObservableObject
    {
        public Look(string key, string name, string effect, string surface, string ink, string accent, System.Windows.Input.ICommand apply)
        {
            Key = key;
            Name = name;
            Effect = effect;
            SurfaceColor = Avalonia.Media.Color.Parse(surface);
            InkColor = Avalonia.Media.Color.Parse(ink);
            AccentColor = Avalonia.Media.Color.Parse(accent);
            Apply = apply;
        }

        public string Key { get; }

        public string Name { get; }

        public string Effect { get; }

        public Avalonia.Media.Color SurfaceColor { get; }

        public Avalonia.Media.Color InkColor { get; }

        public Avalonia.Media.Color AccentColor { get; }

        public Avalonia.Media.IBrush Surface => new Avalonia.Media.Immutable.ImmutableSolidColorBrush(SurfaceColor);

        public Avalonia.Media.IBrush Accent => new Avalonia.Media.Immutable.ImmutableSolidColorBrush(AccentColor);

        public System.Windows.Input.ICommand Apply { get; }

        [ObservableProperty]
        private bool _isActive;
    }

    public IReadOnlyList<Look> Looks { get; }

    public Look ActiveLook => Looks.FirstOrDefault(l => l.Key == ActiveLookKey) ?? Looks[0];

    partial void OnActiveLookKeyChanged(string value)
    {
        foreach (var look in Looks)
        {
            look.IsActive = look.Key == value;
        }

        OnPropertyChanged(nameof(ActiveLook));
    }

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
            new Look("default", "Default", "welcome-cover", "#0F0D0B", "#F2EDE6", "#F7931E", Command("default")),
            new Look("newsprint:paper", "Newsprint", "ticker", "#ECE5D4", "#1C1A17", "#B3261E", Command("newsprint:paper")),
            new Look("arcade:dark", "Arcade", "arcade-grid", "#1A1033", "#F4ECFF", "#FF71CE", Command("arcade:dark")),
            new Look("blueprint:cyanotype", "Blueprint", "blueprint-draft", "#0C3A6B", "#E8F1FF", "#FFD54A", Command("blueprint:cyanotype")),
        };
        Looks[0].IsActive = true;
        _filePicker = filePicker;
        _reloadFolderWatch = reloadFolderWatch;
        _openMigrationOverlay = openMigrationOverlay;
        _requestClose = requestClose;
        _showWhatsNew = showWhatsNew;
    }

    public string WhatsNewLinkText => $"What's new in {ReleaseVersion.DisplayString}";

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
