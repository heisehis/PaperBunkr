using Avalonia;
using Avalonia.Controls;

namespace Paperbunkr.Mobile.Controls;

/// <summary>Gives its child a height of <see cref="Ratio"/> times its available width (comic covers are 2:3, so 1.5).</summary>
public sealed class AspectRatioBox : Decorator
{
    public static readonly StyledProperty<double> RatioProperty =
        AvaloniaProperty.Register<AspectRatioBox, double>(nameof(Ratio), 1.5);

    static AspectRatioBox()
    {
        AffectsMeasure<AspectRatioBox>(RatioProperty);
    }

    public double Ratio
    {
        get => GetValue(RatioProperty);
        set => SetValue(RatioProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsFinite(availableSize.Width) ? availableSize.Width : 0;
        var size = new Size(width, width * Ratio);
        Child?.Measure(size);
        return size;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var size = new Size(finalSize.Width, finalSize.Width * Ratio);
        Child?.Arrange(new Rect(size));
        return size;
    }
}
