using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.ViewModels;

public sealed partial class EventMapViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressLineLabel))]
    private bool _showProgressLine = true;

    public string ProgressLineLabel => ShowProgressLine ? "Hide progress line" : "Show progress line";

    public bool CanSaveImage => HasMap && (IsMapMode || IsMatrixMode);

    public event Action? SaveImageRequested;

    [RelayCommand]
    private void ToggleProgressLine() => ShowProgressLine = !ShowProgressLine;

    [RelayCommand]
    private void SaveAsImage() => SaveImageRequested?.Invoke();

    internal void RaiseActivityAlert(Paperbunkr.App.Models.ActivityAlert alert) => _activity.RaiseAlert(alert);

    partial void OnShowProgressLineChanged(bool value)
    {
        if (_applyingRoomSettings)
        {
            return;
        }

        if (!_roomSettingsLoaded)
        {
            _progressLineChangedBeforeLoad = true;
        }
        else
        {
            _ = SaveRoomSettingsAsync();
        }
    }
}
