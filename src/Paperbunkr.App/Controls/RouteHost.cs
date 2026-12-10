using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.App.Models;
using Paperbunkr.App.Theming.Motion;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Controls;

public class RouteHost : Panel
{
    public static readonly StyledProperty<object?> ContentProperty =
        AvaloniaProperty.Register<RouteHost, object?>(nameof(Content));

    public static readonly StyledProperty<RouteIntent> IntentProperty =
        AvaloniaProperty.Register<RouteHost, RouteIntent>(nameof(Intent));

    public static readonly AttachedProperty<bool> IsScreenShowingProperty =
        AvaloniaProperty.RegisterAttached<RouteHost, Visual, bool>("IsScreenShowing", defaultValue: true, inherits: true);

    public static bool GetIsScreenShowing(Visual visual) => visual.GetValue(IsScreenShowingProperty);

    public static void SetIsScreenShowing(Visual visual, bool value) => visual.SetValue(IsScreenShowingProperty, value);

    internal static Func<Action, TimeSpan, IDisposable> ScheduleAfter { get; set; } = (action, delay) => DispatcherTimer.RunOnce(action, delay);

    private const double LateralOffset = 12;
    private const double DepthScale = 0.985;

    internal const int KeptScreenLimit = 3;

    private readonly Dictionary<object, Border> _layers = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<object> _built = new(ReferenceEqualityComparer.Instance);
    private readonly LinkedList<Border> _kept = new();
    private Border? _current;
    private Border? _leaving;
    private IDisposable? _pendingRemoval;

    public object? Content
    {
        get => GetValue(ContentProperty);
        set => SetValue(ContentProperty, value);
    }

    public RouteIntent Intent
    {
        get => GetValue(IntentProperty);
        set => SetValue(IntentProperty, value);
    }

    internal Control? ViewFor(object content) => _layers.TryGetValue(content, out var layer) ? layer.Child : null;

    internal Border? CurrentLayer => _current;

