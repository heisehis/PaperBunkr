using Paperbunkr.Data.Naming;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Organizing;

public enum OrganizerMode
{
    Move,
    Copy,
    Simulate,
}

public enum AutomationCollisionPolicy
{
    Skip,
    Rename,
    Overwrite,
}

public enum CollisionResolution
{
    Replace,
    Rename,
    Skip,
}

public sealed record PlannedMove(
    Issue Issue,
    string SourcePath,
    string DestinationPath,
    bool IsCollision,
    bool IsAlreadyInPlace = false,
    string? Problem = null,
    string? SkipReason = null);

public sealed record OrganizePlan(IReadOnlyList<PlannedMove> Moves);

public sealed record ProfilePlan(OrganizerProfile Profile, OrganizePlan Plan);

public sealed record ProfileResult(OrganizerProfile Profile, OrganizeResult Result);

public sealed class OrganizeResult
{
    public List<PlannedMove> Succeeded { get; } = new();
    public List<PlannedMove> Skipped { get; } = new();
    public List<(PlannedMove Move, string Error)> Failed { get; } = new();

    public List<PlannedMove> AlreadyInPlace { get; } = new();

    public List<int> ReplacedIssueIds { get; } = new();
}

public sealed record UndoResult(int Reversed, int Failed, IReadOnlyList<string> Errors);
