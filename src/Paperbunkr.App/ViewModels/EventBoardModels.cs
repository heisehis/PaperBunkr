using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.App.Services.ContinuityScreen;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public enum EventsLayout
{
    Beats,
    Covers,
    Rows,
}

public enum EventWallSort
{
    Name,
    Year,
    MostIssues,
    ClosestToDone,
}

public sealed partial class RailItem : ObservableObject
{
    public required int Id { get; init; }
    public required string Name { get; init; }
    public required string CountLabel { get; init; }
    public required int ColorIndex { get; init; }
    public bool IsPinned { get; init; }

    [ObservableProperty]
    private bool _isActive;
}

public sealed record WallTile(
    int Id,
    string Name,
    string MetaLine,
    string StateLine,
    double Progress,
    string? CoverKey,
    int ColorIndex,
    bool IsContinuity,
    IReadOnlyList<StoryNode> Nodes,
    bool IsNewTile = false)
{
    public bool IsItem => !IsNewTile;

    public bool HasCover => CoverKey is not null;

    public bool NoCover => CoverKey is null;

    public string Initials => string.Concat(Name.Split(' ', System.StringSplitOptions.RemoveEmptyEntries).Where(w => char.IsLetterOrDigit(w[0])).Take(2).Select(w => char.ToUpperInvariant(w[0])));
}

public sealed record WallGroup(string Name, int Count, IReadOnlyList<WallTile> Tiles);

public sealed partial class EventCard : ObservableObject
{
    public required StoryNode Node { get; init; }
    public EventMemberRowViewModel? Row { get; init; }
    public required int Position { get; init; }
    public required int ColorIndex { get; init; }
    public required bool IsNextUp { get; init; }

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isCurrent;

    public int IssueId => Node.IssueId;
    public string Label => Node.Label;
    public string? CoverKey => Node.CoverKey;
    public bool IsGhost => Node.IsGhost;
    public bool IsOwned => !Node.IsGhost;
    public bool IsRead => Node.IsRead;
    public bool IsInProgress => Node.IsInProgress;
    public bool IsOptional => Node.Role == EventMembershipRole.Optional;
    public bool IsMain => Node.IsMain;
    public double ReadFraction => Row?.ReadFraction ?? 0;
    public bool IsWanted => Node.IsWanted;
    public bool IsMissing => Node.IsMissing;
    public bool IsOwnedElsewhere => Node.IsOwnedElsewhere;
    public string WantLabel => IsOwnedElsewhere ? "Add to event" : IsWanted ? "On Wanted" : "Add to Wanted";
    public string RoleLabel => Node.Role == EventMembershipRole.TieIn ? "Tie-in" : Node.Role.ToString();
    public bool HasSuggestion => Row?.HasRoleSuggestion ?? false;
    public string SuggestionChip => Row?.Member.SuggestedRole is { } role ? (role == EventMembershipRole.TieIn ? "Tie-in?" : $"{role}?") : string.Empty;
    public bool ShowRoleChip => !HasSuggestion;
    public string StateLine => IsOwnedElsewhere ? "In your library, not in this event"
        : IsGhost ? "Not in your library"
        : IsRead ? "Read"
        : IsInProgress ? $"{(int)(ReadFraction * 100)}% read"
        : Row?.IsMissing == true ? "File missing"
        : "Unread";
    public string Caption => IsNextUp ? "up next" : IsGhost ? "missing" : string.Empty;
    public string ReadLabel => IsRead ? "Again" : IsInProgress ? "Resume" : "Read";
    public string MarkReadLabel => IsRead ? "Mark unread" : "Mark read";
    public string WhyRole => Row?.RoleReasonText ?? (IsMain ? "Part of the main series run." : "Sits between two issues of the main run.");
    public string AccessibleName => $"{Position}. {Label}, {RoleLabel}, {StateLine}";
}

public sealed record ConnectedTile(WallTile Tile, string Relation);

public sealed record StoryStop(Services.ContinuityScreen.OverviewEventRow Row, WallTile Tile, string LinkLabel);

public sealed record EventBeatView(string Title, EventCard Lead, IReadOnlyList<EventCard> Others, bool IsRead, bool IsNext);

public sealed record EventActView(string Name, string ReadLabel, IReadOnlyList<EventCard> Cards);
