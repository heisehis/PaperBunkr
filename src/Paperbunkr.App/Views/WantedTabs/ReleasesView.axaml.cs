using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;

namespace Paperbunkr.App.Views.WantedTabs;

public partial class ReleasesView : UserControl
{
    public ReleasesView() => InitializeComponent();

    private void OnMenuButtonClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string name } && this.FindControl<Popup>(name) is { } popup)
        {
            popup.IsOpen = !popup.IsOpen;
        }
    }
}
