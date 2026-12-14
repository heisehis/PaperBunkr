using System;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class TagPillViewModel : ObservableObject
{
    private readonly Action<string> _search;
    private readonly Action<IssueTagWeight>? _reweight;

    public TagPillViewModel(string value, string? category, IssueTagWeight weight, Action<string> search, Action<IssueTagWeight>? reweight, bool isGenerated = false)
    {
        Value = value;
        Category = category ?? "Uncategorized";
        _weight = weight;
        _search = search;
        _reweight = reweight;
        IsGenerated = isGenerated;
    }

    public string Value { get; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasImage))]
    private string? _imagePath;

    public bool HasImage => ImagePath is not null;

    public ComicMetadataEntityKind? EntityKind { get; init; }

    public Action<string>? SearchLibrary { get; init; }

    public bool CanSearchLibrary => SearchLibrary is not null;

    [RelayCommand]
    private void SearchInLibrary() => SearchLibrary?.Invoke(Value);

    public string Category { get; }

    public bool IsSpoiler { get; init; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsBlurred), nameof(Hint))]
    private bool _isRevealed;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasParent))]
    private string? _parent;

    public bool HasParent => !string.IsNullOrEmpty(Parent);

    public bool IsBlurred => IsSpoiler && !IsRevealed;

    public bool IsCore => Weight == IssueTagWeight.Core;

    public bool IsDefining => Weight == IssueTagWeight.Defining;

    public bool IsRecurrent => Weight == IssueTagWeight.Recurrent;

    public bool IsIncidental => Weight == IssueTagWeight.Incidental;

    public string Hint => IsBlurred
        ? "Spoiler, click to show"
        : (IsWeighted ? $"{Weight} · " : string.Empty) + (EntityKind is null ? $"Search library for {Value}" : $"Open {Value}");

    [RelayCommand]
    private void Activate()
    {
        if (IsBlurred)
        {
            IsRevealed = true;
        }
        else
        {
            _search(Value);
        }
    }

    public bool IsGenerated { get; }

    public bool CanRemove => !IsGenerated;

    public string Tooltip => IsGenerated ? $"Generated from {Category.ToLowerInvariant()} metadata" : "User tag";

    [ObservableProperty]
    private IssueTagWeight _weight;

    public bool CanReweight => _reweight is not null;

    public FontWeight TextWeight => Weight is IssueTagWeight.Core or IssueTagWeight.Defining ? FontWeight.Bold : FontWeight.SemiBold;

    public double WeightOpacity => Weight switch
    {
        IssueTagWeight.Core => 1.0,
        IssueTagWeight.Defining => 0.9,
        IssueTagWeight.Recurrent => 0.8,
        IssueTagWeight.Incidental => 0.55,
        _ => 1.0,
    };

    public string WeightClass => Weight.ToString().ToLowerInvariant();

    public bool IsWeighted => Weight != IssueTagWeight.Unset;

    partial void OnWeightChanged(IssueTagWeight value)
    {
        OnPropertyChanged(nameof(TextWeight));
        OnPropertyChanged(nameof(WeightOpacity));
        OnPropertyChanged(nameof(WeightClass));
        OnPropertyChanged(nameof(IsWeighted));
        OnPropertyChanged(nameof(IsCore));
        OnPropertyChanged(nameof(IsDefining));
        OnPropertyChanged(nameof(IsRecurrent));
        OnPropertyChanged(nameof(IsIncidental));
        OnPropertyChanged(nameof(Hint));
    }

    [RelayCommand]
    private void Search() => _search(Value);

    [RelayCommand]
    private void SetWeight(IssueTagWeight weight)
    {
        if (_reweight is null)
        {
            return;
        }

        _reweight(weight);
        Weight = weight;
    }
}
