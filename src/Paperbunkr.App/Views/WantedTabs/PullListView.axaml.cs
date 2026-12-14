using Avalonia.Controls;
using Avalonia.Controls.Primitives;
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

    private void OnMenuButtonClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string name } && this.FindControl<Popup>(name) is { } popup)
        {
            popup.IsOpen = !popup.IsOpen;
        }
    }
}
