using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels;

public partial class PluginGroupRowViewModel : ViewModelBase
{
    private readonly System.Action _onChanged;

    public PluginGroupRowViewModel(string label, IReadOnlyList<IssueCardSample> books, int? suggestedKeepIssueId, System.Action onChanged)
    {
        Label = label;
        Books = books;
        _onChanged = onChanged;

        int keepId = suggestedKeepIssueId ?? (books.Count > 0 ? books[0].Id : 0);
        _selectedKeepIssueId = keepId;
        foreach (var book in books)
        {
            book.IsSelected = book.Id == keepId;
        }
    }

    public string Label { get; }

    public IReadOnlyList<IssueCardSample> Books { get; }

    [ObservableProperty]
    private int _selectedKeepIssueId;

    [RelayCommand]
    private void SelectKeep(IssueCardSample book)
    {
        SelectedKeepIssueId = book.Id;
        foreach (var b in Books)
        {
            b.IsSelected = b.Id == book.Id;
        }

        _onChanged();
    }

    [ObservableProperty]
    private bool _isSkipped;

    partial void OnIsSkippedChanged(bool value) => _onChanged();

    public int DeleteCount => IsSkipped ? 0 : Books.Count - 1;
}
