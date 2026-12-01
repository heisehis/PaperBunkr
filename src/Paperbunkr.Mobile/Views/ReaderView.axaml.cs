using Avalonia;
using Avalonia.Controls;
using Paperbunkr.Mobile.ViewModels;

namespace Paperbunkr.Mobile.Views;

/// <summary>Connects the page control's gestures to the reader and reports the screen size in device pixels.</summary>
public partial class ReaderView : UserControl
{
    public ReaderView()
    {
        InitializeComponent();
        Page.TurnRequested += side => (DataContext as ReaderViewModel)?.Turn(side);
        Page.ChromeToggleRequested += () => (DataContext as ReaderViewModel)?.ToggleChromeCommand.Execute(null);
        Page.ZoomSettled += zoom => (DataContext as ReaderViewModel)?.RequestDetail(zoom);
        Page.SizeChanged += (_, _) => ReportScreen();
        DataContextChanged += (_, _) => ReportScreen();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ReportScreen();
    }

    private void ReportScreen()
    {
        if (DataContext is not ReaderViewModel vm || Page.Bounds.Width <= 0)
            return;
        double scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        vm.SetScreenPixels(new PixelSize((int)Math.Ceiling(Page.Bounds.Width * scale), (int)Math.Ceiling(Page.Bounds.Height * scale)));
    }
}
