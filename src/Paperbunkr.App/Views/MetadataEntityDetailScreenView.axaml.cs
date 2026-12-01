using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class MetadataEntityDetailScreenView : UserControl
{
    private readonly AttachedInputRegistration _input;
    public IInputService InputService { get => _input.Service; set => _input.Service = value; }

    public MetadataEntityDetailScreenView()
    {
        InitializeComponent();
        _input = ScreenInput.Attach(this, InputScope.Detail, new Dictionary<string, Func<bool>>
        {
            [InputActionIds.Refresh] = () => DataContext is MetadataEntityDetailScreenViewModel vm && !vm.IsLoading && ScreenInput.Deferred(vm.Refresh),
            [InputActionIds.TabNext] = () => TabStrip.Step(this, 1),
            [InputActionIds.TabPrevious] = () => TabStrip.Step(this, -1),
        });
    }

    private void OnChangeImage(object? sender, RoutedEventArgs e) => Dispatcher.UIThread.Post(() => Avalonia.Controls.Primitives.FlyoutBase.ShowAttachedFlyout(ManageButton));
}
