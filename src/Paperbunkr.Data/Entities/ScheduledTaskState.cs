using System;

namespace Paperbunkr.Data.Entities;

public class ScheduledTaskState
{
    public string TaskId { get; set; } = string.Empty;

    public bool Enabled { get; set; }

    public ScheduleMode Mode { get; set; } = ScheduleMode.Interval;

    public int IntervalHours { get; set; }

    public int DailyAtMinutes { get; set; }

    public DateTime? LastRunUtc { get; set; }

    public ScheduledRunStatus? LastRunStatus { get; set; }

    public int? LastRunActivityId { get; set; }
}

public enum ScheduleMode
{
    Interval,

    DailyAt,
}

public enum ScheduledRunStatus
{
    Succeeded,
    Failed,

    Skipped,
}
