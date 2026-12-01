using System;
using System.ComponentModel;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Paperbunkr.App.Controls;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class LibraryPreviewPanel : UserControl
{

    private static readonly TimeSpan RapidWindow = TimeSpan.FromMilliseconds(180);

    private LibraryScreenViewModel? _vm;
    private DateTime _lastSwapUtc = DateTime.MinValue;

    public LibraryPreviewPanel()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => AttachViewModel();
    }

    private void AttachViewModel()
    {
        if (_vm is not null)
        {
            _vm.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _vm = DataContext as LibraryScreenViewModel;
        if (_vm is not null)
        {
            _vm.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(LibraryScreenViewModel.PreviewSeries)
            or nameof(LibraryScreenViewModel.PreviewIssue)
            or nameof(LibraryScreenViewModel.PreviewDrillIssue))
        {
            IssueChipPopup.IsOpen = false;
            FadeHeroes();
        }
    }

    private void ShowIssueChipPopup(object? sender)
    {
        if (sender is Control { DataContext: Models.PreviewIssueChip chip } anchor)
        {
            IssueChipPopup.IsOpen = false;
            IssueChipPopup.PlacementTarget = anchor;
            if (IssueChipPopup.Child is { } content)
            {
                content.DataContext = chip;
            }

            IssueChipPopup.IsOpen = true;
        }
    }

    private void HideIssueChipPopup(object? sender)
    {
        if (ReferenceEquals(IssueChipPopup.PlacementTarget, sender))
        {
            IssueChipPopup.IsOpen = false;
        }
    }

    private void OnIssueChipPointerEntered(object? sender, Avalonia.Input.PointerEventArgs e) => ShowIssueChipPopup(sender);

    private void OnIssueChipPointerExited(object? sender, Avalonia.Input.PointerEventArgs e) => HideIssueChipPopup(sender);

    private void OnIssueChipGotFocus(object? sender, RoutedEventArgs e) => ShowIssueChipPopup(sender);

    private void OnIssueChipLostFocus(object? sender, RoutedEventArgs e) => HideIssueChipPopup(sender);

    private void FadeHeroes()
    {
        var now = DateTime.UtcNow;
        bool rapid = now - _lastSwapUtc < RapidWindow;
        _lastSwapUtc = now;
        if (rapid || !Paperbunkr.App.Theming.Motion.MotionPolicy.AllowsMotion(Paperbunkr.App.Theming.Motion.MotionRole.Replace))
        {
            return;
        }

        foreach (var hero in new Control[] { SeriesHero, IssueHero })
        {
            hero.Transitions = null;
            hero.Opacity = 0;
            Dispatcher.UIThread.Post(() =>
            {
                hero.Transitions = new Transitions
                {
                    new DoubleTransition { Property = OpacityProperty, Duration = Controls.MotionTokens.GetFast(), Easing = new CubicEaseOut() },
                };
                hero.Opacity = 1;
            }, DispatcherPriority.Render);
        }
    }

    private void OnAddToCollectionClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control anchor && _vm is not null)
        {
            var entries = new LibraryContextMenuBuilder(_vm).BuildPreviewCollectionMenu(CurrentTarget());
            if (entries.Count > 0)
            {
                ContextMenuHost.ShowMenu(anchor, entries);
            }
        }
    }

    private void OnOverflowClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control anchor && _vm is not null)
        {
            var entries = new LibraryContextMenuBuilder(_vm).BuildPreviewOverflow(CurrentTarget());
            if (entries.Count > 0)
            {
                ContextMenuHost.ShowMenu(anchor, entries);
            }
        }
    }

    private object? CurrentTarget() =>
        _vm is null ? null : _vm.ShowIssuePreview ? _vm.ActivePreviewIssue : _vm.ShowSeriesPreview ? _vm.PreviewSeries : null;
}
