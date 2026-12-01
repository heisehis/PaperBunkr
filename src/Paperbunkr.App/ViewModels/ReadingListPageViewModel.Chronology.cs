using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.ReadingLists;

namespace Paperbunkr.App.ViewModels;

public partial class ReadingListPageViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChronologyCheck), nameof(ChronologySummary), nameof(ChronologyLines), nameof(CanReorderToChronology), nameof(IsChronologyFirstCheck))]
    private ReadingListChronologyResult? _chronology;

    public bool HasChronologyCheck => Chronology is { HasFindings: true } && IsListOpen;

    public bool CanReorderToChronology => Chronology is { CanReorder: true };

    public bool IsChronologyFirstCheck => !HasOverlap && !HasCanonicalPanel && !HasRebuildNote;

    public string ChronologySummary
    {
        get
        {
            if (Chronology is not { } result)
            {
                return string.Empty;
            }

            if (result.OutOfOrderCount > 0)
            {
                string entries = result.OutOfOrderCount == 1 ? "1 entry is" : $"{result.OutOfOrderCount} entries are";
                return $"{entries} out of story order (of {result.RankedCount} that belong to linked story events).";
            }

            return "The story order has a loop, so part of this list cannot be checked.";
        }
    }

    public IReadOnlyList<string> ChronologyLines
    {
        get
        {
            if (Chronology is not { } result)
            {
                return Array.Empty<string>();
            }

            return result.Inversions
                .Select(i => $"{i.First} ({i.FirstEvent}) comes before {i.Second} ({i.SecondEvent}), which happens earlier")
                .Concat(result.Loops.Select(loop => $"Loop in the story order: {loop}"))
                .ToList();
        }
    }

    private void RefreshChronology(PaperbunkrDbContext context)
    {
        ReadingListChronologyResult? result = null;
        if (_activeReadingListId is int listId)
        {
            try
            {
                result = ReadingListChronologyCheck.Check(context, listId);
            }
            catch (Exception ex)
            {
                DiagnosticsService.LogMilestone($"Reading list: chronology check failed ({ex.GetType().Name}: {ex.Message}).");
            }
        }

        Chronology = result;
        RaiseChecks();
    }

    [RelayCommand]
    private void ReorderToChronology()
    {
        if (_activeReadingListId is not int listId)
        {
            return;
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            ReadingListChronologyCheck.ReorderToChronology(context, listId);
        }

        Dispatcher.UIThread.Post(Reload);
    }

    [RelayCommand]
    private void DismissChronology()
    {
        if (_activeReadingListId is not int listId)
        {
            return;
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            HealthDismissals.Dismiss(context, HealthDismissals.ListOrder, ReadingListChronologyCheck.DismissalKey(listId), ListName);
        }

        Dispatcher.UIThread.Post(() =>
        {
            Chronology = null;
            RaiseChecks();
        });
    }
}
