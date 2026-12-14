using Avalonia.Controls;

namespace Paperbunkr.App.Controls;

public static class ModalChrome
{
    public static Control Detach(Control footer, object? dataContext)
    {
        if (footer.Parent is Panel panel)
        {
            panel.Children.Remove(footer);
        }

        footer.DataContext = dataContext;
        return footer;
    }
}
