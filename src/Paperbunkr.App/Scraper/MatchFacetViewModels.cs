using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.Scraper;

public sealed class MatchCandidateCollection : System.Collections.ObjectModel.ObservableCollection<ComicVineMatchCandidateViewModel>
{
    public void ReplaceAll(IEnumerable<ComicVineMatchCandidateViewModel> items)
    {
        Items.Clear();
        foreach (var item in items)
        {
            Items.Add(item);
        }

        OnPropertyChanged(new System.ComponentModel.PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new System.ComponentModel.PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new System.Collections.Specialized.NotifyCollectionChangedEventArgs(System.Collections.Specialized.NotifyCollectionChangedAction.Reset));
    }
}

public sealed partial class MatchFacetViewModel : ObservableObject
{
    private readonly Action _changed;

    public MatchFacetViewModel(string group, string value, int count, Action changed)
    {
        Group = group;
        Value = value;
        Count = count;
        _changed = changed;
    }

    public string Group { get; }

    public string Value { get; }

    public int Count { get; }

    public string ChipText => Value;

    [ObservableProperty]
    private bool _isActive;

    partial void OnIsActiveChanged(bool value) => _changed();

    [RelayCommand]
    private void Toggle() => IsActive = !IsActive;
}

public sealed class MatchFacetGroupViewModel(string title, IReadOnlyList<MatchFacetViewModel> facets)
{
    public string Title { get; } = title;

    public IReadOnlyList<MatchFacetViewModel> Facets { get; } = facets;
}

public sealed partial class MatchColumnViewModel : ObservableObject
{
    private readonly Action _changed;

    public MatchColumnViewModel(string key, string header, bool isVisible, Action changed)
    {
        Key = key;
        Header = header;
        _isVisible = isVisible;
        _changed = changed;
    }

    public string Key { get; }

    public string Header { get; }

    [ObservableProperty]
    private bool _isVisible;

    partial void OnIsVisibleChanged(bool value) => _changed();
}

public sealed partial class MatchIssueRowViewModel : ObservableObject
{
    public MatchIssueRowViewModel(Paperbunkr.Data.ComicVine.Scraping.ComicVineIssueSummary summary, bool isBookIssue)
    {
        Summary = summary;
        IsBookIssue = isBookIssue;
    }

    public Paperbunkr.Data.ComicVine.Scraping.ComicVineIssueSummary Summary { get; }

    public bool IsBookIssue { get; }

    public string NumberText => Summary.IssueNumber ?? string.Empty;

    public string TitleText => string.IsNullOrWhiteSpace(Summary.Name) ? "Untitled" : Summary.Name;
}
