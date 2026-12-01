namespace Paperbunkr.Data.Entities;

public class EventMembership
{
    public int Id { get; set; }

    public int StoryEventId { get; set; }

    public StoryEvent? StoryEvent { get; set; }

    public int IssueId { get; set; }

    public Issue? Issue { get; set; }

    public int Position { get; set; }

    public EventMembershipRole Role { get; set; }

    public RoleAssignmentSource? RoleSource { get; set; }

    public string? RoleReason { get; set; }

    public EventMembershipRole? SuggestedRole { get; set; }

    public string? SuggestedReason { get; set; }

    public bool RoleSuggestionDismissed { get; set; }
}
