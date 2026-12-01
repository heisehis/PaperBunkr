using Paperbunkr.Mobile.Core.Data;
using Paperbunkr.Mobile.Core.Library;

namespace Paperbunkr.Mobile.Services;

public enum PageTurnAnimation
{
    None,
    Slide,
    Crossfade,
}

public sealed class ReaderPreferences(SettingsRepository settings)
{
    public ReadingDirection DefaultDirection
    {
        get => settings.GetEnum(SettingKeys.DefaultDirection, ReadingDirection.LeftToRight);
        set => settings.SetEnum(SettingKeys.DefaultDirection, value);
    }

    public FitMode DefaultFit
    {
        get => settings.GetEnum(SettingKeys.DefaultFit, FitMode.FitWidth);
        set => settings.SetEnum(SettingKeys.DefaultFit, value);
    }

    public PageTurnAnimation PageTurn
    {
        get => settings.GetEnum(SettingKeys.PageTurnAnimation, PageTurnAnimation.Slide);
        set => settings.SetEnum(SettingKeys.PageTurnAnimation, value);
    }

    public bool KeepScreenOn
    {
        get => settings.GetBool(SettingKeys.KeepScreenOn, fallback: true);
        set => settings.SetBool(SettingKeys.KeepScreenOn, value);
    }
}
