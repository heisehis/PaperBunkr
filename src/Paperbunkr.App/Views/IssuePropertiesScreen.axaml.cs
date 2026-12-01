using Avalonia.Controls;
using System;
using System.Collections.Generic;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class IssuePropertiesScreen : UserControl
{
    private readonly AttachedInputRegistration _screenInput;

    public IInputService InputService
    {
        get => _screenInput.Service;
        set => _screenInput.Service = value;
    }

    public IssuePropertiesScreen()
    {
        InitializeComponent();
        KeyDown += (_, e) => e.Handled = FocusReclaimer.TryMoveDirectionally(this, e);
        _screenInput = ScreenInput.Attach(this, InputScope.Editor, new Dictionary<string, Func<bool>>
        {
            [InputActionIds.Save] = () => DataContext is IssuePropertiesScreenViewModel vm && vm.SaveCommand.CanExecute(null) && ScreenInput.Deferred(() => vm.SaveCommand.Execute(null)),
            [InputActionIds.TabNext] = () => TabStrip.Step(this, 1),
            [InputActionIds.TabPrevious] = () => TabStrip.Step(this, -1),
        });
    }
}
