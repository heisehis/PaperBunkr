namespace Paperbunkr.Data.Entities;

public class OpdsCatalog
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Url { get; set; } = string.Empty;

    public string? Username { get; set; }

    public string? ProtectedPassword { get; set; }

    public DateTime AddedTime { get; set; }

    public int SortOrder { get; set; }
}

public class OpdsDownload
{
    public int Id { get; set; }

    public int CatalogId { get; set; }

    public string EntryId { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string? Author { get; set; }

    public string FilePath { get; set; } = string.Empty;

    public DateTime DownloadedUtc { get; set; }

    public int? BookId { get; set; }

    public int? IssueId { get; set; }
}
