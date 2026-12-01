using CommunityToolkit.Mvvm.ComponentModel;

namespace Paperbunkr.App.Models;

public sealed partial class IssueBookmarkSummary : ObservableObject
{
    public int Id { get; init; }

    public int PageNumber { get; init; }

    [ObservableProperty]
    private string _label = string.Empty;

    [ObservableProperty]
    private bool _isEditing;

    [ObservableProperty]
    private string _editText = string.Empty;
}
