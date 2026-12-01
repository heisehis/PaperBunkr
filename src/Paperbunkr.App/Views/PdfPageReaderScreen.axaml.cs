using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class PdfPageReaderScreen : UserControl
{
    public PdfPageReaderScreen()
    {
        InitializeComponent();
        PageCanvasControl.LayoutUpdated += (_, _) => SyncPageEdges();
        PageCanvasControl.PropertyChanged += (_, e) =>
        {
            if (e.Property == PageCanvas.PageProperty || e.Property == PageCanvas.ZoomLevelProperty
                || e.Property == PageCanvas.PanOffsetXProperty || e.Property == PageCanvas.PanOffsetYProperty)
            {
                Dispatcher.UIThread.Post(SyncPageEdges, DispatcherPriority.Render);
            }
        };
    }

    private void SyncPageEdges()
    {
        var bounds = PageCanvasControl.GetCurrentImageBounds();
        var origin = PageCanvasControl.TranslatePoint(default, PageEdgesControl) ?? default;
        var rect = new Rect(bounds.X + origin.X, bounds.Y + origin.Y, bounds.Width, bounds.Height);
        if (PageEdgesControl.PageBounds != rect)
        {
            PageEdgesControl.PageBounds = rect;
        }
    }

    private void OnClusterPrevious(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (DataContext is PdfPageReaderScreenViewModel vm && vm.GoLeftCommand.CanExecute(null))
        {
            vm.GoLeftCommand.Execute(null);
        }
    }

    private void OnClusterNext(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (DataContext is PdfPageReaderScreenViewModel vm && vm.GoRightCommand.CanExecute(null))
        {
            vm.GoRightCommand.Execute(null);
        }
    }

    private void OnRegionCaptured(object? sender, Rect e)
    {
        if (DataContext is not PdfPageReaderScreenViewModel vm)
        {
            return;
        }

        var imageBounds = PageCanvasControl.GetCurrentImageBounds();
        if (imageBounds.Width <= 0 || imageBounds.Height <= 0)
        {
            return;
        }

        double x = Math.Clamp((e.X - imageBounds.X) / imageBounds.Width, 0, 1);
        double y = Math.Clamp((e.Y - imageBounds.Y) / imageBounds.Height, 0, 1);
        double width = Math.Clamp(e.Width / imageBounds.Width, 0, 1 - x);
        double height = Math.Clamp(e.Height / imageBounds.Height, 0, 1 - y);

        vm.CaptureRegion(new Rect(x, y, width, height));
    }

    private void OnCapturesScrimPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is PdfPageReaderScreenViewModel vm)
        {
            Dispatcher.UIThread.Post(() => vm.CloseCapturesCommand.Execute(null));
        }

        e.Handled = true;
    }

    private void OnFontThemeScrimPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is PdfPageReaderScreenViewModel vm)
        {
            Dispatcher.UIThread.Post(() => vm.CloseFontThemeCommand.Execute(null));
        }

        e.Handled = true;
    }
}
