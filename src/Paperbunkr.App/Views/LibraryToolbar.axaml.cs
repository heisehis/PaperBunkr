using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class LibraryToolbar : UserControl
{
    public const double CompactWidth = 1200;

    public const double SearchCollapseWidth = 900;

    public LibraryToolbar()
    {
        InitializeComponent();
        SizeChanged += (_, e) =>
        {
            bool compact = e.NewSize.Width < CompactWidth;
            FiltersLabel.IsVisible = !compact;
            ViewLabel.IsVisible = !compact;
            ScreenTitle.IsVisible = e.NewSize.Width >= SearchCollapseWidth;
            UpdateSearchCollapse();
        };
        SearchBox.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.TextProperty)
            {
                UpdateSearchCollapse();
            }
        };
    }

    public bool IsSearchCollapsed => SearchCollapsedButton.IsVisible;

    private void UpdateSearchCollapse()
    {
        bool collapse = !SearchBox.IsFocused && string.IsNullOrEmpty(SearchBox.Text);
        bool narrow = Bounds.Width > 0 && Bounds.Width < SearchCollapseWidth;
        CommandLabel.IsVisible = !narrow;
        CommandKey.IsVisible = !narrow;
        SearchCollapsedButton.IsVisible = collapse;
        LibrarySearchBoxContainer.IsVisible = !collapse;
    }

    private void ExpandSearch()
    {
        SearchCollapsedButton.IsVisible = false;
        LibrarySearchBoxContainer.IsVisible = true;
    }

    private void OnFilterViewClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (DataContext is LibraryScreenViewModel { IsMoreOpen: true } vm)
            {
                vm.ToggleMoreCommand.Execute(null);
            }

            FocusSearchBox();
        });

    private void OnMoreCollectionsClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        double end = ChipScroller.Extent.Width - ChipScroller.Viewport.Width;
        double next = ChipScroller.Offset.X >= end - 1 ? 0 : Math.Min(end, ChipScroller.Offset.X + 240);
        ChipScroller.Offset = new Vector(next, 0);
    }

    public event EventHandler? FocusGridRequested;

    public void FocusSearchBox()
    {
        ExpandSearch();
        SearchBox.Focus();
    }

    private void OnSearchBoxGotFocus(object? sender, FocusChangedEventArgs e)
    {
        (DataContext as LibraryScreenViewModel)?.OnSearchBoxGotFocus();
    }

    private void OnSearchBoxLostFocus(object? sender, FocusChangedEventArgs e)
    {
        (DataContext as LibraryScreenViewModel)?.OnSearchBoxLostFocus();
        UpdateSearchCollapse();
    }

    private static readonly IBrush PopupFadeMask = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Colors.Black, 0.82),
            new GradientStop(Colors.Transparent, 1.0),
        },
    }.ToImmutable();

    private void OnPopupScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (sender is not ScrollViewer scroller)
        {
            return;
        }

        bool moreBelow = scroller.Offset.Y + scroller.Viewport.Height < scroller.Extent.Height - 1;
        scroller.OpacityMask = moreBelow ? PopupFadeMask : null;
    }

    private void OnSearchBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not LibraryScreenViewModel vm)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Down:
                vm.MoveSuggestionSelection(1);
                e.Handled = true;
                break;
            case Key.Up:
                vm.MoveSuggestionSelection(-1);
                e.Handled = true;
                break;
            case Key.Enter:
                vm.CommitSearchBox();
                e.Handled = true;
                break;
            case Key.Escape:
                if (vm.SearchQuery.Length > 0)
                {
                    vm.SearchQuery = string.Empty;
                    FocusGridRequested?.Invoke(this, EventArgs.Empty);
                }
                else
                {
                    vm.CloseSuggestionsCommand.Execute(null);
                }

                e.Handled = true;
                break;
        }
    }
}
