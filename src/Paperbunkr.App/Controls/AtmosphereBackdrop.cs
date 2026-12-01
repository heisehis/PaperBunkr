using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Paperbunkr.App.Controls;

public sealed class AtmosphereBackdrop : Control
{
    public static readonly StyledProperty<IImage?> SourceProperty =
        AvaloniaProperty.Register<AtmosphereBackdrop, IImage?>(nameof(Source));

    public static readonly StyledProperty<double> StrengthProperty =
        AvaloniaProperty.Register<AtmosphereBackdrop, double>(nameof(Strength), 0.6);

    public static readonly StyledProperty<double> FadeStartProperty =
        AvaloniaProperty.Register<AtmosphereBackdrop, double>(nameof(FadeStart), 0.3);

    static AtmosphereBackdrop()
    {
        AffectsRender<AtmosphereBackdrop>(SourceProperty, StrengthProperty, FadeStartProperty);
        IsHitTestVisibleProperty.OverrideDefaultValue<AtmosphereBackdrop>(false);
        ClipToBoundsProperty.OverrideDefaultValue<AtmosphereBackdrop>(true);
    }

    public IImage? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public double Strength
    {
        get => GetValue(StrengthProperty);
        set => SetValue(StrengthProperty, value);
    }

    public double FadeStart
    {
        get => GetValue(FadeStartProperty);
        set => SetValue(FadeStartProperty, value);
    }

    public static LinearGradientBrush BuildMask(double strength, double fadeStart)
    {
        strength = Math.Clamp(strength, 0, 1);
        fadeStart = Math.Clamp(fadeStart, 0, 0.95);

        Color At(double fraction) => Color.FromArgb((byte)Math.Round(255 * strength * fraction), 0, 0, 0);
        double Along(double t) => fadeStart + ((1 - fadeStart) * t);

        return new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(At(1), 0),
                new GradientStop(At(1), fadeStart),

                new GradientStop(At(0.72), Along(0.25)),
                new GradientStop(At(0.42), Along(0.5)),
                new GradientStop(At(0.16), Along(0.75)),
                new GradientStop(At(0.04), Along(0.9)),
                new GradientStop(At(0), 1),
            },
        };
    }

    public override void Render(DrawingContext context)
    {
        if (Source is not { } image || Bounds.Width <= 0 || Bounds.Height <= 0 || Strength <= 0)
        {
            return;
        }

        var size = image.Size;
        if (size.Width <= 0 || size.Height <= 0)
        {
            return;
        }

        var dest = new Rect(Bounds.Size);
        double destAspect = dest.Width / dest.Height;
        double srcAspect = size.Width / size.Height;
        Rect src = srcAspect > destAspect
            ? new Rect((size.Width - (size.Height * destAspect)) / 2, 0, size.Height * destAspect, size.Height)
            : new Rect(0, (size.Height - (size.Width / destAspect)) / 2, size.Width, size.Width / destAspect);

        using (context.PushOpacityMask(BuildMask(Strength, FadeStart), dest))
        {
            context.DrawImage(image, src, dest);
        }
    }
}
