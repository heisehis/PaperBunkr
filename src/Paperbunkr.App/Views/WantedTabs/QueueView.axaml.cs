using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Paperbunkr.App.Controls;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views.WantedTabs;

public partial class QueueView : UserControl
{
    public QueueView() => InitializeComponent();

    private void OnMenuButtonClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string name } && this.FindControl<Popup>(name) is { } popup)
        {
            popup.IsOpen = !popup.IsOpen;
        }
    }

    private void OnGroupMoreClick(object? sender, RoutedEventArgs e) => ShowMenuFor(sender);

    private void OnIssueMoreClick(object? sender, RoutedEventArgs e) => ShowMenuFor(sender);

    private void ShowMenuFor(object? sender)
    {
        if (sender is Button { DataContext: { } row } button
            && DataContext is WantedScreenViewModel vm
            && vm.BuildContextMenu(row) is { Count: > 0 } entries)
        {
            ContextMenuHost.ShowMenu(button, entries);
        }
    }
}
