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

/// <summary>
/// Appearance (design §4): follows the system's dark/light setting unless Settings overrides it. Selects the matching token
/// dictionary (<c>MobileTokens.axaml</c> Dark = the desktop default, Light = Daylight) through Avalonia's
/// <see cref="Application.RequestedThemeVariant"/>; <see cref="ThemeVariant.Default"/> tracks the platform, which Avalonia's Android
/// backend updates on a UI-mode configuration change (the activity handles <c>UiMode</c> itself, so it isn't recreated).
/// </summary>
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
