using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class ReaderScreen
{
    private void InitializeLongbox()
    {
        SidePanel.CompareChanged += OnCompareChanged;
        ShortcutScrim.PointerPressed += (_, e) =>
        {
            _viewModel?.ToggleShortcutListCommand.Execute(null);
            e.Handled = true;
        };
        PageCanvasControl.PropertyChanged += (_, e) =>
        {
            if (e.Property == PageCanvas.PanOffsetXProperty || e.Property == PageCanvas.PanOffsetYProperty
                || e.Property == PageCanvas.ZoomLevelProperty || e.Property == BoundsProperty)
            {
                ScheduleMiniMap();
            }
        };
    }

    private void OnLongboxPropertyChanged(string? name)
    {
        if (_viewModel is not { } vm)
        {
            return;
        }

        switch (name)
        {
            case nameof(ReaderScreenViewModel.PanelTab):
                if (!vm.IsPanelOpen)
                {
                    OnCompareChanged(false);
                    Dispatcher.UIThread.Post(() => PageCanvasControl.Focus());
                }

                break;
            case nameof(ReaderScreenViewModel.IsAllPagesOpen):
                Dispatcher.UIThread.Post(() =>
                {
                    if (vm.IsAllPagesOpen)
                    {
                        AllPages.FocusClose();
                    }
                    else
                    {
                        PageCanvasControl.Focus();
                    }
                });
                break;
            case nameof(ReaderScreenViewModel.IsShortcutListOpen):
                Dispatcher.UIThread.Post(() =>
                {
                    if (vm.IsShortcutListOpen)
                    {
                        ShortcutCloseButton.Focus(NavigationMethod.Tab);
                    }
                    else
                    {
                        PageCanvasControl.Focus();
                    }
                });
                break;
            case nameof(ReaderScreenViewModel.ZoomLevel):
            case nameof(ReaderScreenViewModel.EffectiveReadingMode):
                ScheduleMiniMap();
                break;
        }
    }

    private void OnCompareChanged(bool comparing)
    {
        if (_viewModel is not { } vm)
        {
            return;
        }

        PageCanvasControl.SetCurrentValue(PageCanvas.BrightnessProperty, comparing ? 0 : vm.Brightness);
        PageCanvasControl.SetCurrentValue(PageCanvas.ContrastProperty, comparing ? 0 : vm.Contrast);
        PageCanvasControl.SetCurrentValue(PageCanvas.SaturationProperty, comparing ? 0 : vm.Saturation);
        PageCanvasControl.SetCurrentValue(PageCanvas.GammaProperty, comparing ? 0 : vm.Gamma);
        PageCanvasControl.SetCurrentValue(PageCanvas.SharpenProperty, comparing ? 0 : vm.Sharpen);
        PageCanvasControl.SetCurrentValue(PageCanvas.WarmthProperty, comparing ? 0 : vm.Warmth);
    }

    private bool _miniMapPending;

    private void ScheduleMiniMap()
    {
        if (_miniMapPending || (!MiniMap.IsVisible && _viewModel is not { ZoomLevel: > 1.001 }))
        {
            return;
        }

        _miniMapPending = true;
        Dispatcher.UIThread.Post(
            () =>
            {
                _miniMapPending = false;
                UpdateMiniMap();
            },
            DispatcherPriority.Background);
    }

    private void UpdateMiniMap()
    {
        if (_viewModel is not { IsContinuousMode: false, IsGuidedView: false, CurrentPage: not null, ZoomLevel: > 1.001 } vm
            || vm.CurrentPageIndex < 0 || vm.CurrentPageIndex >= vm.Thumbnails.Count
            || vm.Thumbnails[vm.CurrentPageIndex].CoverImage is not { } thumbnail)
        {
            MiniMap.IsVisible = false;
            return;
        }

        var image = PageCanvasControl.GetCurrentImageBounds();
        var shown = image.Intersect(new Rect(PageCanvasControl.Bounds.Size));
        MiniMap.IsVisible = image.Width > 0 && image.Height > 0 && (shown.Width < image.Width - 1 || shown.Height < image.Height - 1);
        if (!MiniMap.IsVisible)
        {
            return;
        }

        double width = MiniMapCanvas.Width;
        double height = MiniMapCanvas.Height;
        if (!ReferenceEquals(MiniMapImage.Source, thumbnail))
        {
            MiniMapImage.Source = thumbnail;
            MiniMapImage.Height = height;
        }

        Canvas.SetLeft(MiniMapWindow, (shown.X - image.X) / image.Width * width);
        Canvas.SetTop(MiniMapWindow, (shown.Y - image.Y) / image.Height * height);
        MiniMapWindow.Width = shown.Width / image.Width * width;
        MiniMapWindow.Height = shown.Height / image.Height * height;
    }
}
