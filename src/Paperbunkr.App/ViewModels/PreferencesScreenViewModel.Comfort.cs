using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.App.Services.Reader;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class PreferencesScreenViewModel
{
    [ObservableProperty]
    private bool _showSessionHud;

    [ObservableProperty]
    private bool _breakNudgesEnabled;

    [ObservableProperty]
    private int _breakNudgeIntervalMinutes = 20;

    [ObservableProperty]
    private bool _warmShiftEnabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WarmShiftStartText))]
    private int _warmShiftStartMinutes = 1260;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WarmShiftEndText))]
    private int _warmShiftEndMinutes = 420;

    [ObservableProperty]
    private int _warmShiftStrength = 40;

    public string WarmShiftStartText
    {
        get => WarmShiftSchedule.Format(WarmShiftStartMinutes);
        set { if (WarmShiftSchedule.TryParse(value, out int minutes)) WarmShiftStartMinutes = minutes; }
    }

    public string WarmShiftEndText
    {
        get => WarmShiftSchedule.Format(WarmShiftEndMinutes);
        set { if (WarmShiftSchedule.TryParse(value, out int minutes)) WarmShiftEndMinutes = minutes; }
    }

    public IReadOnlyList<string> WarmShiftTimeChoices => WarmShiftSchedule.HalfHourChoices;

    [ObservableProperty]
    private bool _guidedViewOnOpen;

    [ObservableProperty]
    private bool _smartDoubleClickZoom = true;

    partial void OnGuidedViewOnOpenChanged(bool value) => PersistComfort(s => s.GuidedViewOnOpen = value);

    partial void OnSmartDoubleClickZoomChanged(bool value) => PersistComfort(s => s.SmartDoubleClickZoom = value);

    private void LoadComfortSettings(AppSettings settings)
    {
        GuidedViewOnOpen = settings.GuidedViewOnOpen;
        SmartDoubleClickZoom = settings.SmartDoubleClickZoom;
        ShowSessionHud = settings.ShowSessionHud;
        BreakNudgesEnabled = settings.BreakNudgesEnabled;
        BreakNudgeIntervalMinutes = settings.BreakNudgeIntervalMinutes;
        WarmShiftEnabled = settings.WarmShiftEnabled;
        WarmShiftStartMinutes = settings.WarmShiftStartMinutes;
        WarmShiftEndMinutes = settings.WarmShiftEndMinutes;
        WarmShiftStrength = settings.WarmShiftStrength;
    }

    partial void OnShowSessionHudChanged(bool value) => PersistComfort(s => s.ShowSessionHud = value);

    partial void OnBreakNudgesEnabledChanged(bool value) => PersistComfort(s => s.BreakNudgesEnabled = value);

    partial void OnBreakNudgeIntervalMinutesChanged(int value) => PersistComfort(s => s.BreakNudgeIntervalMinutes = Math.Clamp(value, 10, 60));

    partial void OnWarmShiftEnabledChanged(bool value) => PersistComfort(s => s.WarmShiftEnabled = value);

    partial void OnWarmShiftStartMinutesChanged(int value) => PersistComfort(s => s.WarmShiftStartMinutes = value);

    partial void OnWarmShiftEndMinutesChanged(int value) => PersistComfort(s => s.WarmShiftEndMinutes = value);

    partial void OnWarmShiftStrengthChanged(int value) => PersistComfort(s => s.WarmShiftStrength = Math.Clamp(value, 0, 100));

    private void PersistComfort(Action<AppSettings> apply)
    {
        PersistBehaviorSetting(apply);
        if (!_suppressBehaviorApply)
        {
            ReaderDisplaySettingsChanged?.Invoke();
        }
    }
}
