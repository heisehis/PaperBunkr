using System;
using System.Collections.Generic;
using Paperbunkr.App.Theming;

namespace Paperbunkr.App.Services;

public static class TileScale
{
    public const string ThemeDefault = "Theme default";

    public static readonly IReadOnlyList<string> Choices = new[] { ThemeDefault, "Small", "Medium", "Large" };

    private static double s_factor = 1;

    public static event Action? Changed;

    static TileScale()
    {
        s_factor = Resolve(UiSettingsStore.Current.TileSize, PersonalityRuntime.Current.GridColumns);
        UiSettingsStore.Changed += _ => Refresh();
        PersonalityRuntime.Changed += _ => Refresh();
    }

    public static double Factor => s_factor;

    public static double Resolve(string? choice, int themeColumns) => choice switch
    {
        "Small" => 0.85,
        "Medium" => 1.0,
        "Large" => 1.2,
        _ => themeColumns > 0 ? Math.Clamp(8.0 / themeColumns, 0.8, 1.3) : 1.0,
    };

    public static void Refresh()
    {
        double factor = Resolve(UiSettingsStore.Current.TileSize, PersonalityRuntime.Current.GridColumns);
        if (Math.Abs(factor - s_factor) < 0.0001)
        {
            return;
        }

        s_factor = factor;
        Changed?.Invoke();
    }

    public static IDisposable Subscribe(object owner, Action onChanged)
    {
        var weak = new WeakReference(owner);
        Action? handler = null;
        handler = () =>
        {
            if (weak.IsAlive)
            {
                onChanged();
            }
            else
            {
                Changed -= handler;
            }
        };
        Changed += handler;
        return new Unsubscriber(() => Changed -= handler);
    }

    private sealed class Unsubscriber(Action action) : IDisposable
    {
        public void Dispose() => action();
    }
}
