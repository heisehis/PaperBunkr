using Avalonia;
using Avalonia.Input;

namespace Paperbunkr.App.Views;

public enum PointerRole
{
    Primary,

    Secondary,

    Middle,

    Back,

    Forward,

    Other,
}

internal static class PointerButtonPolicy
{
    public const double TapMaxDistance = 6;

    public const double TapMaxDurationMs = 400;

    public static PointerRole Classify(PointerUpdateKind kind) => kind switch
    {
        PointerUpdateKind.LeftButtonPressed or PointerUpdateKind.LeftButtonReleased => PointerRole.Primary,
        PointerUpdateKind.RightButtonPressed or PointerUpdateKind.RightButtonReleased => PointerRole.Secondary,
        PointerUpdateKind.MiddleButtonPressed or PointerUpdateKind.MiddleButtonReleased => PointerRole.Middle,
        PointerUpdateKind.XButton1Pressed or PointerUpdateKind.XButton1Released => PointerRole.Back,
        PointerUpdateKind.XButton2Pressed or PointerUpdateKind.XButton2Released => PointerRole.Forward,
        _ => PointerRole.Other,
    };

    public static bool MayAct(PointerRole role) => role == PointerRole.Primary;

    public static bool IsTap(Vector movement, double elapsedMs) =>
        elapsedMs <= TapMaxDurationMs && (movement.X * movement.X) + (movement.Y * movement.Y) <= TapMaxDistance * TapMaxDistance;
}
