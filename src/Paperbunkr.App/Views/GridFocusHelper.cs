using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Paperbunkr.App.Views;

internal static class GridFocusHelper
{
    public static bool FocusItem(ItemsControl itemsControl, object item)
    {
        var container = itemsControl.ContainerFromItem(item);
        if (container is null)
        {
            int index = itemsControl.Items.IndexOf(item);
            if (index < 0)
            {
                return false;
            }

            switch (itemsControl)
            {
                case ListBox listBox:
                    listBox.ScrollIntoView(index);
                    container = itemsControl.ContainerFromIndex(index);
                    break;
                default:
                    container = itemsControl.ItemsPanelRoot switch
                    {
                        Controls.VirtualizingWrapPanel vwp => vwp.ScrollToIndex(index),
                        Controls.VirtualizingVariableWrapPanel vvwp => vvwp.ScrollToIndex(index),
                        _ => null,
                    };
                    break;
            }
        }

        if (container is not Control controlContainer)
        {
            return false;
        }

        var focusable = controlContainer.Focusable
            ? controlContainer
            : controlContainer.GetVisualDescendants().OfType<InputElement>().FirstOrDefault(c => c.Focusable);

        if (focusable is null)
        {
            return false;
        }

        focusable.Focus();
        return true;
    }
}
