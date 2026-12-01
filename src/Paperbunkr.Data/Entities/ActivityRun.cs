using System;

namespace Paperbunkr.Data.Entities;

public class ActivityRun
{
    public int Id { get; set; }

    public ActivityJobKind Kind { get; set; }

    public string Title { get; set; } = string.Empty;

    public ActivityTrigger Trigger { get; set; }

    public DateTime StartedUtc { get; set; }

    public DateTime? FinishedUtc { get; set; }

    public ActivityRunStatus Status { get; set; }

    public string? ResultSummary { get; set; }

    public string? ResultLinkKind { get; set; }

    public string? ResultLinkPayload { get; set; }

    public int? ItemsProcessed { get; set; }

    public int? ItemsFailed { get; set; }
}
