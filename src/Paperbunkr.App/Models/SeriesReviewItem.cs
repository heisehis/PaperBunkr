using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed record ContentTypeEvidenceChip(string Text, string ToolTip);

public partial class SeriesReviewItem : ObservableObject
{
    public int SeriesId { get; init; }

    public string SeriesName { get; init; } = string.Empty;

    public int? CoverIssueId { get; init; }

    public string CurrentLabel { get; init; } = "Unknown";

    public ContentType? Suggestion { get; init; }

    public string SuggestionLabel => Suggestion?.ToString() ?? string.Empty;

    public bool HasSuggestion => Suggestion is not null;

    public double? Confidence { get; init; }

    public string ConfidenceLabel => Confidence is double c ? $"{c:P0}" : string.Empty;

    public bool IsConflict { get; init; }

    public bool IsHighConfidence { get; init; }

    public string StatusLabel { get; init; } = string.Empty;

    public IReadOnlyList<ContentTypeEvidenceChip> Chips { get; init; } = System.Array.Empty<ContentTypeEvidenceChip>();

    public bool HasChips => Chips.Count > 0;

    public string ChipSummary => string.Join(" · ", System.Linq.Enumerable.Select(Chips, c => c.Text));

    public bool IsAutoClassified { get; init; }

    [ObservableProperty]
    private bool _isExpanded;

    [RelayCommand]
    private void ToggleExpanded() => IsExpanded = !IsExpanded;
}
