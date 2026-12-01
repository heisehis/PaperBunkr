namespace Paperbunkr.Data.Entities;

public class SmartListConditionGroup
{
    public int Id { get; set; }

    public int? SmartListId { get; set; }

    public SmartList? SmartList { get; set; }

    public int? ParentGroupId { get; set; }

    public SmartListConditionGroup? ParentGroup { get; set; }

    public SmartListGroupMode Mode { get; set; } = SmartListGroupMode.And;

    public int SortOrder { get; set; }

    public List<SmartListCondition> Conditions { get; set; } = new();

    public List<SmartListConditionGroup> ChildGroups { get; set; } = new();
}
