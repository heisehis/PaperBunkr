using System.Globalization;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Theming.Motion;

namespace Paperbunkr.App.Views;

public static class SlideIn
{
    public static readonly AttachedProperty<Vector> FromProperty =
        AvaloniaProperty.RegisterAttached<Control, Vector>("From", typeof(SlideIn));

    public static Vector GetFrom(Control control) => control.GetValue(FromProperty);

    public static void SetFrom(Control control, Vector value) => control.SetValue(FromProperty, value);

    static SlideIn()
    {
        FromProperty.Changed.AddClassHandler<Control>((control, _) =>
        {
            control.PropertyChanged -= OnControlPropertyChanged;
            control.PropertyChanged += OnControlPropertyChanged;
            if (control.IsVisible)
            {
                Play(control);
            }
        });
    }

    private static void OnControlPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Visual.IsVisibleProperty && e.NewValue is true && sender is Control control)
        {
            Play(control);
        }
    }

    private static void Play(Control control)
    {
        var from = GetFrom(control);
        if (!MotionPolicy.AllowsMotion(MotionRole.Reveal))
        {
            return;
        }

        control.Transitions = null;
        control.RenderTransform = TransformOperations.Parse(string.Format(CultureInfo.InvariantCulture, "translate({0}px,{1}px)", from.X, from.Y));
        control.Opacity = 0;
        Dispatcher.UIThread.Post(() =>
        {
            var spec = MotionTokens.Get(MotionRole.Reveal);
            control.Transitions = new Transitions
            {
                new DoubleTransition { Property = Visual.OpacityProperty, Duration = spec.Fade },
                new TransformOperationsTransition { Property = Visual.RenderTransformProperty, Duration = spec.Move },
            };
            control.RenderTransform = TransformOperations.Parse("translate(0px,0px)");
            control.Opacity = 1;
        }, DispatcherPriority.Background);
    }
}
