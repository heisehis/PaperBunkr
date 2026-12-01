using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels.Home;

public sealed partial class SpotlightPanelViewModel : ObservableObject
{
    public SpotlightPanelViewModel(SpotlightIssueSample sample) => Sample = sample;

    public SpotlightIssueSample Sample { get; }

    [ObservableProperty]
    private bool _isOpen;

    public string Tooltip => string.IsNullOrWhiteSpace(Sample.SeriesName) ? Sample.Title : $"{Sample.SeriesName} · {Sample.Title}";
}
