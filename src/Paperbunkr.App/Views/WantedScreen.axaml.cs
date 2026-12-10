using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Paperbunkr.App.ViewModels;
using System.Collections.Generic;
using Paperbunkr.App.Services.Input;

namespace Paperbunkr.App.Views;

public partial class WantedScreen : UserControl
{
    private readonly FocusReclaimer _focus;

    private int? _lastRowIndex;

    private readonly AttachedInputRegistration _screenInput;

    public IInputService InputService
    {
        get => _screenInput.Service;
        set => _screenInput.Service = value;
    }

    public WantedScreen()
    {
        InitializeComponent();
        _screenInput = ScreenInput.Attach(this, InputScope.Wanted, new Dictionary<string, Func<bool>>
        {
            [InputActionIds.TabNext] = () => TabStrip.Step(this, 1),
            [InputActionIds.TabPrevious] = () => TabStrip.Step(this, -1),
            [InputActionIds.Refresh] = () => DataContext is WantedScreenViewModel vm && ScreenInput.Deferred(vm.RefreshFromInput),
        });
        _focus = new FocusReclaimer(this, () => DataContext is WantedScreenViewModel, FocusFallback);
        KeyDown += (_, e) => e.Handled = FocusReclaimer.TryMoveDirectionally(this, e);
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Source is Visual source && source.GetSelfAndVisualAncestors().OfType<ItemsControl>().Any(l => l.Classes.Contains("vlist")))
            {
                e.Handled = FocusReclaimer.TryMoveDirectionally(this, e);
            }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        DataContextChanged += OnDataContextChanged;
        AddHandler(GotFocusEvent, (_, _) =>
        {
            if (ActiveRowList() is { } list && VirtualizedFocus.FocusedIndex(list) is var index and >= 0)
            {
                _lastRowIndex = index;
            }
        });
        PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty && IsVisible)
            {
                _focus.Reclaim();
            }
        };
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _focus.Reclaim();
    }

    private ItemsControl? ActiveRowList() =>
        this.GetVisualDescendants().OfType<ItemsControl>()
            .FirstOrDefault(l => l.Classes.Contains("vlist") && l.IsEffectivelyVisible && l.ItemCount > 0);

    private void FocusFallback()
    {
        if (ActiveRowList() is { } list)
        {
            VirtualizedFocus.FocusIndex(list, _lastRowIndex ?? 0, 1);
            return;
        }

        FocusReclaimer.FocusFirstButton(this, b => b.Classes.Contains("tab") && b.Classes.Contains("active"));
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (DataContext is not WantedScreenViewModel vm)
        {
            return;
        }

        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(WantedScreenViewModel.ActiveTab))
            {
                _lastRowIndex = null;
                _focus.ReclaimIfFocusWithinOrNowhere();
            }
        };
        vm.QueueItems.CollectionChanged += (_, _) => _focus.ReclaimIfFocusWithinOrNowhere();
        vm.SeriesRows.CollectionChanged += (_, _) => _focus.ReclaimIfFocusWithinOrNowhere();
        vm.ReleaseDays.CollectionChanged += (_, _) => _focus.ReclaimIfFocusWithinOrNowhere();
    }
}
