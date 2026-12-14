using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class CastScreen : UserControl
{
    private readonly AttachedInputRegistration _input;

    public IInputService InputService { get => _input.Service; set => _input.Service = value; }

    public CastScreen()
    {
        InitializeComponent();
        _input = ScreenInput.Attach(this, InputScope.Cast, new Dictionary<string, Func<bool>>
        {
            [InputActionIds.Refresh] = () => DataContext is CastScreenViewModel vm && ScreenInput.Deferred(vm.Refresh),
            [InputActionIds.TabNext] = () => TabStrip.Step(this, 1),
            [InputActionIds.TabPrevious] = () => TabStrip.Step(this, -1),
            [InputActionIds.FocusSearch] = () => ScreenInput.Deferred(() => Dispatcher.UIThread.Post(() => SearchBox.Focus(NavigationMethod.Tab))),
            [InputActionIds.CastPin] = PinFocused,
        });
    }

    private bool PinFocused()
    {
        if (DataContext is not CastScreenViewModel vm || TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is not Control { DataContext: CastCard card }) return false;
        return ScreenInput.Deferred(() => vm.TogglePinCommand.Execute(card));
    }
}
