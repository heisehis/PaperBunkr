using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Paperbunkr.App.Controls;

public static class PopupFit
{
    public const double EdgeMargin = 12;

    public const double MinHeight = 160;

    public static readonly AttachedProperty<bool> ToWindowProperty =
        AvaloniaProperty.RegisterAttached<Popup, bool>("ToWindow", typeof(PopupFit));

    static PopupFit()
    {
        ToWindowProperty.Changed.AddClassHandler<Popup>((popup, e) =>
        {
            popup.Opened -= OnOpened;
            if (e.NewValue is true)
            {
                popup.Opened += OnOpened;
            }
        });
    }

    public static bool GetToWindow(Popup popup) => popup.GetValue(ToWindowProperty);

    public static void SetToWindow(Popup popup, bool value) => popup.SetValue(ToWindowProperty, value);

    public static double AvailableHeight(double windowHeight, double anchorTop, double anchorBottom, double offset)
    {
        double below = windowHeight - anchorBottom - offset - EdgeMargin;
        double above = anchorTop - offset - EdgeMargin;
        return Math.Max(MinHeight, Math.Max(below, above));
    }

    private static void OnOpened(object? sender, EventArgs e)
    {
        if (sender is not Popup { Child: Layoutable child } popup
            || (popup.PlacementTarget ?? popup.Parent as Visual) is not Visual anchor
            || TopLevel.GetTopLevel(anchor) is not { } topLevel
            || anchor.TransformToVisual(topLevel) is not { } transform)
        {
            return;
        }

        Rect bounds = new Rect(anchor.Bounds.Size).TransformToAABB(transform);
        child.MaxHeight = AvailableHeight(topLevel.ClientSize.Height, bounds.Top, bounds.Bottom, popup.VerticalOffset);
    }
}
