using Avalonia;
using Avalonia.Styling;
using Paperbunkr.Mobile.Core.Data;

namespace Paperbunkr.Mobile.Services;

public enum ThemePreference
{
    System,
    Light,
    Dark,
}

public sealed class ThemeService(Application application, SettingsRepository settings)
{
    public ThemePreference Current { get; private set; } = ThemePreference.System;

    public event EventHandler? Changed;

    public void Initialize()
    {
        Current = settings.GetEnum(SettingKeys.Theme, ThemePreference.System);
        Apply();
    }

    public void SetPreference(ThemePreference preference)
    {
        if (!Enum.IsDefined(preference))
            throw new ArgumentOutOfRangeException(nameof(preference));
        Current = preference;
        settings.SetEnum(SettingKeys.Theme, preference);
        Apply();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Apply() => application.RequestedThemeVariant = Current switch
    {
        ThemePreference.Light => ThemeVariant.Light,
        ThemePreference.Dark => ThemeVariant.Dark,
        _ => ThemeVariant.Default,
    };
}
