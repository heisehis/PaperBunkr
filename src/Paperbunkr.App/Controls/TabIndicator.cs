using System;
using System.Collections.Specialized;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.VisualTree;
using Paperbunkr.App.Theming.Motion;

namespace Paperbunkr.App.Controls;

public static class TabIndicator
{
    public const string HostClass = "tabIndicatorHost";

    private sealed class HostState
    {
        public Panel? Root;
        public Border? Bar;
        public Button? Active;
        public (double X, double Width)? Placed;
    }

    private static readonly ConditionalWeakTable<Panel, HostState> Hosts = new();
    private static readonly ConditionalWeakTable<Button, NotifyCollectionChangedEventHandler> Watched = new();
    private static bool s_installed;

    public static void Install()
    {
        if (s_installed)
        {
            return;
        }

        s_installed = true;
        Control.LoadedEvent.AddClassHandler<Button>((button, _) =>
        {
            if (button.Classes.Contains("tab"))
            {
                Watch(button);
            }
        });
    }

    internal static string IndicatorTransform(double x, double width) =>
        FormattableString.Invariant($"translate({Math.Round(x, 2)}px,0px) scale({Math.Max(0, Math.Round(width, 2))},1)");

    private static void Watch(Button button)
    {
        if (!Watched.TryGetValue(button, out _))
        {
            NotifyCollectionChangedEventHandler handler = (_, _) => OnClassesChanged(button);
            Watched.Add(button, handler);
            button.Classes.CollectionChanged += handler;
        }

        if (button.Classes.Contains("active") && button.Parent is Panel host)
        {
            Place(host, button, animate: false);
        }
    }

    private static void OnClassesChanged(Button button)
    {
        if (button.Parent is not Panel host || !button.IsAttachedToVisualTree())
        {
            return;
        }

        if (button.Classes.Contains("active"))
        {
            Place(host, button, animate: true);
        }
        else if (Hosts.TryGetValue(host, out var state) && ReferenceEquals(state.Active, button))
        {
            UpdateShown(host, state);
        }
    }

    private static void Place(Panel host, Button active, bool animate)
    {
        var state = Hosts.GetOrCreateValue(host);
        if (state.Bar is null)
        {
            state.Bar = CreateBar();
            host.Classes.Add(HostClass);

            state.Root = new Panel { IsHitTestVisible = false, Children = { state.Bar } };
            AdornerLayer.SetAdorner(host, state.Root);
            host.LayoutUpdated += (_, _) => Relayout(host, state);
        }

        bool changedTab = !ReferenceEquals(state.Active, active);
        state.Active = active;
        Move(host, state, animate && changedTab && state.Placed is not null && host.IsEffectivelyVisible);
        UpdateShown(host, state);
    }

    private static void Relayout(Panel host, HostState state)
    {
        UpdateShown(host, state);
        if (state.Root is { IsVisible: true } && state.Active is { } active && active.Parent == host && Measure(host, active) is { } now
            && now != state.Placed)
        {
            Move(host, state, animate: false);
        }
    }

    private static void UpdateShown(Panel host, HostState state)
    {
        if (state.Root is not { } root)
        {
            return;
        }

        bool shown = state.Active is { } active
                     && active.Parent == host
                     && active.Classes.Contains("active")
                     && active.IsEffectivelyVisible
                     && host.IsEffectivelyVisible;
        if (root.IsVisible != shown)
        {
            root.IsVisible = shown;
        }
    }

    private static (double X, double Width)? Measure(Panel host, Button active) =>
        active.TranslatePoint(default, host) is { } origin && active.Bounds.Width > 0 ? (origin.X, active.Bounds.Width) : null;

    private static void Move(Panel host, HostState state, bool animate)
    {
        if (state.Bar is not { } bar || state.Active is not { } active || Measure(host, active) is not { } target)
        {
            return;
        }

        state.Placed = target;
        var transform = TransformOperations.Parse(IndicatorTransform(target.X, target.Width));
        if (!animate)
        {
            bar.Transitions = null;
            bar.RenderTransform = transform;
            bar.Opacity = 1;
            return;
        }

        bar.Transitions =
        [
            new TransformOperationsTransition
            {
                Property = Visual.RenderTransformProperty,
                Duration = MotionPolicy.Resolve(MotionRole.Reveal).Move,
                Easing = Curve(),
            },
        ];
        bar.RenderTransform = transform;
    }

    private static Border CreateBar()
    {
        var bar = new Border
        {
            Width = 1,
            Height = 2,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom,
            RenderTransformOrigin = RelativePoint.TopLeft,
            IsHitTestVisible = false,
            Opacity = 0,
        };
        bar.Bind(Border.BackgroundProperty, bar.GetResourceObservable("PbAccentBrush"));
        return bar;
    }

    private static Easing Curve() =>
        Application.Current is { } app && app.TryGetResource("PbMotionMoveEase", null, out var value) && value is Easing easing ? easing : new CubicEaseInOut();
}
