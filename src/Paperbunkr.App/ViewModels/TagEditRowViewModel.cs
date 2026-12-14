using System;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class TagEditRowViewModel : ObservableObject
{
    public TagEditRowViewModel(string value, string? category, IssueTagWeight weight, bool isSpoiler = false)
    {
        Value = value;
        IsSpoiler = isSpoiler;
        _category = category ?? string.Empty;
        _weight = weight;
    }

    public string Value { get; }

    public bool IsSpoiler { get; }

    [ObservableProperty]
    private string _category;

    [ObservableProperty]
    private IssueTagWeight _weight;

    public string WeightText
    {
        get => Weight.ToString();
        set
        {
            if (Enum.TryParse<IssueTagWeight>(value, out var parsed))
            {
                Weight = parsed;
            }
        }
    }

    private static readonly string[] WeightNamesCache = Enum.GetNames<IssueTagWeight>();

    public string[] WeightNames => WeightNamesCache;

    partial void OnWeightChanged(IssueTagWeight value)
    {
        OnPropertyChanged(nameof(WeightText));
        OnPropertyChanged(nameof(IsIncidental));
        OnPropertyChanged(nameof(IsRecurrent));
        OnPropertyChanged(nameof(IsDefining));
        OnPropertyChanged(nameof(IsCore));
    }

    public bool IsIncidental => Weight == IssueTagWeight.Incidental;
    public bool IsRecurrent => Weight == IssueTagWeight.Recurrent;
    public bool IsDefining => Weight == IssueTagWeight.Defining;
    public bool IsCore => Weight == IssueTagWeight.Core;

    [RelayCommand]
    private void SetWeightByName(string? name)
    {
        if (Enum.TryParse<IssueTagWeight>(name, out var parsed))
        {
            Weight = Weight == parsed ? IssueTagWeight.Unset : parsed;
        }
    }

    [RelayCommand]
    private void SetWeight(IssueTagWeight weight) => Weight = weight;
}
