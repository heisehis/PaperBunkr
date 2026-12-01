using Avalonia;
using Avalonia.Controls;

namespace Paperbunkr.Mobile.Services;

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
