using Avalonia.Controls;
using Avalonia.Interactivity;
using Paperbunkr.App.Controls;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views.WantedTabs;

public partial class ThisWeekView : UserControl
{
    public ThisWeekView() => InitializeComponent();

    private void OnMoreClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: ReleaseRowViewModel row } button
            && DataContext is WantedScreenViewModel vm
            && vm.BuildContextMenu(row) is { Count: > 0 } entries)
        {
            ContextMenuHost.ShowMenu(button, entries);
        }
    }
}
