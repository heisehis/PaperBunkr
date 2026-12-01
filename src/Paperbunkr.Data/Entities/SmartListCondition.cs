namespace Paperbunkr.Data.Entities;

public class SmartListCondition
{
    public int Id { get; set; }

    public int GroupId { get; set; }

    public SmartListConditionGroup? Group { get; set; }

    public SmartListField Field { get; set; }

    public SmartListOperator Operator { get; set; }

    public bool Not { get; set; }

    public bool IgnoreCase { get; set; } = true;

    public string Value { get; set; } = string.Empty;

    public string? Value2 { get; set; }

    public string? CustomValueName { get; set; }

    public int? VirtualTagId { get; set; }

    public SearchMode? SearchMode { get; set; }

    public int SortOrder { get; set; }
}
