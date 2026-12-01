using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;

namespace Paperbunkr.App.Controls;

public static class PopupMotion
{
    public static readonly AttachedProperty<bool> EnterProperty =
        AvaloniaProperty.RegisterAttached<Popup, bool>("Enter", typeof(PopupMotion), defaultValue: true);

    private static bool s_installed;

    public static bool GetEnter(Popup popup) => popup.GetValue(EnterProperty);

    public static void SetEnter(Popup popup, bool value) => popup.SetValue(EnterProperty, value);

    public static void Install()
    {
        if (s_installed)
        {
            return;
        }

        s_installed = true;
        Popup.IsOpenProperty.Changed.AddClassHandler<Popup>((popup, e) =>
        {
            if (e.NewValue is true && GetEnter(popup) && popup.Child is Control child and not ToolTip)
            {
                Play(child, OpensUpward(popup.Placement));
            }
        });
    }

    internal static bool OpensUpward(PlacementMode placement) =>
        placement is PlacementMode.Top or PlacementMode.TopEdgeAlignedLeft or PlacementMode.TopEdgeAlignedRight;

    internal static void Play(Control child, bool upward)
    {
        child.Classes.Remove("popupEntered");
        child.Classes.Set("popupEnter", true);
        child.Classes.Set("popupUp", upward);

        Dispatcher.UIThread.Post(() => child.Classes.Add("popupEntered"));
    }
}
