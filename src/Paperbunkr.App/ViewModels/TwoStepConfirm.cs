using System;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.ViewModels;

public partial class TwoStepConfirm : ObservableObject
{
    private static readonly TimeSpan ConfirmWindow = TimeSpan.FromSeconds(3);

    private readonly string _idleLabel;
    private readonly string _armedLabel;
    private readonly Action _onConfirmed;
    private DispatcherTimer? _revertTimer;

    public TwoStepConfirm(Action onConfirmed, string idleLabel = "Remove", string armedLabel = "Confirm remove?")
    {
        _onConfirmed = onConfirmed;
        _idleLabel = idleLabel;
        _armedLabel = armedLabel;
        _label = idleLabel;
    }

    [ObservableProperty]
    private string _label;

    partial void OnLabelChanged(string value) => OnPropertyChanged(nameof(IsArmed));

    public bool IsArmed => Label == _armedLabel;

    [RelayCommand]
    private void Trigger()
    {
        if (!IsArmed)
        {
            Label = _armedLabel;
            _revertTimer?.Stop();
            _revertTimer = new DispatcherTimer { Interval = ConfirmWindow };
            _revertTimer.Tick += (_, _) => Cancel();
            _revertTimer.Start();
            return;
        }

        Cancel();
        _onConfirmed();
    }

    public void Cancel()
    {
        _revertTimer?.Stop();
        _revertTimer = null;
        Label = _idleLabel;
    }
}
