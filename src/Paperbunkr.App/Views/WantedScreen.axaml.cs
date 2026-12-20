using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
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
            [InputActionIds.FocusSearch] = FocusFind,
            [InputActionIds.WantedTabPrevious] = () => TabStrip.Step(this, -1),
            [InputActionIds.WantedTabNext] = () => TabStrip.Step(this, 1),
            [InputActionIds.WantedRequest] = () => TileAction(row => row.CanRequest, (vm, row) => vm.RequestReleaseCommand.Execute(row)),
            [InputActionIds.WantedFollow] = () => TileAction(row => row.CanFollow, (vm, row) => vm.FollowReleaseSeriesCommand.Execute(row)),
            [InputActionIds.WantedHide] = () => TileAction(row => row.CanHide, (vm, row) => vm.HideReleaseCommand.Execute(row)),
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
        SizeChanged += (_, e) => HeaderGrid.Classes.Set("narrow", e.NewSize.Width < 1000);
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

    private void OnMenuButtonClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (sender is Button { Tag: string name } && this.FindControl<Avalonia.Controls.Primitives.Popup>(name) is { } popup)
        {
            popup.IsOpen = !popup.IsOpen;
        }
    }

    private void OnMenuRowClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (sender is Control visual && visual.FindLogicalAncestorOfType<Avalonia.Controls.Primitives.Popup>() is { } popup)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() => popup.IsOpen = false);
        }
    }

    private bool TileAction(Func<ReleaseRowViewModel, bool> canDo, Action<WantedScreenViewModel, ReleaseRowViewModel> run)
    {
        if (DataContext is not WantedScreenViewModel vm || TileTarget() is not { } row || !canDo(row))
        {
            return false;
        }

        return ScreenInput.Deferred(() => run(vm, row));
    }

    private ReleaseRowViewModel? TileTarget()
    {
        if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is Visual focused
            && focused.GetSelfAndVisualAncestors().OfType<Avalonia.Controls.Control>().Select(c => c.DataContext).OfType<ReleaseRowViewModel>().FirstOrDefault() is { } fromFocus)
        {
            return fromFocus;
        }

        return this.GetVisualDescendants().OfType<Views.WantedTabs.ReleaseTile>().FirstOrDefault(t => t.IsPointerOver)?.DataContext as ReleaseRowViewModel;
    }

    private bool FocusFind()
    {
        if (ScreenInput.FocusTextBox(this, "WantedFindBox"))
        {
            return true;
        }

        if (this.FindControl<Avalonia.Controls.Primitives.Popup>("FindPopup") is not { } popup)
        {
            return false;
        }

        popup.IsOpen = true;
        Avalonia.Threading.Dispatcher.UIThread.Post(() => this.FindControl<TextBox>("FindPopupBox")?.Focus());
        return true;
    }
}
