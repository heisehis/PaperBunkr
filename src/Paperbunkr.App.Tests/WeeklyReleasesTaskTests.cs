using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Scheduling;
using Paperbunkr.Data;
using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;
using Xunit;

namespace Paperbunkr.App.Tests;

public sealed class WeeklyReleasesTaskTests : IDisposable
{
    private static readonly DateTime Today = new(2026, 12, 2);
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_weekly_{Guid.NewGuid():N}.db");

    public WeeklyReleasesTaskTests()
    {
        using var context = NewContext();
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { if (File.Exists(_dbPath)) File.Delete(_dbPath); } catch (IOException) { }
    }

    private PaperbunkrDbContext NewContext() =>
        new(new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath};Foreign Keys=True").Options);

    private static IActivityJobHandle Handle() =>
        new ActivityService(action => action(), _ => { }).StartJob(ActivityJobKind.Acquisition, "Fetch weekly releases");

    [Fact]
    public void TheTask_IsAWeeklyNetworkTask_OnByDefault_WithAUniquePriority()
    {
        var task = Assert.Single(ScheduledTaskCatalog.All, t => t.Id == ScheduledTaskCatalog.WeeklyReleases);
        Assert.True(task.DefaultEnabled);
        Assert.Equal(TimeSpan.FromDays(7), task.DefaultInterval);
        Assert.Equal(SchedulerResourceClass.Network, task.Resource);
        Assert.Equal(ScheduledTaskCatalog.All.Count, ScheduledTaskCatalog.All.Select(t => t.Priority).Distinct().Count());
    }

    [Fact]
    public async Task WithAcquisitionOff_ItStillFetchesTheList_AndRequestsFollowedReleases()
    {
        using (var context = NewContext())
        {
            Assert.False(context.GetOrCreateAcquisitionSettings().Enabled);
            context.SaveChanges();
            WantedService.TrackVolume(context, new ComicVineVolume(10, "Spawn", "Image", 1992, 0, null), null, true, ComicProvider.Metron);
        }

        var source = new FakeSource(new PullListEntry(2, 10, "Spawn", "350", Today, null, null), new PullListEntry(3, 99, "Batman", "1", Today, null, null));
        var handle = Handle();

        string summary = await WeeklyReleasesTask.RunAsync(NewContext, _ => source, handle, Today, CancellationToken.None);

        Assert.Equal("Fetched 2 releases from Metron; added Spawn #350 to Wanted", summary);
        Assert.Equal(ActivityLinkKind.WantedScreen, handle.Job.ResultLink?.Kind);
        using var check = NewContext();
        Assert.Equal(2, check.PullListReleases.Count());
        Assert.Equal("350", Assert.Single(check.WantedIssues).IssueNumber);
    }

    [Fact]
    public async Task WithNoSourceConnected_ItSaysSo_AndChangesNothing()
    {
        string summary = await WeeklyReleasesTask.RunAsync(NewContext, _ => null, Handle(), Today, CancellationToken.None);

        Assert.Equal(WeeklyReleasesTask.NoSource, summary);
        using var check = NewContext();
        Assert.Empty(check.PullListReleases);
    }

    private sealed class FakeSource(params PullListEntry[] entries) : IPullListSource
    {
        public ComicProvider Kind => ComicProvider.Metron;

        public Task<IReadOnlyList<PullListEntry>> GetReleasesAsync(DateTime from, DateTime to, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PullListEntry>>(entries);

        public Task<PullListSeriesInfo?> GetSeriesInfoAsync(int seriesId, CancellationToken cancellationToken) =>
            Task.FromResult<PullListSeriesInfo?>(null);
    }
}
