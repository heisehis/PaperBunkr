using System;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Models;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class DetailTabs : UserControl
{
    private readonly FocusReclaimer _focus;
    private DetailTabsViewModel? _viewModel;

    public DetailTabs()
    {
        InitializeComponent();
        IssueListHeader.ColumnResized += (field, width) => _viewModel?.SetIssueColumnWidth(field, width);
        IssueListHeader.ColumnMoved += (field, target) => _viewModel?.MoveIssueColumn(field, target);
        _focus = new FocusReclaimer(this, () => _viewModel is { } vm && (vm.IsIssuesTab || vm.IsSpecialsTab), FocusFirstIssue);
        DataContextChanged += (_, _) => Subscribe();
        AttachedToVisualTree += (_, _) => _focus.Reclaim();
    }

    private void Subscribe()
    {
        if (_viewModel is { } old)
        {
            old.PropertyChanged -= OnViewModelPropertyChanged;
            old.IssueGroups.CollectionChanged -= OnIssuesChanged;
            old.Specials.CollectionChanged -= OnIssuesChanged;
        }

        _viewModel = DataContext as DetailTabsViewModel;
        if (_viewModel is { } vm)
        {
            vm.PropertyChanged += OnViewModelPropertyChanged;
            vm.IssueGroups.CollectionChanged += OnIssuesChanged;
            vm.Specials.CollectionChanged += OnIssuesChanged;
        }
    }

    private void OnIssuesChanged(object? sender, NotifyCollectionChangedEventArgs e) => _focus.ReclaimIfFocusWithinOrNowhere();

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(DetailTabsViewModel.ActiveTab) or nameof(DetailTabsViewModel.IssueViewMode))
        {
            _focus.ReclaimIfFocusLost();
        }
    }

    private void FocusFirstIssue()
    {
        var tiles = this.GetVisualDescendants().OfType<Control>()
            .Where(c => c.Focusable && c.DataContext is IssueCardSample && c.IsEffectivelyVisible && c.IsEffectivelyEnabled)
            .ToList();
        var target = tiles.FirstOrDefault(c => c.DataContext is IssueCardSample { IsSelected: true }) ?? tiles.FirstOrDefault();
        var scroller = this.FindAncestorOfType<ScrollViewer>();
        bool atTop = scroller is { Offset.Y: <= 0 };
        target?.Focus(NavigationMethod.Directional);
        if (atTop)
        {
            scroller!.Offset = default;
        }
        else
        {
            target?.BringIntoView();
        }
    }

    private void OnIssueTilePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (sender is not Control { DataContext: IssueCardSample issue } || DataContext is not DetailTabsViewModel viewModel)
        {
            return;
        }

        bool shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        bool ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);

        if (shift || ctrl)
        {
            viewModel.ToggleIssueSelection(issue, shift);
        }
        else
        {
            viewModel.FocusIssue(issue);
        }
    }

    private void OnTilePickClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: IssueCardSample issue } && DataContext is DetailTabsViewModel viewModel)
        {
            viewModel.ToggleIssueSelection(issue, isShiftHeld: false);
        }
    }

    private void OnTileReadClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: IssueCardSample issue } && DataContext is DetailTabsViewModel viewModel)
        {
            viewModel.OpenIssue(issue);
        }
    }

    private void OnTileMoreClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: IssueCardSample issue } button && DataContext is DetailTabsViewModel viewModel
            && viewModel.MenuFor(issue) is { Count: > 0 } entries)
        {
            ContextMenuHost.ShowMenu(button, entries);
        }
    }

    private void OnGroupClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control button && DataContext is DetailTabsViewModel viewModel)
        {
            ContextMenuHost.ShowMenu(button, viewModel.GroupMenu());
        }
    }

    private void OnSortClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control button && DataContext is DetailTabsViewModel viewModel)
        {
            ContextMenuHost.ShowMenu(button, viewModel.SortMenu());
        }
    }

    private void OnListOptionsClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is DetailTabsViewModel { ListLayouts: { } layouts })
        {
            layouts.ShowListOptionsCommand.Execute(null);
        }
    }

    private void OnIssueTileDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control { DataContext: IssueCardSample issue } && DataContext is DetailTabsViewModel viewModel)
        {
            viewModel.OpenIssue(issue);
        }
    }

    private void OnIssueTileKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled || !ReferenceEquals(e.Source, sender) || sender is not Control { DataContext: IssueCardSample issue } control || DataContext is not DetailTabsViewModel viewModel)
        {
            return;
        }

        bool shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        bool ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        if (e.Key == Key.Enter && !shift && !ctrl)
        {
            viewModel.OpenIssue(issue);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Space)
        {
            if (shift || ctrl)
            {
                viewModel.ToggleIssueSelection(issue, shift);
            }
            else
            {
                viewModel.FocusIssue(issue);
            }

            e.Handled = true;
            return;
        }

        Action<object>? extendSelection = null;
        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            extendSelection = target =>
            {
                if (target is IssueCardSample targetIssue)
                {
                    viewModel.ToggleIssueSelection(targetIssue, isShiftHeld: true);
                }
            };
        }

        if (control.FindAncestorOfType<ItemsControl>() is { } list && GridKeyboardNavigation.TryHandleArrowKey(list, control, e.Key, extendSelection))
        {
            e.Handled = true;
        }
    }
}
