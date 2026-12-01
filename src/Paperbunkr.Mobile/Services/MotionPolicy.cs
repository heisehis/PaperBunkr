using Avalonia;
using Avalonia.Controls;

namespace Paperbunkr.Mobile.Services;

/// <summary>
/// Android's "Remove animations" (animator duration scale 0) for the shell (design §4 Motion): movement is removed, surfaces only
/// fade. The Android head reads the system setting at start and on resume and sets <see cref="Reduced"/>; the shell puts
/// <c>.motionReduced</c> on its root, which the overrides at the end of <c>MobileControls.axaml</c> key on (the desktop's
/// <c>Window.motionReduced</c> idea, not its code). Code-driven motion (the reader's page turns, slice 3) asks
/// <see cref="AllowsMovement"/>.
/// </summary>
public static class MotionPolicy
{
    private static bool reduced;

    public static event EventHandler? Changed;

    public static bool Reduced
    {
        get => reduced;
        set
        {
            if (reduced == value)
                return;
            reduced = value;
            Changed?.Invoke(null, EventArgs.Empty);
        }
    }

    public static bool AllowsMovement => !reduced;

    /// <summary>Keeps <c>.motionReduced</c> on <paramref name="root"/> in step with <see cref="Reduced"/>.</summary>
    public static IDisposable Track(Control root)
    {
        void Sync(object? sender, EventArgs e) => root.Classes.Set("motionReduced", reduced);
        Sync(null, EventArgs.Empty);
        Changed += Sync;
        return new Unsubscribe(() => Changed -= Sync);
    }

    private sealed class Unsubscribe(Action action) : IDisposable
    {
        public void Dispose() => action();
    }
}
