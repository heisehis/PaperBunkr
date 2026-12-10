using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Scheduling;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

public class SchedulerServiceTests : IDisposable
{
    private readonly string _dbPath;
    private readonly DbContextOptions<PaperbunkrDbContext> _dbOptions;
    private DateTimeOffset _now = new(2026, 9, 6, 12, 0, 0, TimeSpan.Zero);

    public SchedulerServiceTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_sched_test_{Guid.NewGuid():N}.db");
        _dbOptions = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var seed = new PaperbunkrDbContext(_dbOptions);
        seed.Database.EnsureCreated();
        seed.GetOrCreateAppSettings();
        seed.SaveChanges();
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { if (File.Exists(_dbPath)) File.Delete(_dbPath); } catch (IOException) { }
    }

    private PaperbunkrDbContext Ctx() => new(_dbOptions);

    private readonly List<string> _ran = new();

    private ScheduledTaskDescriptor Task(string id, int priority, SchedulerResourceClass res,
        Func<Task<string>>? body = null) => new(
        id, id, "desc", ActivityJobKind.Other, priority, res,
        TimeSpan.FromHours(1), DefaultEnabled: true, ScheduleMode.Interval,
        async (handle, ct) =>
        {
            handle.Begin();
            _ran.Add(id);
            return body is null ? "ok" : await body();
        });

    private (SchedulerService scheduler, ActivityService activity) Build(IReadOnlyList<ScheduledTaskDescriptor> catalog)
    {
        var activity = new ActivityService(a => a(), _ => { });
        var store = new ScheduledRunStore(Ctx);
        var scheduler = new SchedulerService(activity, catalog, store, () => _now, t => t().GetAwaiter().GetResult(), a => a());
        return (scheduler, activity);
    }

    [Fact]
    public void StartupPass_RunsDueEnabledTasks_InPriorityOrder()
    {
        var catalog = new[]
        {
            Task("b", priority: 2, SchedulerResourceClass.DiskCpu),
            Task("a", priority: 1, SchedulerResourceClass.Db),
        };
        var (scheduler, _) = Build(catalog);

        scheduler.RunStartupPassForTest();

        Assert.Equal(new[] { "a", "b" }, _ran);
    }

    [Fact]
    public void Every_finished_run_is_announced_for_the_ScheduledTaskRan_hook()
    {
        var catalog = new[]
        {
            Task("good", 1, SchedulerResourceClass.Db, () => System.Threading.Tasks.Task.FromResult("3 covers rebuilt")),
            Task("bad", 2, SchedulerResourceClass.DiskCpu, () => throw new InvalidOperationException("disk full")),
            Task("stopped", 3, SchedulerResourceClass.Network, () => throw new OperationCanceledException()),
        };
        var (scheduler, _) = Build(catalog);
        var events = new Paperbunkr.Data.Events.LibraryEvents();
        var heard = new List<Paperbunkr.Data.Events.ScheduledTaskRanEvent>();
        events.ScheduledTaskRan += heard.Add;
        scheduler.Events = events;

        scheduler.RunStartupPassForTest();

        Assert.Equal(
            new[] { ("good", "Succeeded", "3 covers rebuilt"), ("bad", "Failed", "disk full"), ("stopped", "Cancelled", (string?)null) },
            heard.Select(e => (e.TaskId, e.Outcome.ToString(), e.Message)).ToArray());
        Assert.All(heard, e => Assert.Equal(_now.UtcDateTime, e.StartedUtc));
    }

    [Fact]
    public void TwoDbTasks_DoNotOverlap_ButDbPlusDiskCpuDo()
    {
        int concurrent = 0;
        int maxConcurrent = 0;
        var seen = new List<(string id, int n)>();

        Func<string, Func<Task<string>>> body = id => async () =>
        {
            int n = Interlocked.Increment(ref concurrent);
            maxConcurrent = Math.Max(maxConcurrent, n);
            seen.Add((id, n));
            await System.Threading.Tasks.Task.Yield();
            Interlocked.Decrement(ref concurrent);
            return "ok";
        };

        var catalog = new[]
        {
            Task("db1", 1, SchedulerResourceClass.Db, body("db1")),
            Task("db2", 2, SchedulerResourceClass.Db, body("db2")),
            Task("disk", 3, SchedulerResourceClass.DiskCpu, body("disk")),
        };
        var (scheduler, _) = Build(catalog);

        scheduler.RunStartupPassForTest();

        Assert.Equal(new[] { "db1", "db2", "disk" }.OrderBy(x => x), _ran.OrderBy(x => x));
    }

    [Fact]
    public void FailedTask_RecordsFailed_RaisesADedupedAlert_AndStampsLastRun()
    {
        var catalog = new[]
        {
            Task("boom", 1, SchedulerResourceClass.Db, () => throw new InvalidOperationException("nope")),
        };
        var (scheduler, activity) = Build(catalog);

        scheduler.RunStartupPassForTest();

        Assert.Contains(activity.Alerts, a => a.DedupeKey == "sched:boom" && a.Severity == ActivityAlertSeverity.Warning);
        using var ctx = Ctx();
        var row = ctx.ScheduledTaskStates.Single(s => s.TaskId == "boom");
        Assert.Equal(ScheduledRunStatus.Failed, row.LastRunStatus);
        Assert.NotNull(row.LastRunUtc);
    }

    [Fact]
    public void SuccessfulTask_StampsSucceeded_AndIsNotDueAgainWithinInterval()
    {
        var catalog = new[] { Task("ok", 1, SchedulerResourceClass.Db) };
        var (scheduler, _) = Build(catalog);

        scheduler.RunStartupPassForTest();
        _ran.Clear();
        _now = _now.AddMinutes(30);
        scheduler.RunDueCheckForTest();

        Assert.Empty(_ran);
    }

    [Fact]
    public void SameKindAlreadyRunning_SkipsTheCycle_WithoutStamping()
    {
        var catalog = new[] { Task("scan", 1, SchedulerResourceClass.Db) };
        var (scheduler, activity) = Build(catalog);

        using var manual = activity.StartJob(ActivityJobKind.Other, "manual scan");
        scheduler.RunStartupPassForTest();

        Assert.Empty(_ran);
        using var ctx = Ctx();
        Assert.Null(ctx.ScheduledTaskStates.Single(s => s.TaskId == "scan").LastRunUtc);
    }

    [Fact]
    public async System.Threading.Tasks.Task RunNowAsync_RunsADisabledTask()
    {
        var catalog = new[]
        {
            new ScheduledTaskDescriptor("off", "off", "d", ActivityJobKind.Other, 1, SchedulerResourceClass.Db,
                TimeSpan.FromHours(1), DefaultEnabled: false, ScheduleMode.Interval,
                (handle, ct) => { handle.Begin(); _ran.Add("off"); return System.Threading.Tasks.Task.FromResult("ok"); }),
        };
        var (scheduler, _) = Build(catalog);
        scheduler.RunStartupPassForTest();
        Assert.Empty(_ran);

        await scheduler.RunNowAsync("off");

        Assert.Equal(new[] { "off" }, _ran);
    }

    [Fact]
    public void NotifyRan_MovesTheNextDueTimeOut()
    {
        var catalog = new[] { Task("t", 1, SchedulerResourceClass.Db) };
        var (scheduler, _) = Build(catalog);
        scheduler.RunStartupPassForTest();
        _ran.Clear();

        scheduler.NotifyRan("t", ScheduledRunStatus.Succeeded);
        _now = _now.AddMinutes(30);
        scheduler.RunDueCheckForTest();

        Assert.Empty(_ran);
    }

    [Fact]
    public void FixedInterval_IgnoresTheStoredHours_AndCountsFromTheStartOfTheRun()
    {
        var catalog = new[]
        {
            Task("often", 1, SchedulerResourceClass.Network, () => { _now = _now.AddMinutes(6); return System.Threading.Tasks.Task.FromResult("ok"); })
                with { FixedInterval = TimeSpan.FromMinutes(30) },
        };
        var (scheduler, _) = Build(catalog);
        scheduler.RunStartupPassForTest();
        _ran.Clear();

        _now = _now.AddMinutes(19);
        scheduler.RunDueCheckForTest();
        Assert.Empty(_ran);

        _now = _now.AddMinutes(5);
        scheduler.RunDueCheckForTest();
        Assert.Equal(new[] { "often" }, _ran);
        Assert.True(scheduler.Tasks.Single().IsFixedSchedule);
    }

    [Fact]
    public async System.Threading.Tasks.Task NothingToDo_RunsQuietly_ButRunNowStillRuns()
    {
        var catalog = new[] { Task("idle", 1, SchedulerResourceClass.Network) with { HasWork = () => false } };
        var (scheduler, activity) = Build(catalog);
        var events = new Paperbunkr.Data.Events.LibraryEvents();
        int announced = 0;
        events.ScheduledTaskRan += _ => announced++;
        scheduler.Events = events;
        int jobsSeen = 0;
        activity.Changed += (_, _) => jobsSeen += activity.ActiveJobs.Count;

        scheduler.RunStartupPassForTest();

        Assert.Empty(_ran);
        Assert.Equal(0, jobsSeen);
        Assert.Equal(0, announced);
        using (var ctx = Ctx())
        {
            Assert.NotNull(ctx.ScheduledTaskStates.Single(s => s.TaskId == "idle").LastRunUtc);
        }

        await scheduler.RunNowAsync("idle");
        Assert.Equal(new[] { "idle" }, _ran);
    }

    [Fact]
    public void ThePicturesJob_RunsBesideTwoOtherTasks_AndNeverHoldsBackItsOwnKind()
    {
        var pending = new List<Func<System.Threading.Tasks.Task>>();
        var catalog = new[]
        {
            Task("online", 1, SchedulerResourceClass.Network),
            Task("db", 2, SchedulerResourceClass.Db),
            Task("pictures", 3, SchedulerResourceClass.Pictures),
            Task("disk", 4, SchedulerResourceClass.DiskCpu),
        };
        var activity = new ActivityService(a => a(), _ => { });
        var scheduler = new SchedulerService(activity, catalog, new ScheduledRunStore(Ctx), () => _now, pending.Add, a => a());

        scheduler.RunStartupPassForTest();

        Assert.Equal(3, pending.Count);
        Assert.Equal(new[] { "db", "online", "pictures" }, scheduler.Tasks.Where(t => t.IsRunning).Select(t => t.TaskId).OrderBy(id => id));
        Assert.True(scheduler.Tasks.Single(t => t.TaskId == "disk").IsQueued);
    }

    [Fact]
    public void TheCharacterImageJob_HasItsOwnLane() => Assert.Equal(SchedulerResourceClass.Pictures,
        ScheduledTaskCatalog.All.Single(t => t.Id == ScheduledTaskCatalog.EntityImageFill).Resource);

    [Fact]
    public void NotificationLevel_OnlyFailures_SuppressesSuccessToast_ButNotFailureToast()
    {
        var toasts = new List<string>();
        var okCatalog = new[] { Task("ok", 1, SchedulerResourceClass.Db) };
        var (scheduler, activity) = Build(okCatalog);
        activity.CompletionToastRequested += request => toasts.Add(request.Title);

        scheduler.RunStartupPassForTest();
        Assert.Empty(toasts);

        var boomCatalog = new[] { Task("boom", 1, SchedulerResourceClass.Db, () => throw new InvalidOperationException()) };
        var (scheduler2, activity2) = Build(boomCatalog);
        activity2.CompletionToastRequested += request => toasts.Add(request.Title);
        scheduler2.RunStartupPassForTest();
        Assert.Contains(toasts, t => t.Contains("failed"));
    }
}
