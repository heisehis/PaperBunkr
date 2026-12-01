using System;
using System.Runtime.CompilerServices;
using System.Threading;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Paperbunkr.App.Theming.Motion;

namespace Paperbunkr.App.Controls;

public static class Replace
{
    public static readonly AttachedProperty<object?> OnProperty =
        AvaloniaProperty.RegisterAttached<Control, object?>("On", typeof(Replace));

    private static readonly ConditionalWeakTable<Control, CancellationTokenSource> Running = new();

    static Replace()
    {
        OnProperty.Changed.AddClassHandler<Control>((control, e) =>
        {
            if (e.OldValue is not null && !Equals(e.OldValue, e.NewValue) && e.NewValue is not false)
            {
                Play(control);
            }
        });
    }

    public static object? GetOn(Control control) => control.GetValue(OnProperty);

    public static void SetOn(Control control, object? value) => control.SetValue(OnProperty, value);

    public static void Play(Control control)
    {
        if (Running.TryGetValue(control, out var previous))
        {
            previous.Cancel();
            Running.Remove(control);
        }

        TimeSpan duration = MotionPolicy.Resolve(MotionRole.Replace).Fade;
        if (duration <= TimeSpan.Zero || !control.IsAttachedToVisualTree())
        {
            return;
        }

        var cts = new CancellationTokenSource();
        Running.Add(control, cts);
        var animation = new Animation
        {
            Duration = duration,
            Easing = Curve(),
            FillMode = FillMode.None,
            Children =
            {
                new KeyFrame { Cue = new Cue(0), Setters = { new Setter(Visual.OpacityProperty, 0d) } },
                new KeyFrame { Cue = new Cue(1), Setters = { new Setter(Visual.OpacityProperty, 1d) } },
            },
        };
        _ = animation.RunAsync(control, cts.Token);
    }

    private static Easing Curve() =>
        Application.Current is { } app && app.TryGetResource("PbMotionEase", null, out var value) && value is Easing easing ? easing : new CubicEaseOut();
}
