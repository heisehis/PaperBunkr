using System;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public partial class ReadingListPageViewModel
{
    public Action<int>? SetGoal { get; set; }

    public Action? OpenInsights { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasGoalChip))]
    private string? _goalChipText;

    public bool HasGoalChip => !string.IsNullOrEmpty(GoalChipText);

    [RelayCommand]
    private void SetGoalForList()
    {
        if (_activeReadingListId is int listId)
        {
            SetGoal?.Invoke(listId);
        }
    }

    [RelayCommand]
    private void OpenGoalInsights() => OpenInsights?.Invoke();

    internal void RefreshGoalChip(int readingListId)
    {
        using var context = PaperbunkrDb.CreateContext();
        var goal = GoalResolver.Build(context, DateTime.UtcNow)
            .Where(p => p.Goal.Kind == GoalKind.Finish && p.Outcome == GoalOutcome.Active && !p.ScopeMissing)
            .Where(p =>
            {
                var filters = GoalResolver.FiltersOf(p.Goal);
                return filters.Count == 1 && filters[0].Kind == GoalScopeKind.ReadingList && filters[0].Value == readingListId.ToString();
            })
            .OrderBy(p => p.Goal.PeriodEnd)
            .FirstOrDefault();

        GoalChipText = goal is null ? null : $"Goal: {goal.CurrentValue:N0} of {goal.EffectiveTarget:N0}";
    }
}
