using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Paperbunkr.App.Scraper;

public partial class ComicVineIssueReviewDialogView : UserControl, Paperbunkr.App.Controls.IModalChrome
{
    public string? ModalTitle => "Which issue is this?";

    public string? ModalSubtitle => null;

    public bool ModalShowClose => false;

    public bool ModalBodyScrolls => true;

    public object? TakeModalFooter() => null;

    public ComicVineIssueReviewDialogView()
    {
        InitializeComponent();

        SkipButton.AddHandler(PointerPressedEvent, OnSkipPointerPressed, RoutingStrategies.Tunnel);
        SkipButton.AddHandler(KeyDownEvent, OnSkipKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnSkipPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not ComicVineIssueReviewDialogViewModel vm)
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
        if ((e.Key is Key.Space or Key.Enter) && DataContext is ComicVineIssueReviewDialogViewModel vm)
        {
            e.Handled = true;
            Dispatcher.UIThread.Post(() => vm.SkipCommand.Execute(null));
        }
    }

    private void OnSkipPointerMoved(object? sender, PointerEventArgs e)
    {
        if (DataContext is ComicVineIssueReviewDialogViewModel vm)
        {
            vm.IsCtrlHeldOverSkip = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        }
    }

    private void OnSkipPointerExited(object? sender, PointerEventArgs e)
    {
        if (DataContext is ComicVineIssueReviewDialogViewModel vm)
        {
            vm.IsCtrlHeldOverSkip = false;
        }
    }
}
