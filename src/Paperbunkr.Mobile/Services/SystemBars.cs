namespace Paperbunkr.Mobile.Services;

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
