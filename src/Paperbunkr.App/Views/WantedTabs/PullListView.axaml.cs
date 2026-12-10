using Avalonia.Controls;
using Avalonia.Interactivity;
using Paperbunkr.App.Controls;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views.WantedTabs;

public partial class PullListView : UserControl
{
    public PullListView() => InitializeComponent();

    private void OnMoreClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: WatchedSeriesRowViewModel row } button
            && DataContext is WantedScreenViewModel vm
            && vm.BuildContextMenu(row) is { Count: > 0 } entries)
        {
            ContextMenuHost.ShowMenu(button, entries);
        }
    }
}
