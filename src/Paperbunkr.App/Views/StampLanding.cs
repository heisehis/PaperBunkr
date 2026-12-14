using System;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Models;
using Paperbunkr.App.Theming.Motion;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public static class StampLanding
{
    public static readonly AttachedProperty<bool> EnabledProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("Enabled", typeof(StampLanding));

    public static bool GetEnabled(Control control) => control.GetValue(EnabledProperty);

    public static void SetEnabled(Control control, bool value) => control.SetValue(EnabledProperty, value);

    static StampLanding()
    {
        EnabledProperty.Changed.AddClassHandler<Control>((control, e) =>
        {
            control.AttachedToVisualTree -= OnAttached;
            if (e.GetNewValue<bool>())
            {
                control.AttachedToVisualTree += OnAttached;
            }
        });
    }

    private static void OnAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is not Control { DataContext: SeriesCardSample card } stamp
            || stamp.FindAncestorOfType<LibraryScreen>()?.DataContext is not LibraryScreenViewModel vm
            || !vm.ConsumeJustFinished(card.SeriesId)
            || !MotionPolicy.AllowsMotion(MotionRole.Reveal))
        {
            return;
        }

        stamp.RenderTransform = TransformOperations.Parse("scale(2.4) rotate(-14deg)");
        stamp.Opacity = 0;
        Dispatcher.UIThread.Post(() =>
        {
            var spec = MotionTokens.Get(MotionRole.Reveal);
            stamp.Transitions = new Transitions
            {
                new DoubleTransition { Property = Visual.OpacityProperty, Duration = spec.Move },
                new TransformOperationsTransition { Property = Visual.RenderTransformProperty, Duration = spec.Move + spec.Move },
            };
            stamp.RenderTransform = TransformOperations.Parse("scale(1) rotate(-14deg)");
            stamp.Opacity = 1;
        }, DispatcherPriority.Background);
    }
}
