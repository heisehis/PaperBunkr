using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Paperbunkr.App.Controls;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views.WantedTabs;

public partial class ReleaseTile : UserControl
{
    public ReleaseTile() => InitializeComponent();

    private void OnMoreClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: ReleaseRowViewModel row } button
            && this.FindAncestorOfType<WantedScreen>()?.DataContext is WantedScreenViewModel vm
            && vm.BuildContextMenu(row) is { Count: > 0 } entries)
        {
            ContextMenuHost.ShowMenu(button, entries);
        }
    }
}
