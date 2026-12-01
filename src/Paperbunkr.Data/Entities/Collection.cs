using System.ComponentModel.DataAnnotations.Schema;

namespace Paperbunkr.Data.Entities;

public class Collection
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public int SortOrder { get; set; }

    public string? Description { get; set; }

    public string? AccentColor { get; set; }

    public string? CoverImagePath { get; set; }

    public bool IsAutoCover { get; set; } = true;

    public string? IconGlyph { get; set; }

    public CollectionCoverStyle CoverStyle { get; set; } = CollectionCoverStyle.Auto;

    public bool IsPinned { get; set; }

    public int? CoverMemberItemId { get; set; }

    public List<CollectionItem> Items { get; set; } = new();

    public int? IssueSmartListId { get; set; }

    public SmartList? IssueSmartList { get; set; }

    public int? SeriesSmartListId { get; set; }

    public SmartList? SeriesSmartList { get; set; }

    public int? NovelSmartListId { get; set; }

    public SmartList? NovelSmartList { get; set; }

    [NotMapped]
    public bool IsSmart => IssueSmartListId is not null || SeriesSmartListId is not null || NovelSmartListId is not null;
}
