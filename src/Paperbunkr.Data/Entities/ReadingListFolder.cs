namespace Paperbunkr.Data.Entities;

public class ReadingListFolder
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public int? ParentFolderId { get; set; }

    public ReadingListFolder? ParentFolder { get; set; }

    public int SortOrder { get; set; }

    public bool IsCollapsed { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}
