using Avalonia.Controls;
using Avalonia.Interactivity;
using Paperbunkr.App.Controls;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.ViewModels.LibraryActions;

namespace Paperbunkr.App.Views;

public partial class SelectionActionBar : UserControl
{
    public SelectionActionBar() => InitializeComponent();

    private void OnBarButtonClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: LibraryBarItem { Entry: { } entry } item } button || DataContext is not LibraryScreenViewModel vm)
        {
            return;
        }

        e.Handled = true;
        if (item.HasChildren && item.ActionId is { } actionId)
        {
            var children = actionId == LibraryBarItem.MoreId ? vm.BarOverflowEntries : vm.BuildBarMenu(actionId);
            if (children.Count > 0)
            {
                ContextMenuHost.ShowMenu(button, children);
            }

            return;
        }

        if (entry.Command is { } command && command.CanExecute(entry.CommandParameter))
        {
            var parameter = entry.CommandParameter;
            Avalonia.Threading.Dispatcher.UIThread.Post(() => command.Execute(parameter));
        }
    }
}
