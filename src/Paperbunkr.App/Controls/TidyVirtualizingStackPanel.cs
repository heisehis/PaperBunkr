using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Paperbunkr.App.Controls;

public class TidyVirtualizingStackPanel : VirtualizingStackPanel
{
    protected override Control? ScrollIntoView(int index)
    {
        var element = base.ScrollIntoView(index);
        if (element is null || IndexFromContainer(element) >= 0 || !ReferenceEquals(element.GetVisualParent(), this))
        {
            return element;
        }

        ItemsControl?.ItemContainerGenerator.ClearItemContainer(element);
        RemoveInternalChild(element);
        return null;
    }
}
