using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Paperbunkr.App.Scraper;

public partial class ComicVineMatchReviewDialogView : UserControl
{
    public ComicVineMatchReviewDialogView()
    {
        InitializeComponent();

        SkipButton.AddHandler(PointerPressedEvent, OnSkipPointerPressed, RoutingStrategies.Tunnel);
        SkipButton.AddHandler(KeyDownEvent, OnSkipKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnSkipPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not ComicVineMatchReviewDialogViewModel vm)
        {
            return;
        }

        if (!e.GetCurrentPoint(SkipButton).Properties.IsLeftButtonPressed)
        {
            return;
        }

        bool permanently = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        e.Handled = true;

        Dispatcher.UIThread.Post(() =>
        {
            if (permanently)
            {
                vm.SkipPermanentlyCommand.Execute(null);
            }
            else
            {
                vm.SkipCommand.Execute(null);
            }
        });
    }

    private void OnSkipKeyDown(object? sender, KeyEventArgs e)
    {
        if ((e.Key is Key.Space or Key.Enter) && DataContext is ComicVineMatchReviewDialogViewModel vm)
        {
            e.Handled = true;
            Dispatcher.UIThread.Post(() => vm.SkipCommand.Execute(null));
        }
    }

    private void OnSkipPointerMoved(object? sender, PointerEventArgs e)
    {
        if (DataContext is ComicVineMatchReviewDialogViewModel vm)
        {
            vm.IsCtrlHeldOverSkip = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        }
    }

    private void OnSkipPointerExited(object? sender, PointerEventArgs e)
    {
        if (DataContext is ComicVineMatchReviewDialogViewModel vm)
        {
            vm.IsCtrlHeldOverSkip = false;
        }
    }
}
