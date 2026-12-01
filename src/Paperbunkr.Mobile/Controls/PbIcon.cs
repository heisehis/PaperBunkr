using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Paperbunkr.Mobile.Controls;

/// <summary>
/// Draws one of the copied Fluent icon paths (<c>Styles/MobileIcons.axaml</c>). The paths are in the icons' 24×24 design box, so
/// they're scaled by <c>Size / 24</c> rather than stretched to their own bounds the way <see cref="PathIcon"/> does (that would
/// blow a small glyph such as "more" up to the full size). Foreground is inherited like text. Decorative to screen readers: the
/// control that holds an icon carries the accessible name.
/// </summary>
public sealed class PbIcon : Control
{
    private const double DesignSize = 24;

    public static readonly StyledProperty<Geometry?> DataProperty =
        AvaloniaProperty.Register<PbIcon, Geometry?>(nameof(Data));

    public static readonly StyledProperty<double> SizeProperty =
        AvaloniaProperty.Register<PbIcon, double>(nameof(Size), 24);

    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner<PbIcon>();

    static PbIcon()
    {
        AffectsRender<PbIcon>(DataProperty, ForegroundProperty);
        AffectsMeasure<PbIcon>(SizeProperty);
        AutomationProperties.AccessibilityViewProperty.OverrideDefaultValue<PbIcon>(AccessibilityView.Raw);
    }

    public Geometry? Data
    {
        get => GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    public double Size
    {
        get => GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) => new(Size, Size);

    public override void Render(DrawingContext context)
    {
        if (Data is not { } data || Foreground is not { } brush)
            return;
        double scale = Size / DesignSize;
        double x = (Bounds.Width - Size) / 2;
        double y = (Bounds.Height - Size) / 2;
        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(x, y)))
            context.DrawGeometry(brush, null, data);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new NoneAutomationPeer(this);
}
