using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class SmartMenuView : UserControl
{
    public SmartMenuView()
    {
        InitializeComponent();
        QueryBox.AddHandler(KeyDownEvent, OnQueryKeyDown, RoutingStrategies.Tunnel);
    }

    public void FocusFirst()
    {
        if (QueryBox.IsVisible)
        {
            QueryBox.Focus(NavigationMethod.Tab);
        }
        else
        {
            Rows.GetVisualDescendants().OfType<Button>().FirstOrDefault()?.Focus(NavigationMethod.Directional);
        }
    }

    private void OnQueryKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is SmartMenu menu)
        {
            menu.CommitCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Down)
        {
            Rows.GetVisualDescendants().OfType<Button>().FirstOrDefault()?.Focus(NavigationMethod.Directional);
            e.Handled = true;
        }
    }
}
