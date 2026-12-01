using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Media;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels.LibraryActions;
using Paperbunkr.Data;

namespace Paperbunkr.App.ViewModels;

public partial class LibraryScreenViewModel
{
    private Action<IReadOnlyList<int>, IReadOnlyDictionary<int, IBrush>> _openMergeSeries = (_, _) => { };

    internal Action<IReadOnlyList<int>, IReadOnlyDictionary<int, IBrush>> OpenMergeSeries
    {
        get => _openMergeSeries;
        set => _openMergeSeries = value;
    }

    [RelayCommand]
    private void MergeSeries(LibraryTarget target)
    {
        var local = LocalSeriesOnly(target.Ids);
        if (local.Count < 2)
        {
            return;
        }

        var covers = VisibleSeriesCards.Where(c => local.Contains(c.SeriesId))
            .GroupBy(c => c.SeriesId)
            .ToDictionary(g => g.Key, g => g.First().CoverBrush);
        _openMergeSeries(local, covers);
    }

    internal void ApplySeriesMerge(int targetId, IReadOnlyList<int> sourceIds)
    {
        string targetName;
        try
        {
            using var context = PaperbunkrDb.CreateContext();
            var target = context.Series.Include(s => s.Issues).FirstOrDefault(s => s.Id == targetId);
            if (target is null)
            {
                return;
            }

            var identityBefore = ReadingListHealingCoordinator.Capture(context,
                context.Issues.Where(i => sourceIds.Contains(i.SeriesId) || i.SeriesId == targetId).Select(i => i.Id).ToList(),
                includeSeriesIssues: true);
            targetName = target.Name;
            foreach (var source in context.Series.Include(s => s.Issues).Where(s => sourceIds.Contains(s.Id)).ToList())
            {
                SeriesMergeHelper.MergeInto(context, source, target);
            }

            context.SaveChanges();
            var identityAfter = ReadingListHealingCoordinator.Capture(context, identityBefore.Keys);
            var changed = ReadingListHealingCoordinator.Changed(identityBefore, identityAfter);
            ReadingListHealingCoordinator.Report(ReadingListHealingCoordinator.Recheck(PaperbunkrDb.CreateContext, changed));
        }
        catch (DbUpdateException ex)
        {
            _showToast("Merge failed", $"The series were not merged: {ex.InnerException?.Message ?? ex.Message}");
            return;
        }

        ClearSeriesSelection();
        LoadFromDatabase();
        _showToast("Series merged", sourceIds.Count == 1 ? $"Merged 1 series into {targetName}." : $"Merged {sourceIds.Count} series into {targetName}.");
    }
}
