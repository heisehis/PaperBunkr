using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Paperbunkr.App.Scraper;

public partial class ScrapeReviewQueueDialogView : UserControl, Paperbunkr.App.Controls.IModalChrome
{
    public string? ModalTitle => "Waiting for review";

    public string? ModalSubtitle => null;

    public bool ModalShowClose => false;

    public bool ModalBodyScrolls => true;

    public object? TakeModalFooter() => null;

    public ScrapeReviewQueueDialogView()
    {
        InitializeComponent();

        SeriesList.AddHandler(KeyDownEvent, OnListKeyDown, RoutingStrategies.Tunnel);
        AttachedToVisualTree += (_, _) => SeriesList.Focus(NavigationMethod.Tab);
    }

    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not ScrapeReviewQueueDialogViewModel vm || vm.SelectedGroup is not { } group || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            vm.ReviewCommand.Execute(group);
            e.Handled = true;
        }
        else if (e.Key == Key.Delete)
        {
            vm.SkipCommand.Execute(group);
            e.Handled = true;
        }
        else if (e.Key == Key.Space)
        {
            group.IsTicked = !group.IsTicked;
            e.Handled = true;
        }
    }
}
