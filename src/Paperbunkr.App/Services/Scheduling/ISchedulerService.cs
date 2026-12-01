using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services.Scheduling;

public interface ISchedulerService
{
    IReadOnlyList<ScheduledTaskRow> Tasks { get; }

    event EventHandler? Changed;

    void Start();

    void Stop();

    Task RunNowAsync(string taskId);

    void NotifyRan(string taskId, ScheduledRunStatus status);

    void SetEnabled(string taskId, bool enabled);

    void SetSchedule(string taskId, ScheduleMode mode, int intervalHours, int dailyAtMinutes);
}
