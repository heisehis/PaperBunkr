using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public partial class ContinuitySuggestionRowViewModel : ViewModelBase
{
    private readonly Action<ContinuitySuggestionRowViewModel> _onAccept;
    private readonly Action<ContinuitySuggestionRowViewModel> _onDismiss;
    private readonly Action? _onSelectionChanged;

    public ContinuitySuggestionRowViewModel(ContinuitySuggestion suggestion, Action<ContinuitySuggestionRowViewModel> onAccept, Action<ContinuitySuggestionRowViewModel> onDismiss, Action? onSelectionChanged = null)
    {
        Suggestion = suggestion;
        _onAccept = onAccept;
        _onDismiss = onDismiss;
        _onSelectionChanged = onSelectionChanged;
    }

    public ContinuitySuggestion Suggestion { get; }

    public string SeriesName => Suggestion.Series.Name;

    public IReadOnlyList<string> CoverKeys { get; set; } = Array.Empty<string>();

    public string UniverseLabel => Suggestion.UniverseLabel;

    public string Reason => Suggestion.Reason;

    public bool IsStrong => Suggestion.Strength == FormatSignalStrength.Strong;

    [ObservableProperty]
    private bool _isSelected;

    partial void OnIsSelectedChanged(bool value) => _onSelectionChanged?.Invoke();

    [RelayCommand]
    private void Accept() => _onAccept(this);

    [RelayCommand]
    private void Dismiss() => _onDismiss(this);
}
