using Avalonia.Controls;
using Avalonia.Input;

namespace Paperbunkr.App.Scraper;

public partial class ScrapePreviewDialogView : UserControl
{
    public ScrapePreviewDialogView()
    {
        InitializeComponent();

        Comics.AddHandler(KeyDownEvent, OnListKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space && DataContext is ScrapePreviewDialogViewModel vm)
        {
            vm.ToggleSelectedCommand.Execute(null);
            e.Handled = true;
        }
    }
}
