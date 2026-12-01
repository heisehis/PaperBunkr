namespace Paperbunkr.Data.Entities;

public class VirtualTagDefinition
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string CaptionFormat { get; set; } = string.Empty;

    public bool IsEnabled { get; set; } = true;

    public int SortOrder { get; set; }
}
