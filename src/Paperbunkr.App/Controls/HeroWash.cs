using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;

namespace Paperbunkr.App.Controls;

public sealed class HeroWash : Border
{
    public static readonly StyledProperty<double> LightOpacityProperty =
        AvaloniaProperty.Register<HeroWash, double>(nameof(LightOpacity), 0.7);

    public HeroWash()
    {
        IsHitTestVisible = false;
        ActualThemeVariantChanged += (_, _) => Apply();
        Apply();
    }

    public double LightOpacity
    {
        get => GetValue(LightOpacityProperty);
        set => SetValue(LightOpacityProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LightOpacityProperty)
        {
            Apply();
        }
    }

    protected override void OnAttachedToLogicalTree(Avalonia.LogicalTree.LogicalTreeAttachmentEventArgs e)
    {
        base.OnAttachedToLogicalTree(e);
        Apply();
    }

    private void Apply() => Opacity = ActualThemeVariant == ThemeVariant.Light ? LightOpacity : 0;
}
