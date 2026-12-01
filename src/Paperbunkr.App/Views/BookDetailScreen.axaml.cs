using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Paperbunkr.App.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.App.Services.Input;

namespace Paperbunkr.App.Views;

public partial class BookDetailScreen : UserControl
{
    private readonly FocusReclaimer _focus;
    private BookDetailScreenViewModel? _viewModel;

    private readonly AttachedInputRegistration _screenInput;

    public IInputService InputService
    {
        get => _screenInput.Service;
        set => _screenInput.Service = value;
    }

    public BookDetailScreen()
    {
        InitializeComponent();
        _screenInput = ScreenInput.Attach(this, InputScope.Detail, new Dictionary<string, Func<bool>>
        {
            [InputActionIds.DetailBack] = () => DataContext is BookDetailScreenViewModel vm && vm.GoBackCommand.CanExecute(null) && ScreenInput.Deferred(() => vm.GoBackCommand.Execute(null)),
            [InputActionIds.DetailContinue] = () => DataContext is BookDetailScreenViewModel vm && vm.ContinueCommand.CanExecute(null) && ScreenInput.Deferred(() => vm.ContinueCommand.Execute(null)),
            [InputActionIds.DetailEdit] = () => DataContext is BookDetailScreenViewModel vm && vm.EditCommand.CanExecute(null) && ScreenInput.Deferred(() => vm.EditCommand.Execute(null)),
        });
        DetailCosmetics.Attach(this);
        _focus = new FocusReclaimer(this, () => _viewModel is not null, FocusDefault);
        KeyDown += (_, e) => e.Handled = FocusReclaimer.TryMoveDirectionally(this, e);
        DataContextChanged += (_, _) => Subscribe();
        AttachedToVisualTree += (_, _) => _focus.Reclaim();
        DetailScroller.ScrollChanged += (_, _) => UpdateCompactBar();
    }

    private void UpdateCompactBar()
    {
        bool show = _viewModel is { IsBookMode: true } && Jacket.Bounds.Height > 0 && DetailScroller.Offset.Y > Jacket.Bounds.Height - 44;
        if (CompactBar.IsVisible != show)
        {
            CompactBar.IsVisible = show;
        }
    }

    private void Subscribe()
    {
        if (_viewModel is { } old)
        {
            old.PropertyChanged -= OnViewModelPropertyChanged;
            old.SeriesBooks.CollectionChanged -= OnContentChanged;
            old.Chapters.CollectionChanged -= OnContentChanged;
        }

        _viewModel = DataContext as BookDetailScreenViewModel;
        if (_viewModel is { } vm)
        {
            vm.PropertyChanged += OnViewModelPropertyChanged;
            vm.SeriesBooks.CollectionChanged += OnContentChanged;
            vm.Chapters.CollectionChanged += OnContentChanged;
        }
    }

    private void OnContentChanged(object? sender, NotifyCollectionChangedEventArgs e) => _focus.ReclaimIfFocusWithinOrNowhere();

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BookDetailScreenViewModel.Mode))
        {
            _focus.ReclaimIfFocusLost();
        }
    }

    private void OnRowKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is Visual row && FocusReclaimer.TryStepVertically(row, e))
        {
            e.Handled = true;
        }
    }

    private void FocusDefault() => FocusReclaimer.FocusFirstButton(this, b => !b.Classes.Contains("backLink"));

    private void OnCardKeyDown(object? sender, KeyEventArgs e)
    {
        var button = sender as Button
            ?? (sender as Control)?.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Classes.Contains("card"));
        if (button is not { DataContext: not null } || button.FindAncestorOfType<ItemsControl>() is not { } itemsControl)
        {
            return;
        }

        if (GridKeyboardNavigation.TryHandleArrowKey(itemsControl, button, e.Key))
        {
            e.Handled = true;
        }
    }
}
