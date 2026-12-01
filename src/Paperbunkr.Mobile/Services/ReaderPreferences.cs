using Paperbunkr.Mobile.Core.Data;
using Paperbunkr.Mobile.Core.Library;

namespace Paperbunkr.Mobile.Services;

/// <summary>Page-turn animation choices (design §4 "Page turns"). Deviation: the desktop also offers Vertical, Book and Curl.</summary>
public enum PageTurnAnimation
{
    None,
    Slide,
    Crossfade,
}

/// <summary>
/// The Settings > Reader defaults, stored in <c>Settings</c>. Defaults: direction left to right (CE
/// <c>DisplayWorkspace.RightToLeftReading = false</c>), fit width (CE <c>BookPageLayout.cs:76</c>
/// <c>PageDisplayMode = ImageFitMode.FitWidth</c>), Slide page turns (design §4; deviation: CE's default effect is Fade,
/// <c>DisplayWorkspace.cs:238</c>), keep the screen on while reading (design §5 Reader: "screen kept on while the reader is
/// open"). The reader reads these from slice 3 (steps 3.1 and 3.2), which adds fit modes, page-turn animation and the reader
/// window; slice 1 stores them.
/// </summary>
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
