using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using Avalonia.Input;

namespace Paperbunkr.App.Services.Input;

public enum InputBindingKind
{
    Key,

    MouseButton,

    Wheel,

    Pad,
}

public enum WheelDirection
{
    Up,
    Down,
    Left,
    Right,
}

public enum GamepadInput
{
    None = 0,
    DPadUp,
    DPadDown,
    DPadLeft,
    DPadRight,
    Start,
    Back,
    LeftThumb,
    RightThumb,
    LeftShoulder,
    RightShoulder,
    A,
    B,
    X,
    Y,
    LeftStickLeft,
    LeftStickRight,
    LeftStickUp,
    LeftStickDown,

    LeftStickX,

    LeftStickY,

    RightStickX,

    RightStickY,

    Triggers,
}

public static class GamepadInputs
{
    public static bool IsAxis(GamepadInput input) =>
        input is GamepadInput.LeftStickX or GamepadInput.LeftStickY or GamepadInput.RightStickX or GamepadInput.RightStickY or GamepadInput.Triggers;
}

public readonly record struct InputBinding
{
    private InputBinding(InputBindingKind kind, Key key, KeyModifiers modifiers, MouseButton button, int clicks, WheelDirection wheel, GamepadInput pad)
    {
        Kind = kind;
        Key = key;
        Modifiers = modifiers;
        Button = button;
        Clicks = clicks;
        Wheel = wheel;
        Pad = pad;
    }

    public InputBindingKind Kind { get; }

    public Key Key { get; }

    public KeyModifiers Modifiers { get; }

    public MouseButton Button { get; }

    public int Clicks { get; }

    public WheelDirection Wheel { get; }

    public GamepadInput Pad { get; }

    public InputDevice Device => Kind switch
    {
        InputBindingKind.Key => InputDevice.Keyboard,
        InputBindingKind.Pad => InputDevice.Gamepad,
        _ => InputDevice.Mouse,
    };

    public bool IsDefined => Kind switch
    {
        InputBindingKind.Key => Key != Key.None,
        InputBindingKind.MouseButton => Button != MouseButton.None,
        InputBindingKind.Pad => Pad != GamepadInput.None,
        _ => true,
    };

    public static InputBinding ForKey(Key key, KeyModifiers modifiers = KeyModifiers.None) =>
        new(InputBindingKind.Key, key, modifiers, MouseButton.None, 0, default, GamepadInput.None);

    public static InputBinding ForMouseButton(MouseButton button, KeyModifiers modifiers = KeyModifiers.None, int clicks = 1) =>
        new(InputBindingKind.MouseButton, Key.None, modifiers, button, clicks >= 2 ? 2 : 1, default, GamepadInput.None);

    public static InputBinding ForWheel(WheelDirection direction, KeyModifiers modifiers = KeyModifiers.None) =>
        new(InputBindingKind.Wheel, Key.None, modifiers, MouseButton.None, 0, direction, GamepadInput.None);

    public static InputBinding ForPad(GamepadInput input) =>
        new(InputBindingKind.Pad, Key.None, KeyModifiers.None, MouseButton.None, 0, default, input);

    public override string ToString()
    {
        if (!IsDefined)
        {
            return string.Empty;
        }

        if (Kind == InputBindingKind.Pad)
        {
            return PadPrefix + Pad;
        }

        var text = new StringBuilder();
        AppendModifiers(text, Modifiers);
        text.Append(Kind switch
        {
            InputBindingKind.Key => Key.ToString(),
            InputBindingKind.MouseButton => ButtonName(Button, Clicks),
            _ => "Wheel" + Wheel,
        });
        return text.ToString();
    }

    public static bool TryParse(string? text, out InputBinding binding)
    {
        binding = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        text = text.Trim();
        if (text.StartsWith(PadPrefix, StringComparison.OrdinalIgnoreCase))
        {
            if (Enum.TryParse(text.AsSpan(PadPrefix.Length), ignoreCase: true, out GamepadInput pad) && pad != GamepadInput.None && Enum.IsDefined(pad))
            {
                binding = ForPad(pad);
                return true;
            }

            return false;
        }

        string[] parts = text.Split('+');
        var modifiers = KeyModifiers.None;
        for (int i = 0; i < parts.Length - 1; i++)
        {
            if (!TryParseModifier(parts[i].Trim(), out var modifier) || (modifiers & modifier) != 0)
            {
                return false;
            }

            modifiers |= modifier;
        }

        string name = parts[^1].Trim();
        if (name.Length == 0)
        {
            return false;
        }

        if (TryParseWheel(name, out var direction))
        {
            binding = ForWheel(direction, modifiers);
            return true;
        }

        if (TryParseMouseButton(name, out var button, out int clicks))
        {
            binding = ForMouseButton(button, modifiers, clicks);
            return true;
        }

        if (TryParseKey(name, out var key))
        {
            binding = ForKey(key, modifiers);
            return true;
        }

        return false;
    }

    public static InputBinding Parse(string text) =>
        TryParse(text, out var binding) ? binding : throw new FormatException($"'{text}' is not a valid input binding.");

    public static InputBinding FromGesture(KeyGesture gesture) => ForKey(gesture.Key, gesture.KeyModifiers);

    private const string PadPrefix = "Pad:";

    private static void AppendModifiers(StringBuilder text, KeyModifiers modifiers)
    {
        if ((modifiers & KeyModifiers.Control) != 0)
        {
            text.Append("Ctrl+");
        }

        if ((modifiers & KeyModifiers.Shift) != 0)
        {
            text.Append("Shift+");
        }

        if ((modifiers & KeyModifiers.Alt) != 0)
        {
            text.Append("Alt+");
        }

        if ((modifiers & KeyModifiers.Meta) != 0)
        {
            text.Append("Meta+");
        }
    }

    private static string ButtonName(MouseButton button, int clicks)
    {
        string name = button switch
        {
            MouseButton.Left => "Left",
            MouseButton.Middle => "Middle",
            MouseButton.Right => "Right",
            MouseButton.XButton1 => "4",
            MouseButton.XButton2 => "5",
            _ => button.ToString(),
        };

        return clicks >= 2 ? "MouseDouble" + name : "Mouse" + name;
    }

    private static bool TryParseModifier(string text, out KeyModifiers modifier)
    {
        switch (text.ToLowerInvariant())
        {
            case "ctrl":
            case "control":
                modifier = KeyModifiers.Control;
                return true;
            case "shift":
                modifier = KeyModifiers.Shift;
                return true;
            case "alt":
                modifier = KeyModifiers.Alt;
                return true;
            case "meta":
            case "win":
            case "windows":
            case "cmd":
            case "command":
                modifier = KeyModifiers.Meta;
                return true;
            default:
                modifier = KeyModifiers.None;
                return false;
        }
    }

    private static bool TryParseWheel(string name, out WheelDirection direction)
    {
        direction = default;
        return name.StartsWith("Wheel", StringComparison.OrdinalIgnoreCase)
            && Enum.TryParse(name.AsSpan(5), ignoreCase: true, out direction)
            && Enum.IsDefined(direction);
    }

    private static bool TryParseMouseButton(string name, out MouseButton button, out int clicks)
    {
        button = MouseButton.None;
        clicks = 1;
        if (!name.StartsWith("Mouse", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string rest = name[5..];
        if (rest.StartsWith("Double", StringComparison.OrdinalIgnoreCase))
        {
            clicks = 2;
            rest = rest[6..];
        }

        switch (rest.ToLowerInvariant())
        {
            case "left":
                button = MouseButton.Left;
                return true;
            case "middle":
                button = MouseButton.Middle;
                return true;
            case "right":
                button = MouseButton.Right;
                return true;
            case "4":
            case "xbutton1":
                button = MouseButton.XButton1;
                return true;
            case "5":
            case "xbutton2":
                button = MouseButton.XButton2;
                return true;
            default:
                return false;
        }
    }

    private static readonly Dictionary<string, Key> KeyAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Esc"] = Key.Escape,
        ["Return"] = Key.Enter,
        ["Del"] = Key.Delete,
        ["Ins"] = Key.Insert,
        ["PgUp"] = Key.PageUp,
        ["PgDn"] = Key.PageDown,
        ["Backspace"] = Key.Back,
        ["Spacebar"] = Key.Space,
    };

    private static bool TryParseKey(string name, [NotNullWhen(true)] out Key key)
    {
        key = Key.None;
        if (KeyAliases.TryGetValue(name, out key))
        {
            return true;
        }

        if (char.IsDigit(name[0]) || name[0] == '-')
        {
            return false;
        }

        return Enum.TryParse(name, ignoreCase: true, out key) && key != Key.None && Enum.IsDefined(key);
    }
}
