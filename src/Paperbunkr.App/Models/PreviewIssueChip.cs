namespace Paperbunkr.App.Models;

public sealed class PreviewIssueChip
{
    public required IssueListRow Row { get; init; }

    public required string Label { get; init; }

    public bool IsRead { get; init; }

    public bool IsNext { get; init; }

    public bool IsMissing { get; init; }

    public required string Title { get; init; }

    public required string StateLabel { get; init; }

    public string AccessibleName => $"Issue {Label}, {StateLabel}";
}
