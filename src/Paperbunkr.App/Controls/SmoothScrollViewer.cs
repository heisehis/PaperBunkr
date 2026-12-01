using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Paperbunkr.App.Services;
using Paperbunkr.App.Theming.Motion;

namespace Paperbunkr.App.Controls;

public class SmoothScrollViewer : ScrollViewer
{
    private readonly WheelScrollController _controller = new();
    private bool _frameRequested;
    private TimeSpan _lastFrame;

    protected override Type StyleKeyOverride => typeof(ScrollViewer);

    private InputElement? _hookedContent;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == ContentProperty)
        {
            _hookedContent?.RemoveHandler(PointerWheelChangedEvent, OnContentWheel);
            _hookedContent = change.NewValue as InputElement;
            _hookedContent?.AddHandler(PointerWheelChangedEvent, OnContentWheel);
        }
    }

    private void OnContentWheel(object? sender, PointerWheelEventArgs e)
    {
        if (e.Handled
            || !SmoothScrollSettings.Enabled
            || !MotionPolicy.AllowsMotion(MotionRole.Travel)
            || e.KeyModifiers != KeyModifiers.None
            || !WheelEasingMath.IsMouseWheelNotch(e.Delta.X, e.Delta.Y))
        {
            return;
        }

        double maxOffset = Math.Max(0, Extent.Height - Viewport.Height);
        if (maxOffset <= 0)
        {
            return;
        }

        _controller.AddNotches(e.Delta.Y, Offset.Y, maxOffset);
        e.Handled = true;
        RequestFrame();
    }

    private void RequestFrame()
    {
        if (_frameRequested || TopLevel.GetTopLevel(this) is not { } topLevel)
        {
            return;
        }

        _frameRequested = true;
        _lastFrame = TimeSpan.Zero;
        topLevel.RequestAnimationFrame(OnFrame);
    }

    private void OnFrame(TimeSpan frameTime)
    {
        _frameRequested = false;

        double dt = _lastFrame == TimeSpan.Zero ? 1.0 / 60.0 : (frameTime - _lastFrame).TotalSeconds;
        _lastFrame = frameTime;

        double maxOffset = Math.Max(0, Extent.Height - Viewport.Height);
        if (_controller.Tick(Offset.Y, dt, maxOffset) is { } next)
        {
            Offset = new Vector(Offset.X, next);
        }

        if (_controller.IsAnimating && TopLevel.GetTopLevel(this) is { } topLevel)
        {
            _frameRequested = true;
            topLevel.RequestAnimationFrame(OnFrame);
        }
    }
}
