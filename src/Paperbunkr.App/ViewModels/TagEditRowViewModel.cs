using System;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class TagEditRowViewModel : ObservableObject
{
    public TagEditRowViewModel(string value, string? category, IssueTagWeight weight)
    {
        Value = value;
        _category = category ?? string.Empty;
        _weight = weight;
    }

    public string Value { get; }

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

    partial void OnWeightChanged(IssueTagWeight value) => OnPropertyChanged(nameof(WeightText));

    [RelayCommand]
    private void SetWeight(IssueTagWeight weight) => Weight = weight;
}
