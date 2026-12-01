namespace Paperbunkr.Data.Entities;

public class ReadingListTag
{
    public int Id { get; set; }

    public int ReadingListId { get; set; }

    public ReadingList? ReadingList { get; set; }

    public string Value { get; set; } = string.Empty;

    public string? Category { get; set; }

    public IssueTagWeight Weight { get; set; } = IssueTagWeight.Unset;

    public ReadingListTagOrigin Origin { get; set; } = ReadingListTagOrigin.User;

    public string? GeneratedKey { get; set; }
}
