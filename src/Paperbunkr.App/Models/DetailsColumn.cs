using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed partial class DetailsColumn : ObservableObject
{
    public required IssueListSortField Field { get; init; }

    public required string DisplayName { get; init; }

    [ObservableProperty]
    private double _width = 150;

    [ObservableProperty]
    private bool _isVisible;

    [RelayCommand]
    private void ToggleVisible() => IsVisible = !IsVisible;
}