    internal Border? LeavingLayer => _leaving;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ContentProperty)
        {
            Navigate(change.NewValue);
        }
    }

    private void Navigate(object? content)
    {
        FinishLeaving();

        var outgoing = _current;
        var incoming = content is null ? null : LayerFor(content);
        if (ReferenceEquals(incoming, outgoing))
        {
            return;
        }

        bool reused = incoming is not null && content is not null && _built.Contains(content);
        _current = incoming;
        if (incoming is not null)
        {
            _kept.Remove(incoming);
            SetInteractive(incoming, true);
            incoming.ZIndex = 1;
            if (outgoing is not null)
            {
                outgoing.ZIndex = 0;
            }

            incoming.IsVisible = true;
            SetIsScreenShowing(incoming, true);
            if (!Children.Contains(incoming))
            {
                Children.Add(incoming);
            }

            _built.Add(content!);

            if (reused && Intent is RouteIntent.DrillIn or RouteIntent.Reader)
            {
                ScrollToStart(incoming);
            }
        }

        if (outgoing is null)
        {
            if (incoming is not null)
            {
                SetRest(incoming);
            }

            return;
        }

        SetInteractive(outgoing, false);
        _leaving = outgoing;

        var travel = MotionPolicy.Resolve(MotionRole.Travel);
        if (!travel.Enabled || !this.IsAttachedToVisualTree())
        {
            outgoing.IsVisible = false;
            if (incoming is not null)
            {
                SetRest(incoming);
            }

            _pendingRemoval = ScheduleAfter(FinishLeaving, TimeSpan.Zero);
            return;
        }

        Animate(incoming, outgoing, Intent, travel);
        var longest = travel.Fade > travel.Move ? travel.Fade : travel.Move;
        _pendingRemoval = ScheduleAfter(FinishLeaving, longest > travel.Exit ? longest : travel.Exit);
    }

    internal static ITransform? StartTransform(RouteIntent intent, bool canMove) => !canMove
        ? null
        : intent switch
        {
            RouteIntent.Lateral => TransformOperations.Parse($"translateY({LateralOffset}px)"),
            RouteIntent.DrillIn => TransformOperations.Parse($"scale({DepthScale})"),
            _ => null,
        };

    private void Animate(Border? incoming, Border outgoing, RouteIntent intent, MotionSpec travel)
    {
        var enter = Curve("PbMotionEase");
        var exit = Curve("PbMotionExitEase");

        if (incoming is not null)
        {
            Freeze(incoming);
            incoming.Opacity = 0;
            incoming.RenderTransform = StartTransform(intent, travel.Move > TimeSpan.Zero) ?? incoming.RenderTransform;
            incoming.Transitions = LayerTransitions(travel.Fade, travel.Move, enter);
            incoming.Opacity = 1;
            incoming.RenderTransform = TransformOperations.Identity;
        }

        Freeze(outgoing);
        outgoing.Transitions = LayerTransitions(travel.Exit, travel.Exit, exit);
        outgoing.Opacity = 0;
        if (intent == RouteIntent.Back && travel.Move > TimeSpan.Zero)
        {
            outgoing.RenderTransform = TransformOperations.Parse($"scale({DepthScale})");
        }
    }

    private static void Freeze(Border layer)
    {
        double opacity = layer.Opacity;
        var transform = layer.RenderTransform;
        layer.Transitions = null;
        layer.Opacity = opacity;
        layer.RenderTransform = transform;
    }

    private static Transitions LayerTransitions(TimeSpan fade, TimeSpan move, Easing easing) =>
    [
        new DoubleTransition { Property = Visual.OpacityProperty, Duration = fade, Easing = easing },
        new TransformOperationsTransition { Property = Visual.RenderTransformProperty, Duration = move, Easing = easing },
    ];

    private static Easing Curve(string key) =>
        Application.Current is { } app && app.TryGetResource(key, null, out var value) && value is Easing easing ? easing : new CubicEaseOut();

    private void FinishLeaving()
    {
        _pendingRemoval?.Dispose();
        _pendingRemoval = null;

        if (_leaving is { } leaving && !ReferenceEquals(leaving, _current))
        {
            if (leaving.DataContext is ITransientScreen && leaving.DataContext is { } key)
            {
                Children.Remove(leaving);
                _layers.Remove(key);
                _built.Remove(key);
                SetRest(leaving);
                SetInteractive(leaving, true);
                leaving.IsVisible = true;
            }
            else
            {
                leaving.IsVisible = false;
                SetIsScreenShowing(leaving, false);
                SetRest(leaving);
                SetInteractive(leaving, true);
                Keep(leaving);
            }
        }

        _leaving = null;
    }

    private void Keep(Border layer)
    {
        _kept.Remove(layer);
        _kept.AddFirst(layer);
        while (_kept.Count > KeptScreenLimit && _kept.Last is { } oldest)
        {
            _kept.RemoveLast();
            Children.Remove(oldest.Value);
        }
    }

    private Border LayerFor(object content)
    {
        if (_layers.TryGetValue(content, out var layer))
        {
            return layer;
        }

        var view = this.FindDataTemplate(content)?.Build(content) ?? new TextBlock { Text = content.ToString() };
        layer = new Border
        {
            Classes = { "routeLayer" },
            Child = view,
            DataContext = content,
            RenderTransformOrigin = RelativePoint.Center,
        };
        _layers[content] = layer;
        return layer;
    }

    internal static void ScrollToStart(Control layer)
    {
        foreach (var viewer in layer.GetVisualDescendants().OfType<ScrollViewer>())
        {
            viewer.Offset = default;
        }
    }

    private static void SetRest(Border layer)
    {
        layer.Transitions = null;
        layer.Opacity = 1;
        layer.RenderTransform = null;
    }

    private static void SetInteractive(Border layer, bool interactive)
    {
        layer.IsHitTestVisible = interactive;
        KeyboardNavigation.SetTabNavigation(layer, interactive ? KeyboardNavigationMode.Continue : KeyboardNavigationMode.None);
    }
}
