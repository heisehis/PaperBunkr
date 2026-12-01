using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.Models;

public sealed partial class BookTocGroup : ObservableObject
{
    public string? PartTitle { get; init; }

    public ObservableCollection<BookChapterSummary> Chapters { get; } = new();

    [ObservableProperty]
    private bool _isExpanded = true;

    [RelayCommand]
    private void ToggleExpanded() => IsExpanded = !IsExpanded;
}
