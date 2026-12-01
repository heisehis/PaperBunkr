using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.Metadata.Manga;

namespace Paperbunkr.App.ViewModels;

public sealed partial class MangaFieldRowViewModel : ViewModelBase
{
    private readonly Action<MangaFieldRowViewModel>? _unlock;

    public MangaFieldRowViewModel(MangaField field, string text, string? reviewNote, bool isLocked, Action<MangaFieldRowViewModel>? unlock = null)
    {
        Field = field;
        _text = text;
        OriginalText = text;
        ReviewNote = reviewNote;
        _isLocked = isLocked;
        _unlock = unlock;
    }

    public MangaField Field { get; }

    public string Key => Field.Key;

    public string Label => Field.Label;

    public string OriginalText { get; }

    [ObservableProperty]
    private string _text;

    [ObservableProperty]
    private IReadOnlyList<string> _suggestions = Array.Empty<string>();

    public bool IsMultiValue => Field.Kind == MangaFieldKind.Credit;

    public string Hint => Field.Kind switch
    {
        MangaFieldKind.Credit => "Names, separated by commas",
        MangaFieldKind.Tags => "Separated by commas",
        _ => string.Empty,
    };

    public string? ReviewNote { get; }

    public bool HasReviewNote => !string.IsNullOrEmpty(ReviewNote);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LockTooltip))]
    private bool _isLocked;

    public string LockTooltip => IsLocked ? "Set by you. A provider refresh will not change it. Click to let providers update it again." : string.Empty;

    [RelayCommand]
    private void Unlock()
    {
        IsLocked = false;
        _unlock?.Invoke(this);
    }
}
