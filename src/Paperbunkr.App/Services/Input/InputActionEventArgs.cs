using System;
using Avalonia;
using Avalonia.Input;

namespace Paperbunkr.App.Services.Input;

public enum InputDevice
{
    Keyboard,
    Mouse,
    Gamepad,

    Programmatic,
}

public readonly record struct InputPayload(
    double? Value = null,
    Vector WheelDelta = default,
    KeyModifiers Modifiers = KeyModifiers.None,
    Func<Visual, Point>? PositionResolver = null);

public sealed class InputActionEventArgs : EventArgs
{
    private Func<Visual, Point>? _positionResolver;

    public InputActionEventArgs(
        InputAction action,
        InputDevice device,
        double value = 1,
        Vector wheelDelta = default,
        KeyModifiers modifiers = KeyModifiers.None,
        Func<Visual, Point>? positionResolver = null,
        TimeSpan elapsed = default,
        InputBinding binding = default)
    {
        Action = action;
        Device = device;
        Value = value;
        WheelDelta = wheelDelta;
        Modifiers = modifiers;
        _positionResolver = positionResolver;
        Elapsed = elapsed;
        Binding = binding;
    }

    public InputBinding Binding { get; }

    public TimeSpan Elapsed { get; }

    public InputAction Action { get; }

    public InputDevice Device { get; }

    public double Value { get; }

    public Vector WheelDelta { get; }

    public KeyModifiers Modifiers { get; }

    public bool Handled { get; set; }

    public Point? GetPosition(Visual relativeTo)
    {
        ArgumentNullException.ThrowIfNull(relativeTo);
        return _positionResolver?.Invoke(relativeTo);
    }

    internal void Complete() => _positionResolver = null;
}
