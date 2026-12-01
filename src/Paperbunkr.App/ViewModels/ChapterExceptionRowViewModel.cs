using System;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.ViewModels;

public sealed partial class ChapterExceptionRowViewModel : ViewModelBase
{
    private readonly Action<ChapterExceptionRowViewModel> _reset;

    public ChapterExceptionRowViewModel(string key, string label, string seriesValueText, Action<ChapterExceptionRowViewModel> reset)
    {
        Key = key;
        Label = label;
        SeriesValueText = seriesValueText;
        _reset = reset;
    }

    public string Key { get; }

    public string Label { get; }

    public string SeriesValueText { get; }

    [RelayCommand]
    private void Reset() => _reset(this);
}
