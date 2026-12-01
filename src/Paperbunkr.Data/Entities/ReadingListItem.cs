namespace Paperbunkr.Data.Entities;

public class ReadingListItem
{
    public int Id { get; set; }

    public int ReadingListId { get; set; }

    public ReadingList? ReadingList { get; set; }

    public int IssueId { get; set; }

    public Issue? Issue { get; set; }

    public string? GroupLabel { get; set; }

    public int SortOrder { get; set; }

    public EventMembershipRole? Role { get; set; }

    public RoleAssignmentSource? RoleSource { get; set; }

    public string? RoleReason { get; set; }

    public EventMembershipRole? SuggestedRole { get; set; }

    public string? SuggestedReason { get; set; }

    public bool RoleSuggestionDismissed { get; set; }

    public string? Notes { get; set; }

    public ReadingListItemSource? Source { get; set; }
}
