using System;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services.Scheduling;

public enum DueDecision
{
    NotDue,

    Run,
}

public static class SchedulerDueLogic
{
    public static readonly TimeSpan FixedIntervalSlack = TimeSpan.FromSeconds(30);

    public static DueDecision Evaluate(ScheduledTaskState state, DateTimeOffset nowUtc, TimeSpan? fixedInterval = null)
    {
        if (!state.Enabled)
        {
            return DueDecision.NotDue;
        }

        if (fixedInterval is TimeSpan every)
        {
            return state.LastRunUtc is not DateTime ran || nowUtc.UtcDateTime - DateTime.SpecifyKind(ran, DateTimeKind.Utc) >= every - FixedIntervalSlack
                ? DueDecision.Run
                : DueDecision.NotDue;
        }

        return state.Mode switch
        {
            ScheduleMode.Interval => EvaluateInterval(state, nowUtc),
            ScheduleMode.DailyAt => EvaluateDailyAt(state, nowUtc),
            _ => DueDecision.NotDue,
        };
    }

    public const int RetryAfterFailureHours = 6;

    private static int EffectiveIntervalHours(ScheduledTaskState state)
    {
        int hours = Math.Max(1, state.IntervalHours);
        return state.LastRunStatus == ScheduledRunStatus.Failed ? Math.Min(hours, RetryAfterFailureHours) : hours;
    }

    private static DueDecision EvaluateInterval(ScheduledTaskState state, DateTimeOffset nowUtc)
    {
        if (state.LastRunUtc is not DateTime last)
        {
            return DueDecision.Run;
        }

        return nowUtc.UtcDateTime - DateTime.SpecifyKind(last, DateTimeKind.Utc) >= TimeSpan.FromHours(EffectiveIntervalHours(state))
            ? DueDecision.Run
            : DueDecision.NotDue;
    }

    private static DueDecision EvaluateDailyAt(ScheduledTaskState state, DateTimeOffset nowUtc)
    {
        DateTime localNow = nowUtc.ToLocalTime().DateTime;
        int minutes = Math.Clamp(state.DailyAtMinutes, 0, 1439);
        DateTime todaysTarget = localNow.Date.AddMinutes(minutes);

        if (localNow < todaysTarget)
        {
            return DueDecision.NotDue;
        }

        if (state.LastRunUtc is not DateTime last)
        {
            return DueDecision.Run;
        }

        DateTime lastLocalDate = DateTime.SpecifyKind(last, DateTimeKind.Utc).ToLocalTime().Date;
        return lastLocalDate < localNow.Date ? DueDecision.Run : DueDecision.NotDue;
    }

    public static DateTimeOffset? NextRun(ScheduledTaskState state, DateTimeOffset nowUtc, TimeSpan? fixedInterval = null)
    {
        if (!state.Enabled)
        {
            return null;
        }

        if (fixedInterval is TimeSpan every)
        {
            if (state.LastRunUtc is not DateTime ran)
            {
                return null;
            }

            var due = new DateTimeOffset(DateTime.SpecifyKind(ran, DateTimeKind.Utc), TimeSpan.Zero).Add(every);
            return due <= nowUtc ? null : due;
        }

        if (state.Mode == ScheduleMode.Interval)
        {
            if (state.LastRunUtc is not DateTime last)
            {
                return null;
            }

            var next = new DateTimeOffset(DateTime.SpecifyKind(last, DateTimeKind.Utc), TimeSpan.Zero)
                .AddHours(EffectiveIntervalHours(state));
            return next <= nowUtc ? null : next;
        }

        DateTime localNow = nowUtc.ToLocalTime().DateTime;
        int minutes = Math.Clamp(state.DailyAtMinutes, 0, 1439);
        DateTime candidate = localNow.Date.AddMinutes(minutes);
        if (Evaluate(state, nowUtc) == DueDecision.Run)
        {
            return null;
        }

        if (candidate <= localNow)
        {
            candidate = candidate.AddDays(1);
        }

        return new DateTimeOffset(candidate, TimeZoneInfo.Local.GetUtcOffset(candidate)).ToUniversalTime();
    }
}
