using System;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.ViewModels;

public partial class EmptySeriesRowViewModel : ViewModelBase
{
    private readonly Action _onDismiss;
    private readonly Action? _onRestore;

    public EmptySeriesRowViewModel(int seriesId, string displayLabel, Action onRemove, Action onDismiss, Action? onRestore = null)
    {
        SeriesId = seriesId;
        DisplayLabel = displayLabel;
        _onDismiss = onDismiss;
        _onRestore = onRestore;
        DeleteConfirm = new TwoStepConfirm(onRemove);
    }

    public int SeriesId { get; }

    public string DisplayLabel { get; }

    public TwoStepConfirm DeleteConfirm { get; }

    public bool IsDismissed => _onRestore is not null;

    [RelayCommand]
    private void Dismiss()
    {
        DeleteConfirm.Cancel();
        _onDismiss();
    }

    [RelayCommand]
    private void Restore()
    {
        DeleteConfirm.Cancel();
        _onRestore?.Invoke();
    }
}
