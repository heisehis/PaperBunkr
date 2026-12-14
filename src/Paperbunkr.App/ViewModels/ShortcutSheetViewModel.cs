using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services.Input;

namespace Paperbunkr.App.ViewModels;

public sealed partial class ShortcutSheetViewModel : ObservableObject
{
    private readonly Func<IInputService> _service;
    private readonly Func<string> _screen;
    private readonly Func<string> _screenTitle;

    public ShortcutSheetViewModel(Func<IInputService> service, Func<string> screen, Func<string> screenTitle)
    {
        _service = service;
        _screen = screen;
        _screenTitle = screenTitle;
        CloseCommand = new RelayCommand(() => IsOpen = false);
    }

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private string _title = "Keyboard shortcuts";

    [ObservableProperty]
    private IReadOnlyList<ShortcutGroup> _groups = Array.Empty<ShortcutGroup>();

    public IRelayCommand CloseCommand { get; }

    public void Open()
    {
        string screenTitle = _screenTitle();
        Title = string.IsNullOrEmpty(screenTitle) ? "Keyboard shortcuts" : $"Keyboard shortcuts: {screenTitle}";
        Groups = ShortcutSheetBuilder.Build(_service(), _screen());
        IsOpen = true;
    }
}
