using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Paperbunkr.App.Controls;

public static class PopupWheelContainment
{
    private static bool _installed;

    public static void Install()
    {
        if (_installed)
        {
            return;
        }

        _installed = true;
        InputElement.PointerWheelChangedEvent.AddClassHandler<OverlayPopupHost>(Contain, RoutingStrategies.Bubble);
        InputElement.PointerWheelChangedEvent.AddClassHandler<PopupRoot>(Contain, RoutingStrategies.Bubble);
    }

    private static void Contain(object? sender, PointerWheelEventArgs e) => e.Handled = true;
}
