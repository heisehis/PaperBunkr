using System;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services.Scheduling;

public sealed record ScheduledTaskDescriptor(
    string Id,
    string DisplayName,
    string Description,
    ActivityJobKind ActivityKind,
    int Priority,
    SchedulerResourceClass Resource,
    TimeSpan DefaultInterval,
    bool DefaultEnabled,
    ScheduleMode DefaultMode,
    Func<IActivityJobHandle, CancellationToken, Task<string>> RunAsync,
    bool UsesHeavyJobLane = true,
    TimeSpan? FixedInterval = null,
    Func<bool>? HasWork = null);
