using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public sealed partial class TimelineSectionViewModel : ObservableObject
{
    public required string Label { get; init; }

    public string? CommonlyCitedRange { get; init; }

    public bool HasCommonlyCitedRange => !string.IsNullOrEmpty(CommonlyCitedRange);

    public ComicAge Era { get; init; } = ComicAge.Modern;

    public bool IsPlatinum => Era == ComicAge.Platinum;

    public bool IsGolden => Era == ComicAge.Golden;

    public bool IsSilver => Era == ComicAge.Silver;

    public bool IsBronze => Era == ComicAge.Bronze;

    public bool IsModern => Era == ComicAge.Modern;

    public ObservableCollection<TimelineIssueCard> Issues { get; } = new();

    public bool HasUnread => Issues.Any(i => i.IsUnread);

    public int IssueCount => Issues.Count;

    public int ReadCount => Issues.Count(i => !i.IsUnread);

    public double ReadFraction => Issues.Count == 0 ? 0 : (double)ReadCount / Issues.Count;

    public string HeaderLabel
    {
        get
        {
            var years = Issues.Select(i => i.Year).OfType<int>().ToList();
            string span = years.Count == 0 ? string.Empty
                : years.Min() == years.Max() ? years.Min().ToString(CultureInfo.InvariantCulture)
                : $"{years.Min().ToString(CultureInfo.InvariantCulture)}–{years.Max().ToString(CultureInfo.InvariantCulture)}";
            return span.Length == 0 ? Label : $"{Label} · {span}";
        }
    }

    public string CountsLabel => $"{(IssueCount == 1 ? "1 issue" : $"{IssueCount:N0} issues")} · {ReadCount:N0} read";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsExpanded))]
    private bool _isFolded;

    public bool IsExpanded => !IsFolded;

    [RelayCommand]
    private void ToggleFold() => IsFolded = !IsFolded;
}
