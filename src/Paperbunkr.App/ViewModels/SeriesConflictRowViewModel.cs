using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.ViewModels;

public enum ConflictBulkAction
{
    KeepAllSeparate,
    MergeAboveNinetyPercent,
}

public partial class SeriesConflictRowViewModel : ViewModelBase
{
    public const double BulkMergeThreshold = 0.90;

    private readonly Action<SeriesConflictRowViewModel> _onMerge;
    private readonly Action<SeriesConflictRowViewModel> _onKeepSeparate;

    public SeriesConflictRowViewModel(
        string incomingName,
        string matchedName,
        double similarity,
        Action<SeriesConflictRowViewModel> onMerge,
        Action<SeriesConflictRowViewModel> onKeepSeparate)
    {
        IncomingName = incomingName;
        MatchedName = matchedName;
        Similarity = similarity;
        SimilarityLabel = $"{similarity:P0} match";
        _onMerge = onMerge;
        _onKeepSeparate = onKeepSeparate;
    }

    public string IncomingName { get; }

    public string MatchedName { get; }

    public double Similarity { get; }

    public string SimilarityLabel { get; }

    [ObservableProperty]
    private bool _isResolved;

    [ObservableProperty]
    private string? _resolutionLabel;

    [RelayCommand]
    private void Merge()
    {
        _onMerge(this);
        IsResolved = true;
        ResolutionLabel = "Merged";
    }

    [RelayCommand]
    private void KeepSeparate()
    {
        _onKeepSeparate(this);
        IsResolved = true;
        ResolutionLabel = "Kept separate";
    }

    public static void ApplyBulkAction(IEnumerable<SeriesConflictRowViewModel> rows, ConflictBulkAction action)
    {
        foreach (var row in rows.Where(r => !r.IsResolved).ToList())
        {
            switch (action)
            {
                case ConflictBulkAction.KeepAllSeparate:
                    row.KeepSeparateCommand.Execute(null);
                    break;
                case ConflictBulkAction.MergeAboveNinetyPercent:
                    if (row.Similarity >= BulkMergeThreshold)
                    {
                        row.MergeCommand.Execute(null);
                    }

                    break;
            }
        }
    }
}
