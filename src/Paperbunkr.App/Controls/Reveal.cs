using System;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.App.Theming.Motion;

namespace Paperbunkr.App.Controls;

public static class Reveal
{
    public static readonly AttachedProperty<bool?> IsOpenProperty =
        AvaloniaProperty.RegisterAttached<Control, bool?>("IsOpen", typeof(Reveal));

    public static readonly AttachedProperty<Control?> ReturnFocusToProperty =
        AvaloniaProperty.RegisterAttached<Control, Control?>("ReturnFocusTo", typeof(Reveal));

    public static Control? GetReturnFocusTo(Control control) => control.GetValue(ReturnFocusToProperty);

    public static void SetReturnFocusTo(Control control, Control? value) => control.SetValue(ReturnFocusToProperty, value);

    internal static Func<Action, TimeSpan, IDisposable> ScheduleAfter { get; set; } = (action, delay) => DispatcherTimer.RunOnce(action, delay);

    private sealed class State
    {
        public int Generation;
        public IDisposable? Pending;

        public WeakReference<Control>? Opener;
    }

    private static readonly ConditionalWeakTable<Control, State> States = new();

    static Reveal()
    {
        IsOpenProperty.Changed.AddClassHandler<Control>((control, e) =>
        {
            if (e.NewValue is bool open)
            {
                Apply(control, open);
            }
        });
    }

    public static bool? GetIsOpen(Control control) => control.GetValue(IsOpenProperty);

    public static void SetIsOpen(Control control, bool? value) => control.SetValue(IsOpenProperty, value);

    public static bool IsClosing(Control control) => control.Classes.Contains("closing");

    public static void Apply(Control control, bool open, Action? beforeOpenClass = null)
    {
        var state = States.GetOrCreateValue(control);
        state.Generation++;
        Cancel(state);

        if (open)
        {
            if (!control.IsVisible || IsClosing(control))
            {
                state.Opener = FocusedOutside(control) is { } opener ? new WeakReference<Control>(opener) : null;
            }

            control.Classes.Remove("closing");
            KeyboardNavigation.SetTabNavigation(control, KeyboardNavigationMode.Continue);
            control.IsHitTestVisible = true;
            control.IsVisible = true;
            beforeOpenClass?.Invoke();

            control.Classes.Add("open");
            return;
        }

        control.Classes.Remove("open");
        TimeSpan exit = MotionPolicy.Resolve(MotionRole.Reveal).Exit;
        if (exit <= TimeSpan.Zero || !control.IsAttachedToVisualTree() || !control.IsVisible)
        {
            bool hadFocus = FocusIsInside(control);
            Collapse(control);
            if (hadFocus)
            {
                ReturnFocus(control);
            }

            return;
        }

        control.Classes.Add("closing");
        control.IsHitTestVisible = false;
        KeyboardNavigation.SetTabNavigation(control, KeyboardNavigationMode.None);
        ReleaseFocusInside(control);

        int generation = state.Generation;
        state.Pending = ScheduleAfter(() =>
        {
            if (generation == state.Generation)
            {
                state.Pending = null;
                Collapse(control);
            }
        }, exit);

        control.DetachedFromVisualTree -= OnDetachedMidExit;
        control.DetachedFromVisualTree += OnDetachedMidExit;
    }

    private static void OnDetachedMidExit(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is Control control)
        {
            control.DetachedFromVisualTree -= OnDetachedMidExit;
            if (IsClosing(control))
            {
                if (States.TryGetValue(control, out var state))
                {
                    Cancel(state);
                }

                Collapse(control);
            }
        }
    }

    private static void Cancel(State state)
    {
        state.Pending?.Dispose();
        state.Pending = null;
    }

    private static void Collapse(Control control)
    {
        control.DetachedFromVisualTree -= OnDetachedMidExit;
        control.Classes.Remove("closing");
        KeyboardNavigation.SetTabNavigation(control, KeyboardNavigationMode.Continue);
        control.IsHitTestVisible = true;
        control.IsVisible = false;
    }

    private static void ReleaseFocusInside(Control control)
    {
        if (FocusIsInside(control))
        {
            control.SetValue(InputElement.IsEnabledProperty, false, BindingPriority.Animation)?.Dispose();
            ReturnFocus(control);
        }
    }

    private static bool FocusIsInside(Control control) =>
        TopLevel.GetTopLevel(control)?.FocusManager?.GetFocusedElement() is Visual focused
        && (ReferenceEquals(focused, control) || control.IsVisualAncestorOf(focused));

    private static Control? FocusedOutside(Control control) =>
        TopLevel.GetTopLevel(control)?.FocusManager?.GetFocusedElement() is Control focused
        && !ReferenceEquals(focused, control) && !control.IsVisualAncestorOf(focused)
            ? focused
            : null;

    private static void ReturnFocus(Control control)
    {
        Control? captured = States.TryGetValue(control, out var state) && state.Opener?.TryGetTarget(out var o) == true ? o : null;
        var opener = GetReturnFocusTo(control) ?? captured;
        if (opener is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true, Focusable: true } && TopLevel.GetTopLevel(opener) is not null)
        {
            opener.Focus(NavigationMethod.Tab);
        }
    }
}
