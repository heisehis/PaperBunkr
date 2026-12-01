using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.Models;

public partial class DetailMetaBadgeGroup : ObservableObject
{
    private const int Cap = 3;

    private readonly IReadOnlyList<DetailMetaBadge> _all;

    public DetailMetaBadgeGroup(IReadOnlyList<DetailMetaBadge> all) => _all = all;

    [ObservableProperty]
    private bool _isExpanded;

    public IReadOnlyList<DetailMetaBadge> Visible => IsExpanded ? _all : _all.Take(Cap).ToList();

    public IReadOnlyList<DetailMetaBadge> All => _all;

    public int TotalCount => _all.Count;

    public int OverflowCount => System.Math.Max(0, _all.Count - Cap);

    public bool HasOverflow => OverflowCount > 0;

    public string MoreLabel => IsExpanded ? "show less" : $"+{OverflowCount} more";

    partial void OnIsExpandedChanged(bool value)
    {
        OnPropertyChanged(nameof(Visible));
        OnPropertyChanged(nameof(MoreLabel));
    }

    [RelayCommand]
    private void ToggleExpand() => IsExpanded = !IsExpanded;
}
