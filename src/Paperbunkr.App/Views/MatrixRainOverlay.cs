using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using Paperbunkr.App.Services;
using Paperbunkr.App.Theming.Motion;

namespace Paperbunkr.App.Views;

public sealed class MatrixRainOverlay : Control
{
    public static readonly AttachedProperty<bool> IsOpaqueBackplateProperty =
        AvaloniaProperty.RegisterAttached<MatrixRainOverlay, Control, bool>("IsOpaqueBackplate");

    public static bool GetIsOpaqueBackplate(Control element) => element.GetValue(IsOpaqueBackplateProperty);

    public static void SetIsOpaqueBackplate(Control element, bool value) => element.SetValue(IsOpaqueBackplateProperty, value);

    private static readonly List<Control> BackplateRegistry = new();

    static MatrixRainOverlay()
    {
        Paperbunkr.App.Controls.RouteHost.IsScreenShowingProperty.Changed.AddClassHandler<Control>((control, _) =>
        {
            if (control.Parent is Paperbunkr.App.Controls.RouteHost)
            {
                foreach (var overlay in LiveOverlays)
                {
                    overlay.RecomputeExcludeRects();
                }
            }
        });
        IsOpaqueBackplateProperty.Changed.AddClassHandler<Control>((control, e) =>
        {
            if ((bool)e.NewValue!)
            {
                if (!BackplateRegistry.Contains(control))
                {
                    BackplateRegistry.Add(control);
                }
                control.AttachedToVisualTree += OnBackplateAttached;
                control.DetachedFromVisualTree += OnBackplateDetached;
                control.LayoutUpdated += OnBackplateLayoutUpdated;
            }
            else
            {
                BackplateRegistry.Remove(control);
                control.AttachedToVisualTree -= OnBackplateAttached;
                control.DetachedFromVisualTree -= OnBackplateDetached;
                control.LayoutUpdated -= OnBackplateLayoutUpdated;
            }
        });
    }

    private static void OnBackplateAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is Control control && !BackplateRegistry.Contains(control))
        {
            BackplateRegistry.Add(control);
        }
    }

    private static void OnBackplateDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is Control control)
        {
            BackplateRegistry.Remove(control);
        }
    }

    private static void OnBackplateLayoutUpdated(object? sender, EventArgs e)
    {
        foreach (var overlay in LiveOverlays)
        {
            overlay.RecomputeExcludeRects();
        }
    }

    private static readonly List<MatrixRainOverlay> LiveOverlays = new();

    private CompositionCustomVisual? _visual;
    private DispatcherTimer? _batteryTimer;
    private bool _lastThrottled;
    private ThemeService? _themeService;

    public MatrixRainOverlay()
    {
        IsHitTestVisible = false;
    }

    private bool _attached;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty)
        {
            EnsureVisual();
            SendRunState();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        _attached = true;
        if (!LiveOverlays.Contains(this))
        {
            LiveOverlays.Add(this);
        }
        EnsureVisual();

        _batteryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _batteryTimer.Tick += (_, _) =>
        {
            bool throttled = BatteryStatusInterop.IsThrottled();
            if (throttled != _lastThrottled)
            {
                _lastThrottled = throttled;
                SendRunState();
            }
        };
        _batteryTimer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);

        _attached = false;
        _batteryTimer?.Stop();
        _batteryTimer = null;
        LiveOverlays.Remove(this);

        _visual?.SendHandlerMessage(new MatrixRainDispose());
        ElementComposition.SetElementChildVisual(this, null);
        _visual = null;
    }

    private void EnsureVisual()
    {
        if (_visual is not null || !_attached)
        {
            return;
        }

        var elementVisual = ElementComposition.GetElementVisual(this);
        if (elementVisual is null)
        {
            return;
        }

        var handler = new MatrixRainVisualHandler();
        _visual = elementVisual.Compositor.CreateCustomVisual(handler);
        ElementComposition.SetElementChildVisual(this, _visual);
        _visual.Size = new Vector(Bounds.Width, Bounds.Height);

        _themeService ??= new ThemeService();
        SendConfig();
        RecomputeExcludeRects();
        SendRunState();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (_visual is not null)
        {
            _visual.Size = new Vector(Bounds.Width, Bounds.Height);
            SendConfig();
            RecomputeExcludeRects();
        }
    }

    private void SendConfig()
    {
        if (_visual is null || _themeService is null)
        {
            return;
        }

        try
        {
            var theme = _themeService.LoadTheme("matrix");
            var glyphs = theme.MatrixGlyphs is { Length: > 0 } ? theme.MatrixGlyphs : Array.Empty<string>();
            _visual.SendHandlerMessage(new MatrixRainConfig(Bounds.Size, glyphs, theme.Colors.Text));
        }
        catch
        {
        }
    }

    private void RecomputeExcludeRects()
    {
        if (_visual is null)
        {
            return;
        }

        var rects = new List<Rect>();
        foreach (var backplate in BackplateRegistry)
        {
            if (backplate.Bounds.Width <= 0 || backplate.Bounds.Height <= 0 || !backplate.IsEffectivelyVisible)
            {
                continue;
            }

            var topLeft = backplate.TranslatePoint(new Point(0, 0), this);
            if (topLeft is not { } origin)
            {
                continue;
            }

            rects.Add(new Rect(origin, backplate.Bounds.Size));
        }

        _visual.SendHandlerMessage(new MatrixRainExcludeRects(rects));
    }

    private void SendRunState()
    {
        if (_visual is null)
        {
            return;
        }

        bool shouldRun = IsVisible && MotionPolicy.AllowsContinuous(_lastThrottled);
        _visual.SendHandlerMessage(new MatrixRainRunState(shouldRun));
    }
}
