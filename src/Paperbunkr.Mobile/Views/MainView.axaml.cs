using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Media;
using Paperbunkr.Mobile.Services;
using Paperbunkr.Mobile.ViewModels;

namespace Paperbunkr.Mobile.Views;

/// <summary>
/// The shell's single view. On attach it asks for edge-to-edge drawing, pads its content by the system safe area (status and
/// navigation bars, cut-outs), hands the back button to the navigation service (the only back handler), keeps the system bars'
/// colour on the current palette (so their icons turn dark on the light theme), and tracks reduced motion.
/// </summary>
public partial class MainView : UserControl
{
    private IDisposable? backButton;
    private IDisposable? motion;
    private IInsetsManager? insets;

    public MainView()
    {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        motion = MotionPolicy.Track(this);
        ActualThemeVariantChanged += OnThemeChanged;
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
            return;

        if (DataContext is MainViewModel vm)
            backButton = vm.Navigation.AttachBackButton(topLevel);

        insets = topLevel.InsetsManager;
        if (insets is not null)
        {
            // We pad ourselves, so the background can run under the system bars.
            TopLevel.SetAutoSafeAreaPadding(this, false);
            insets.DisplayEdgeToEdgePreference = true;
            insets.SafeAreaChanged += OnSafeAreaChanged;
            ApplySafeArea(insets.SafeAreaPadding);
        }
        ApplySystemBarColor();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        backButton?.Dispose();
        backButton = null;
        motion?.Dispose();
        motion = null;
        ActualThemeVariantChanged -= OnThemeChanged;
        if (insets is not null)
        {
            insets.SafeAreaChanged -= OnSafeAreaChanged;
            insets = null;
        }
        base.OnDetachedFromVisualTree(e);
    }

    private void OnThemeChanged(object? sender, EventArgs e) => ApplySystemBarColor();

    /// <summary>Avalonia's Android backend picks light or dark system-bar icons from this colour's brightness.</summary>
    private void ApplySystemBarColor()
    {
        if (this.TryFindResource("PbSurface1Color", ActualThemeVariant, out var value) && value is Color color)
        {
            TopLevel.SetSystemBarColor(this, new SolidColorBrush(color));
            // Relative luminance above 0.5 = a light surface (the desktop's ThemeColorMath.IsLight rule, approximated).
            double luminance = (0.2126 * color.R + 0.7152 * color.G + 0.0722 * color.B) / 255.0;
            SystemBars.Report(luminance > 0.5);
        }
    }

    private void OnSafeAreaChanged(object? sender, SafeAreaChangedArgs e) => ApplySafeArea(e.SafeAreaPadding);

    private void ApplySafeArea(Thickness padding) => Root.Margin = padding;
}
