using Paperbunkr.Data.Entities;

namespace Paperbunkr.Plugins.Automation;

public sealed record PluginCondition(
    SmartListField Field,
    SmartListOperator Op,
    string Value,
    string? Value2 = null,
    string? CustomValueName = null,
    int? VirtualTagId = null,
    SearchMode? SearchMode = null,
    bool Not = false,
    bool IgnoreCase = true);

public sealed record PluginConditionGroup(
    SmartListGroupMode Mode,
    IReadOnlyList<PluginCondition> Conditions,
    IReadOnlyList<PluginConditionGroup> ChildGroups)
{
    public static PluginConditionGroup And(params PluginCondition[] conditions) =>
        new(SmartListGroupMode.And, conditions, Array.Empty<PluginConditionGroup>());

    public static PluginConditionGroup Or(params PluginCondition[] conditions) =>
        new(SmartListGroupMode.Or, conditions, Array.Empty<PluginConditionGroup>());
}

public interface IRulesEngine
{
    IReadOnlyList<Issue> Evaluate(PluginConditionGroup rule);

    IReadOnlyList<Issue> EvaluateSmartList(int smartListId);
}
