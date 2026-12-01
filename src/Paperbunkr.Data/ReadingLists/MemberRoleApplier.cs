using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.ReadingLists;

public enum RoleApplyResult
{
    None,

    Applied,

    Suggested,
}

public static class MemberRoleApplier
{
    public static RoleApplyResult Apply(ReadingListItem item, RoleSuggestion? suggestion)
    {
        bool slotOpen = item.Role is null || item.RoleSource == RoleAssignmentSource.Auto;
        return Decide(suggestion, item.Role, slotOpen, item.RoleSuggestionDismissed) switch
        {
            Decision.Apply => Write(item, suggestion!),
            Decision.Suggest => Suggest(item, suggestion!),
            Decision.Clear => ClearSuggestion(item),
            _ => RoleApplyResult.None,
        };
    }

    public static RoleApplyResult Apply(EventMembership member, RoleSuggestion? suggestion, bool isNew = false)
    {
        bool slotOpen = isNew || member.RoleSource == RoleAssignmentSource.Auto;
        return Decide(suggestion, isNew ? null : member.Role, slotOpen, member.RoleSuggestionDismissed) switch
        {
            Decision.Apply => Write(member, suggestion!),
            Decision.Suggest => Suggest(member, suggestion!),
            Decision.Clear => ClearSuggestion(member),
            _ => RoleApplyResult.None,
        };
    }

    private enum Decision { None, Apply, Suggest, Clear }

    private static Decision Decide(RoleSuggestion? suggestion, EventMembershipRole? current, bool slotOpen, bool dismissed)
    {
        if (suggestion is null || dismissed)
        {
            return Decision.None;
        }

        if (current == suggestion.Role)
        {
            return Decision.Clear;
        }

        return suggestion.Confidence == RoleConfidence.High && slotOpen ? Decision.Apply : Decision.Suggest;
    }

    private static RoleApplyResult Write(ReadingListItem item, RoleSuggestion s)
    {
        item.Role = s.Role;
        item.RoleSource = RoleAssignmentSource.Auto;
        item.RoleReason = s.Reason;
        item.SuggestedRole = null;
        item.SuggestedReason = null;
        return RoleApplyResult.Applied;
    }

    private static RoleApplyResult Write(EventMembership member, RoleSuggestion s)
    {
        member.Role = s.Role;
        member.RoleSource = RoleAssignmentSource.Auto;
        member.RoleReason = s.Reason;
        member.SuggestedRole = null;
        member.SuggestedReason = null;
        return RoleApplyResult.Applied;
    }

    private static RoleApplyResult Suggest(ReadingListItem item, RoleSuggestion s)
    {
        item.SuggestedRole = s.Role;
        item.SuggestedReason = s.Reason;
        return RoleApplyResult.Suggested;
    }

    private static RoleApplyResult Suggest(EventMembership member, RoleSuggestion s)
    {
        member.SuggestedRole = s.Role;
        member.SuggestedReason = s.Reason;
        return RoleApplyResult.Suggested;
    }

    private static RoleApplyResult ClearSuggestion(ReadingListItem item)
    {
        item.SuggestedRole = null;
        item.SuggestedReason = null;
        return RoleApplyResult.None;
    }

    private static RoleApplyResult ClearSuggestion(EventMembership member)
    {
        member.SuggestedRole = null;
        member.SuggestedReason = null;
        return RoleApplyResult.None;
    }

    public static void CopyState(ReadingListItem from, ReadingListItem to)
    {
        to.RoleSource = from.RoleSource;
        to.RoleReason = from.RoleReason;
        to.SuggestedRole = from.SuggestedRole;
        to.SuggestedReason = from.SuggestedReason;
        to.RoleSuggestionDismissed = from.RoleSuggestionDismissed;
    }

    public static void CopyState(EventMembership from, EventMembership to)
    {
        to.RoleSource = from.RoleSource;
        to.RoleReason = from.RoleReason;
        to.SuggestedRole = from.SuggestedRole;
        to.SuggestedReason = from.SuggestedReason;
        to.RoleSuggestionDismissed = from.RoleSuggestionDismissed;
    }

    public static void MarkUserSet(ReadingListItem item)
    {
        item.RoleSource = RoleAssignmentSource.User;
        item.RoleReason = null;
        item.SuggestedRole = null;
        item.SuggestedReason = null;
    }

    public static void MarkUserSet(EventMembership member)
    {
        member.RoleSource = RoleAssignmentSource.User;
        member.RoleReason = null;
        member.SuggestedRole = null;
        member.SuggestedReason = null;
    }

    public static bool Accept(ReadingListItem item)
    {
        if (item.SuggestedRole is not { } role)
        {
            return false;
        }

        item.Role = role;
        MarkUserSet(item);
        return true;
    }

    public static bool Accept(EventMembership member)
    {
        if (member.SuggestedRole is not { } role)
        {
            return false;
        }

        member.Role = role;
        MarkUserSet(member);
        return true;
    }

    public static void Dismiss(ReadingListItem item)
    {
        item.SuggestedRole = null;
        item.SuggestedReason = null;
        item.RoleSuggestionDismissed = true;
    }

    public static void Dismiss(EventMembership member)
    {
        member.SuggestedRole = null;
        member.SuggestedReason = null;
        member.RoleSuggestionDismissed = true;
    }

    public static bool ClearAuto(ReadingListItem item)
    {
        if (item.RoleSource != RoleAssignmentSource.Auto)
        {
            return false;
        }

        item.Role = null;
        item.RoleSource = null;
        item.RoleReason = null;
        item.RoleSuggestionDismissed = true;
        return true;
    }

    public static bool ClearAuto(EventMembership member)
    {
        if (member.RoleSource != RoleAssignmentSource.Auto)
        {
            return false;
        }

        member.Role = EventMembershipRole.Core;
        member.RoleSource = RoleAssignmentSource.User;
        member.RoleReason = null;
        member.RoleSuggestionDismissed = true;
        return true;
    }
}
