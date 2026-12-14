using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Daemon.Events;
using Paperbunkr.Daemon.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;
using Xunit;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class WantedLongboxTests : IDisposable
{
    private static readonly DateTime Today = new(2026, 12, 2);
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_wanted_longbox_{Guid.NewGuid():N}.db");

    public WantedLongboxTests()
    {
        using var context = NewContext();
        context.Database.EnsureCreated();
        CredentialStore.Set(context, "Metron", CredentialKind.Username, "reader");
        CredentialStore.Set(context, "Metron", CredentialKind.Password, "pw");
        var spawn = WantedService.TrackVolume(context, new ComicVineVolume(10, "Spawn", "Image", 1992, 0, null), null, watchFutureReleases: true, ComicProvider.Metron);
        WantedService.TrackVolume(context, new ComicVineVolume(11, "Hellboy", "Dark Horse", 1994, 0, null), null, watchFutureReleases: false, ComicProvider.Metron);
        context.PullListReleases.Add(new PullListRelease { ExternalIssueId = 1, SeriesId = 10, SeriesName = "Spawn", IssueNumber = "350", StoreDate = Today, FetchedAt = DateTime.UtcNow, Provider = ComicProvider.Metron });
        context.PullListReleases.Add(new PullListRelease { ExternalIssueId = 2, SeriesId = 12, SeriesName = "Saga", IssueNumber = "1", StoreDate = Today, FetchedAt = DateTime.UtcNow, Provider = ComicProvider.Metron });
        context.GetOrCreateAcquisitionSettings().PullListRefreshedAt = DateTime.UtcNow;
        context.SaveChanges();
        _ = spawn;
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { if (File.Exists(_dbPath)) File.Delete(_dbPath); } catch (IOException) { }
    }

    private PaperbunkrDbContext NewContext() =>
        new(new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath};Foreign Keys=True").Options);

    private WantedScreenViewModel Create() => new(
        NewContext,
        _ => Task.CompletedTask,
        _ => { },
        () => { },
        _ => Task.CompletedTask,
        new GrabService(NewContext, _ => null, new ChannelEventPublisher()),
        post: a => a(),
        today: () => Today,
        utcNow: () => new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc));

    [Fact]
    public void Find_FiltersTheReleasesAndThePullList_AndJumpsOffThisWeek()
    {
        var vm = Create();
        vm.Refresh();
        Assert.Equal(WantedTab.ThisWeek, vm.ActiveTab);
        Assert.Equal(2, vm.PullAllCount);

        vm.FindText = "spa";

        Assert.Equal(WantedTab.Releases, vm.ActiveTab);
        Assert.Equal(1, vm.ReleaseDays.Sum(d => d.Rows.Count));
        Assert.Single(vm.PullListItems.OfType<WatchedSeriesRowViewModel>());

        vm.FindText = string.Empty;
        Assert.Equal(2, vm.ReleaseDays.Sum(d => d.Rows.Count));
    }

    [Fact]
    public void ThePullSegments_ShowTheirOwnRows_AndCounts()
    {
        var vm = Create();
        vm.Refresh();
        Assert.Equal(1, vm.PullFollowingCount);
        Assert.Equal(1, vm.PullTrackedCount);

        vm.SetPullSegmentCommand.Execute("TrackedOnly");
        Assert.Equal(new[] { "Hellboy" }, vm.PullListItems.OfType<WatchedSeriesRowViewModel>().Select(r => r.Name));

        vm.SetPullSegmentCommand.Execute("Paused");
        Assert.Empty(vm.PullListItems);
        Assert.True(vm.HasNoPullMatches);
    }

    [Fact]
    public void TheReleaseChips_CarryCounts_AndThePublisherMenuCountsTheWeek()
    {
        var vm = Create();
        vm.Refresh();
        vm.GoReleasesCommand.Execute(null);

        Assert.Equal(2, vm.ReleaseChips.Single(c => c.Key == WantedScreenViewModel.ReleaseChipAll).Count);
        Assert.Contains(vm.PublisherChoices, c => c.Name == WantedScreenViewModel.AllPublishers && c.Count == 2 && c.IsActive);
    }

    [Fact]
    public void TheStage_NamesTheReleaseDay_AndFillsTheDayStrip()
    {
        var vm = Create();
        vm.Refresh();

        Assert.Equal("Wednesday", vm.StageDay);
        Assert.Equal("New comic day", vm.StageLabel);
        Assert.Equal(7, vm.StageDays.Count);
        Assert.Equal(1, vm.StageDays[2].Count);
        Assert.True(vm.StageDays[2].IsToday);
    }

    [Fact]
    public void StopAfter_OpensTheDialogWithTheCurrentValue_AndSavesIt()
    {
        var vm = Create();
        vm.Refresh();
        var spawn = vm.SeriesRows.Single(r => r.Name == "Spawn");

        vm.EditStopAfterCommand.Execute(spawn);
        Assert.True(vm.IsStopAfterOpen);
        vm.StepStopAfterCommand.Execute("1");
        vm.SaveStopAfterCommand.Execute(null);

        Assert.False(vm.IsStopAfterOpen);
        Assert.False(string.IsNullOrEmpty(vm.SeriesRows.Single(r => r.Name == "Spawn").StopAfterIssue));
    }

    [Fact]
    public void TheWantedActions_AreRegisteredInTheWantedScope_WithTheirKeys()
    {
        var wanted = InputActions.Core.Where(a => a.Scope == InputScope.Wanted).Select(a => a.Id).ToList();

        Assert.Contains(InputActionIds.WantedRequest, wanted);
        Assert.Contains(InputActionIds.WantedFollow, wanted);
        Assert.Contains(InputActionIds.WantedHide, wanted);
        Assert.Contains(InputActionIds.WantedTabPrevious, wanted);
        Assert.Contains(InputActionIds.WantedTabNext, wanted);
    }
}
