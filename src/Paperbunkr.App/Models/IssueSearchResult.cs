using CommunityToolkit.Mvvm.ComponentModel;

namespace Paperbunkr.App.Models;

public partial class IssueSearchResult : ObservableObject, ISelectableCard
{
    public int IssueId { get; init; }

    public int SeriesId { get; init; }

    public string DisplayLabel { get; init; } = string.Empty;

    public int Id => IssueId;

    [ObservableProperty]
    private bool _isSelected;
}
