using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.Entities;
using Paperbunkr.Plugins.Automation;

namespace Paperbunkr.App.Scraper;

public sealed partial class ExcludeGroupViewModel : ObservableObject
{
    private readonly Action<ExcludeGroupViewModel>? _onRemove;

    public ExcludeGroupViewModel(bool matchAny, Action<ExcludeGroupViewModel>? onRemove = null)
    {
        _matchAny = matchAny;
        _onRemove = onRemove;
    }

    public static IReadOnlyList<string> ModeNames { get; } = new[] { "Any", "All" };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ModeText))]
    private bool _matchAny;

    public string ModeText
    {
        get => MatchAny ? "Any" : "All";
        set
        {
            if (string.Equals(value, "Any", StringComparison.OrdinalIgnoreCase))
            {
                MatchAny = true;
            }
            else if (string.Equals(value, "All", StringComparison.OrdinalIgnoreCase))
            {
                MatchAny = false;
            }
        }
    }

    public ObservableCollection<ExcludeConditionRowViewModel> Conditions { get; } = new();

    public ObservableCollection<ExcludeGroupViewModel> Groups { get; } = new();

    public bool IsRoot => _onRemove is null;

    public bool IsEmpty => Conditions.Count == 0 && Groups.All(g => g.IsEmpty);

    [RelayCommand]
    private void AddCondition() =>
        Conditions.Add(NewCondition(SmartListField.SeriesName, SmartListOperator.Contains, string.Empty, false));

    [RelayCommand]
    private void AddGroup() => Groups.Add(new ExcludeGroupViewModel(matchAny: false, RemoveChild));

    [RelayCommand]
    private void Remove() => _onRemove?.Invoke(this);

    public ExcludeConditionRowViewModel NewCondition(SmartListField field, SmartListOperator op, string value, bool not) =>
        new(field, op, value, not, RemoveCondition);

    private void RemoveCondition(ExcludeConditionRowViewModel row) => Dispatcher.UIThread.Post(() => Conditions.Remove(row));

    private void RemoveChild(ExcludeGroupViewModel group) => Dispatcher.UIThread.Post(() => Groups.Remove(group));

    public PluginConditionGroup ToGroup() => new(
        MatchAny ? SmartListGroupMode.Or : SmartListGroupMode.And,
        Conditions.Select(c => c.ToCondition()).ToList(),
        Groups.Where(g => !g.IsEmpty).Select(g => g.ToGroup()).ToList());

    public static ExcludeGroupViewModel From(PluginConditionGroup rule, Action<ExcludeGroupViewModel>? onRemove = null)
    {
        var group = new ExcludeGroupViewModel(rule.Mode == SmartListGroupMode.Or, onRemove);
        foreach (PluginCondition condition in rule.Conditions)
        {
            group.Conditions.Add(group.NewCondition(condition.Field, condition.Op, condition.Value, condition.Not));
        }

        foreach (PluginConditionGroup child in rule.ChildGroups ?? Array.Empty<PluginConditionGroup>())
        {
            group.Groups.Add(From(child, group.RemoveChild));
        }

        return group;
    }
}
