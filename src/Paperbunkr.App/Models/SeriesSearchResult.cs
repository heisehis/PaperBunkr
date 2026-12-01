using CommunityToolkit.Mvvm.ComponentModel;

namespace Paperbunkr.App.Models;

public sealed partial class SeriesSearchResult : ObservableObject, ISelectableCard
{
    public required int SeriesId { get; init; }
    public required string Name { get; init; }

    public string? OtherContinuities { get; init; }

    public bool HasOtherContinuities => !string.IsNullOrEmpty(OtherContinuities);

    public int Id => SeriesId;

    [ObservableProperty]
    private bool _isSelected;
}
