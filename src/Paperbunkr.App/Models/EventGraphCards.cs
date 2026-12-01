namespace Paperbunkr.App.Models;

public sealed class EventFamilyNodeCard
{
    public required int EventId { get; init; }
    public required string Name { get; init; }
    public required int Depth { get; init; }
    public bool IsRoot => Depth == 0;

    public double Indent => Depth * 18.0;
}

public sealed class EventConnectionSuggestionCard
{
    public required int CandidateEventId { get; init; }
    public required string Name { get; init; }
    public required string Reason { get; init; }

    public Paperbunkr.Data.Entities.RelationType? SuggestedType { get; init; }

    public int SourceEventId { get; init; }

    public int TargetEventId { get; init; }

    public bool IsTyped => SuggestedType is not null;

    public string Headline { get; init; } = string.Empty;
}

public sealed class DismissedSuggestionCard
{
    public required int IssueId { get; init; }
    public required string Label { get; init; }
}

public sealed class ContinuityOverlapCard
{
    public required int ContinuityId { get; init; }
    public required string Name { get; init; }
    public required int SharedSeriesCount { get; init; }
    public string SharedSeriesLabel => SharedSeriesCount == 1 ? "1 shared series" : $"{SharedSeriesCount} shared series";

    public Paperbunkr.App.ViewModels.TwoStepConfirm? MergeConfirm { get; init; }
}
