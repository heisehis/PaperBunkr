using System;
using Avalonia;
using Avalonia.Controls;
using Paperbunkr.App.ViewModels;
using System.Collections.Generic;
using Paperbunkr.App.Services.Input;

namespace Paperbunkr.App.Views;

public partial class ContinuityScreen : UserControl
{
    private readonly FocusReclaimer _focus;

    private readonly AttachedInputRegistration _screenInput;

    public IInputService InputService
    {
        get => _screenInput.Service;
        set => _screenInput.Service = value;
    }

    public ContinuityScreen()
    {
        InitializeComponent();
        _screenInput = ScreenInput.Attach(this, InputScope.Continuity, new Dictionary<string, Func<bool>>
        {
            [InputActionIds.TabNext] = () => TabStrip.Step(this, 1),
            [InputActionIds.TabPrevious] = () => TabStrip.Step(this, -1),
            [InputActionIds.Refresh] = () => DataContext is ContinuityScreenViewModel vm && ScreenInput.Deferred(vm.RefreshSidebar),
            [InputActionIds.ContinuityToggleMapMaximize] = () => DataContext is ContinuityScreenViewModel vm && vm.ToggleMapMaximize(),
        });
        _focus = new FocusReclaimer(this, () => DataContext is ContinuityScreenViewModel,
            () => FocusReclaimer.FocusFirstButton(this, b => b.Classes.Contains("segToggle") && b.Classes.Contains("on")));
        KeyDown += (_, e) => e.Handled = FocusReclaimer.TryMoveDirectionally(this, e);
        DataContextChanged += OnDataContextChanged;
        PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty && IsVisible)
            {
                _focus.Reclaim();
            }
        };
    }

    public void FocusEntry() => _focus.Reclaim();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _focus.Reclaim();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (DataContext is not ContinuityScreenViewModel vm)
        {
            return;
        }

        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(ContinuityScreenViewModel.Page) or nameof(ContinuityScreenViewModel.DetailView))
            {
                _focus.ReclaimIfFocusWithinOrNowhere();
            }
        };
        vm.Timeline.Sections.CollectionChanged += (_, _) => _focus.ReclaimIfFocusWithinOrNowhere();
    }
}
