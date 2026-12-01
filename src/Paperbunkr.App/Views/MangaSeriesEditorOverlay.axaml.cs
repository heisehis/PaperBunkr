using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class MangaSeriesEditorOverlay : UserControl
{
    private readonly AttachedInputRegistration _screenInput;

    public IInputService InputService
    {
        get => _screenInput.Service;
        set => _screenInput.Service = value;
    }

    public MangaSeriesEditorOverlay()
    {
        InitializeComponent();
        KeyDown += (_, e) => e.Handled = FocusReclaimer.TryMoveDirectionally(this, e);
        _screenInput = ScreenInput.Attach(this, InputScope.Editor, new Dictionary<string, Func<bool>>
        {
            [InputActionIds.Save] = () => DataContext is MangaSeriesEditorViewModel vm && vm.SaveCommand.CanExecute(null) && ScreenInput.Deferred(() => vm.SaveCommand.Execute(null)),
            [InputActionIds.TabNext] = () => TabStrip.Step(this, 1),
            [InputActionIds.TabPrevious] = () => TabStrip.Step(this, -1),
        });
    }
}
