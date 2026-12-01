using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.ViewModels;

public partial class DetailBandGroupViewModel : ViewModelBase
{
    public const int Cap = 12;

    private readonly IReadOnlyList<TagPillViewModel> _visible;
    private readonly IReadOnlyList<TagPillViewModel> _hidden;

    public DetailBandGroupViewModel(string label, IReadOnlyList<TagPillViewModel> chips, IReadOnlyList<TagPillViewModel>? hidden = null, string? hiddenNoun = null)
    {
        Label = label;
        _visible = chips;
        _hidden = hidden ?? Array.Empty<TagPillViewModel>();
        HiddenNoun = hiddenNoun ?? "hidden";
        Chips = new ObservableCollection<TagPillViewModel>();
        Rebuild();
    }

    public DetailBandGroupViewModel(IReadOnlyList<TagPillViewModel> writers, IReadOnlyList<TagPillViewModel> artists, Action fullCredits)
    {
        Label = "Credits";
        IsCreditsGroup = true;
        Writers = new ObservableCollection<TagPillViewModel>(writers);
        Artists = new ObservableCollection<TagPillViewModel>(artists);
        _visible = Array.Empty<TagPillViewModel>();
        _hidden = Array.Empty<TagPillViewModel>();
        HiddenNoun = "hidden";
        Chips = new ObservableCollection<TagPillViewModel>();
        FullCreditsCommand = new RelayCommand(fullCredits);
    }

    public string Label { get; }

    public bool IsCreditsGroup { get; }

    public ObservableCollection<TagPillViewModel>? Writers { get; }

    public ObservableCollection<TagPillViewModel>? Artists { get; }

    public IRelayCommand? FullCreditsCommand { get; }

    public bool HasWriters => Writers is { Count: > 0 };
    public bool HasArtists => Artists is { Count: > 0 };

    public ObservableCollection<TagPillViewModel> Chips { get; }

    [ObservableProperty]
    private bool _isExpanded;

    [ObservableProperty]
    private bool _showHidden;

    public int HiddenCount => _hidden.Count;

    public bool HasHidden => _hidden.Count > 0;

    public string HiddenNoun { get; }

    public string RevealHint => ShowHidden ? $"hide {HiddenCount} import ID{(HiddenCount == 1 ? "" : "s")}" : $"{HiddenCount} {HiddenNoun} — import IDs";

    private IReadOnlyList<TagPillViewModel> Effective => ShowHidden ? _visible.Concat(_hidden).ToList() : _visible;

    public int OverflowCount => Math.Max(0, Effective.Count - Cap);

    public bool HasOverflow => OverflowCount > 0;

    public string MoreLabel => IsExpanded ? "show less" : $"+{OverflowCount} more";

    partial void OnIsExpandedChanged(bool value) => Rebuild();

    partial void OnShowHiddenChanged(bool value)
    {
        Rebuild();
        OnPropertyChanged(nameof(RevealHint));
    }

    [RelayCommand]
    private void ToggleExpand() => IsExpanded = !IsExpanded;

    [RelayCommand]
    private void ToggleHidden() => ShowHidden = !ShowHidden;

    private void Rebuild()
    {
        Chips.Clear();
        IEnumerable<TagPillViewModel> take = IsExpanded ? Effective : Effective.Take(Cap);
        foreach (var chip in take)
        {
            Chips.Add(chip);
        }

        OnPropertyChanged(nameof(OverflowCount));
        OnPropertyChanged(nameof(HasOverflow));
        OnPropertyChanged(nameof(MoreLabel));
    }
}
