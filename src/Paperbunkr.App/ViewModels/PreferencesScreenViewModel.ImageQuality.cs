using System;
using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class PreferencesScreenViewModel
{
    [ObservableProperty]
    private bool _defaultAutoLevels;

    [ObservableProperty]
    private int _defaultSharpen;

    [ObservableProperty]
    private bool _autoCropMargins;

    [ObservableProperty]
    private bool _infoPanelShowSummary;

    partial void OnInfoPanelShowSummaryChanged(bool value) => PersistComfort(s => s.InfoPanelShowSummary = value);

    partial void OnDefaultAutoLevelsChanged(bool value) => PersistComfort(s => s.DefaultAutoLevels = value);

    partial void OnDefaultSharpenChanged(int value) => PersistComfort(s => s.DefaultSharpen = Math.Clamp(value, 0, 3));

    partial void OnAutoCropMarginsChanged(bool value) => PersistComfort(s => s.AutoCropMargins = value);

    private void LoadImageQualitySettings(AppSettings settings)
    {
        DefaultAutoLevels = settings.DefaultAutoLevels;
        DefaultSharpen = settings.DefaultSharpen;
        AutoCropMargins = settings.AutoCropMargins;
        InfoPanelShowSummary = settings.InfoPanelShowSummary;
    }
}
