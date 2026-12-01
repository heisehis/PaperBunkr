using Avalonia.Controls;
using Avalonia.Media;

namespace Paperbunkr.App.Views;

internal sealed class OverlayHostWindow : Window
{
    public OverlayHostWindow()
    {
        WindowDecorations = Avalonia.Controls.WindowDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        CanResize = false;
        ShowInTaskbar = false;
        SizeToContent = SizeToContent.Manual;
        WindowStartupLocation = WindowStartupLocation.Manual;
    }
}
