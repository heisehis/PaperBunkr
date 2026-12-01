using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class CollectionPropertiesOverlay : UserControl
{
    public CollectionPropertiesOverlay()
    {
        InitializeComponent();
        CustomHexBox.AddHandler(KeyDownEvent, OnHexKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnHexKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not CollectionPropertiesScreenViewModel vm)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            vm.ApplyCustomAccentCommand.Execute(null);
            if (vm.CustomAccentError is null)
            {
                Dispatcher.UIThread.Post(() => vm.IsColorFlyoutOpen = false);
            }

            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            Dispatcher.UIThread.Post(() => vm.IsColorFlyoutOpen = false);
            e.Handled = true;
        }
    }
}
