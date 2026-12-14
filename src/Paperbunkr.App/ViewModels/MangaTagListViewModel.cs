using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.Metadata.Manga;

namespace Paperbunkr.App.ViewModels;

public sealed partial class MangaTagListViewModel : ViewModelBase
{
    private readonly Action<string> _unlock;

    public MangaTagListViewModel(string key, string label, string defaultCategory, Action<string> unlock)
    {
        Key = key;
        Label = label;
        DefaultCategory = defaultCategory;
        _unlock = unlock;
    }

    public string Key { get; }

    public string Label { get; }

    public string DefaultCategory { get; }

    [ObservableProperty]
    private IReadOnlyList<string> _suggestions = Array.Empty<string>();

    [ObservableProperty]
    private IReadOnlyList<string> _categorySuggestions = Array.Empty<string>();

    public ObservableCollection<TagEditRowViewModel> Rows { get; } = new();

    public bool HasRows => Rows.Count > 0;

    [ObservableProperty]
    private string _addText = string.Empty;

    [ObservableProperty]
    private string? _reviewNote;

    public bool HasReviewNote => !string.IsNullOrEmpty(ReviewNote);

    partial void OnReviewNoteChanged(string? value) => OnPropertyChanged(nameof(HasReviewNote));

    [ObservableProperty]
    private bool _isLocked;

    public void Load(IEnumerable<MangaTagValue> tags, bool isLocked, string? reviewNote)
    {
        Rows.Clear();
        foreach (var tag in tags)
        {
            Rows.Add(new TagEditRowViewModel(tag.Value, tag.Category, tag.Weight, tag.IsSpoiler));
        }

        AddText = string.Empty;
        IsLocked = isLocked;
        ReviewNote = reviewNote;
        OnPropertyChanged(nameof(HasRows));
    }

    public List<MangaTagValue> ToValues() =>
        Rows.Select(r => new MangaTagValue(r.Value, string.IsNullOrWhiteSpace(r.Category) ? DefaultCategory : r.Category.Trim(), r.Weight, r.IsSpoiler)).ToList();

    public string Signature => string.Join('␞', Rows.Select(r => $"{r.Value}␟{r.Category}␟{(int)r.Weight}")) + "␝" + AddText;

    [RelayCommand]
    private void Add()
    {
        foreach (string name in CreatorResolver.ParseNames(AddText))
        {
            if (!Rows.Any(r => string.Equals(r.Value, name, StringComparison.OrdinalIgnoreCase)))
            {
                Rows.Add(new TagEditRowViewModel(name, DefaultCategory, IssueTagWeight.Unset));
            }
        }

        AddText = string.Empty;
        OnPropertyChanged(nameof(HasRows));
    }

    [RelayCommand]
    private void Remove(TagEditRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            Rows.Remove(row);
            OnPropertyChanged(nameof(HasRows));
        });
    }

    [RelayCommand]
    private void Unlock()
    {
        IsLocked = false;
        _unlock(Key);
    }
}
