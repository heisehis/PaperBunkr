using System.Collections.Generic;
using System.Linq;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.SmartLists;
using Paperbunkr.Plugins.Automation;

namespace Paperbunkr.App.Plugins;

public sealed class PaperbunkrRulesEngine : IRulesEngine
{
    public IReadOnlyList<Issue> Evaluate(PluginConditionGroup rule)
    {
        using var context = PaperbunkrDb.CreateContext();
        var transient = new SmartList { Name = "(plugin rule)", RootGroup = ToGroup(rule) };
        return SmartListQueryBuilder.Build(context, transient);
    }

    public IReadOnlyList<Issue> EvaluateSmartList(int smartListId)
    {
        using var context = PaperbunkrDb.CreateContext();
        var list = SmartListTreeLoader.LoadWithTree(context, smartListId);
        return list is null ? new List<Issue>() : SmartListQueryBuilder.Build(context, list);
    }

    private static SmartListConditionGroup ToGroup(PluginConditionGroup source)
    {
        var group = new SmartListConditionGroup { Mode = source.Mode };

        int order = 0;
        foreach (var condition in source.Conditions ?? Enumerable.Empty<PluginCondition>())
        {
            group.Conditions.Add(new SmartListCondition
            {
                Field = condition.Field,
                Operator = condition.Op,
                Value = condition.Value ?? string.Empty,
                Value2 = condition.Value2,
                CustomValueName = condition.CustomValueName,
                VirtualTagId = condition.VirtualTagId,
                SearchMode = condition.SearchMode,
                Not = condition.Not,
                IgnoreCase = condition.IgnoreCase,
                SortOrder = order++,
            });
        }

        order = 0;
        foreach (var child in source.ChildGroups ?? Enumerable.Empty<PluginConditionGroup>())
        {
            var childGroup = ToGroup(child);
            childGroup.SortOrder = order++;
            group.ChildGroups.Add(childGroup);
        }

        return group;
    }
}
