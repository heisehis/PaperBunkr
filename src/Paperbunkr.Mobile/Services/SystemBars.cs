namespace Paperbunkr.Mobile.Services;

/// <summary>
/// Tells the platform head whether the shell's surface under the system bars is light, so the bars' icons can be dark on the
/// light palette and light on the dark one. Avalonia's <c>SystemBarColor</c> alone left Android drawing its navigation-bar
/// contrast scrim (a grey band under the gesture bar) on the light palette (seen on the phone, ui-evidence 1.3).
/// </summary>
public static class SystemBars
{
    public static event Action<bool>? AppearanceChanged;

    public static bool IsLight { get; private set; }

    public static void Report(bool isLight)
    {
        IsLight = isLight;
        AppearanceChanged?.Invoke(isLight);
    }
}
