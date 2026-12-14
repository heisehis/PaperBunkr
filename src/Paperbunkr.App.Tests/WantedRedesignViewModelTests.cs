using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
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
public class WantedRedesignViewModelTests : IDisposable
{
    private static readonly DateTime Today = new(2026, 12, 2);
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_wanted_redesign_{Guid.NewGuid():N}.db");
    private readonly List<string> _copied = new();
    private readonly List<(string Message, bool IsError)> _toasts = new();
    private readonly List<int> _opened = new();
    private int _refreshes;
    private Action<string>? _promptAnswer;

    public WantedRedesignViewModelTests()
    {
        using var context = NewContext();
        context.Database.EnsureCreated();
        CredentialStore.Set(context, "Metron", CredentialKind.Username, "reader");
        CredentialStore.Set(context, "Metron", CredentialKind.Password, "pw");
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
        text => { _copied.Add(text); return Task.CompletedTask; },
        new GrabService(NewContext, _ => null, new ChannelEventPublisher()),
        post: a => a(),
        today: () => Today,
        notify: (message, isError) => _toasts.Add((message, isError)),
        refreshReleases: _ => { _refreshes++; return Task.CompletedTask; },
        openIssue: _opened.Add,
        promptText: (_, _, _, onConfirm) => _promptAnswer = onConfirm,
        utcNow: () => new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc));

    private WatchedSeries Follow(int metronId, string name)
    {
        using var context = NewContext();
        return WantedService.TrackVolume(context, new ComicVineVolume(metronId, name, "Image", 1992, 0, null), null, watchFutureReleases: true, ComicProvider.Metron);
    }

    private void Release(int id, int seriesId, string series, string number, DateTime store, DateTime? foc = null, string? type = "Ongoing Series", string publisher = "Image")
    {
        using var context = NewContext();
        context.PullListReleases.Add(new PullListRelease { ExternalIssueId = id, SeriesId = seriesId, SeriesName = series, IssueNumber = number, StoreDate = store, FocDate = foc, FetchedAt = DateTime.UtcNow });
        if (context.ReleaseSeries.Find(ComicProvider.Metron, seriesId) is null)
        {
            context.ReleaseSeries.Add(new ReleaseSeriesInfo { SeriesId = seriesId, Name = series, Publisher = publisher, SeriesType = type, FetchedAt = DateTime.UtcNow });
        }

        context.GetOrCreateAcquisitionSettings().PullListRefreshedAt = DateTime.UtcNow;
        context.SaveChanges();
    }

    [Fact]
    public void ThisWeek_ShowsYourPull_NewNumberOnes_AndTheOrderList()
    {
        Follow(10, "Spawn");
        Release(1, 10, "Spawn", "350", Today);
        Release(2, 10, "Spawn", "351", Today.AddDays(28), foc: Today.AddDays(5));
        Release(3, 20, "Absolute Flash", "1", Today.AddDays(1), publisher: "DC Comics");
        Release(4, 30, "Batman: Year One", "1", Today.AddDays(1), type: "Trade Paperback", publisher: "DC Comics");

        var vm = Create();
        vm.Refresh();

        Assert.True(vm.IsThisWeekTab);
        Assert.True(vm.ShowThisWeekContent);
        Assert.Equal("From your pull list · Wed Dec 2", vm.ThisWeekPullHeading);
        Assert.Equal("1 issue", vm.ThisWeekPullMeta);
        Assert.Equal("Spawn #350", Assert.Single(vm.ThisWeekPull).Title);
        var numberOne = Assert.Single(vm.ThisWeekNumberOnes);
        Assert.Equal("Absolute Flash #1", numberOne.Title);
        Assert.True(numberOne.IsNewNumberOne);
        var order = Assert.Single(vm.ThisWeekOrderBy);
        Assert.Equal("Spawn #351", order.Title);
        Assert.Equal("Order by Mon Dec 7", order.OrderByText);
    }

    [Fact]
    public async Task CopyPullSheet_CopiesTheOrderListAsText()
    {
        Follow(10, "Spawn");
        Release(2, 10, "Spawn", "351", Today.AddDays(28), foc: Today.AddDays(5));
        var vm = Create();
        vm.Refresh();

        await vm.CopyPullSheetCommand.ExecuteAsync(null);

        Assert.Contains("Spawn #351 - order by Mon Dec 7", Assert.Single(_copied));
        Assert.Contains(_toasts, t => t.Message == "Copied the pull sheet (1 issue).");
    }

    [Fact]
    public void WithNothingFollowed_ThisWeekInvitesYouToFollow_AndWithoutMetronItAsksForTheLogin()
    {
        Release(3, 20, "Absolute Flash", "1", Today.AddDays(1));
        var vm = Create();
        vm.Refresh();

        Assert.True(vm.ShowFollowSomething);
        Assert.False(vm.ShowNoPullThisWeek);

        using (var context = NewContext())
        {
            CredentialStore.Set(context, "Metron", CredentialKind.Username, string.Empty);
            CredentialStore.Set(context, "Metron", CredentialKind.Password, string.Empty);
        }

        vm.Refresh();
        Assert.True(vm.ShowMetronCard);
        Assert.False(vm.ShowThisWeekContent);
    }

    [Fact]
    public async Task TheHeaderButton_RefreshesReleases_WithoutADownloadService_AndSearchesWithOne()
    {
        var vm = Create();
        vm.Refresh();
        Assert.Equal("Refresh releases", vm.PrimaryActionText);

        await vm.PrimaryActionCommand.ExecuteAsync(null);
        Assert.Equal(1, _refreshes);

        using (var context = NewContext())
        {
            var settings = context.GetOrCreateAcquisitionSettings();
            settings.Enabled = true;
            settings.ProwlarrUrl = "http://localhost:9696";
            context.SaveChanges();
            CredentialStore.Set(context, "Prowlarr", CredentialKind.ApiKey, "key");
        }

        vm.Refresh();
        Assert.Equal("Search now", vm.PrimaryActionText);
        Assert.False(vm.ShowDownloadHint);
        await vm.PrimaryActionCommand.ExecuteAsync(null);
        Assert.Equal(1, _refreshes);
    }

    [Fact]
    public void ThePullList_PutsFollowedSeriesFirst_UnderSectionHeaders()
    {
        Follow(10, "Spawn");
        using (var context = NewContext())
        {
            WantedService.TrackVolume(context, new ComicVineVolume(11, "Hellboy", "Dark Horse", 1994, 0, null), null, watchFutureReleases: false, ComicProvider.Metron);
        }

        Release(2, 10, "Spawn", "351", Today.AddDays(7));
        var vm = Create();
        vm.Refresh();

        Assert.Equal(1, vm.FollowingCount);
        var headers = vm.PullListItems.OfType<PullListHeaderViewModel>().Select(h => h.Text).ToList();
        Assert.Equal(new[] { "FOLLOWING · 1", "TRACKED ONLY · 1" }, headers);
        var spawn = vm.PullListItems.OfType<WatchedSeriesRowViewModel>().First();
        Assert.Equal("Spawn", spawn.Name);
        Assert.Contains("next #351 Wed Dec 9", spawn.DetailText);
        Assert.True(vm.PullListItems.OfType<WatchedSeriesRowViewModel>().Last().IsTrackedOnly);
    }

    [Fact]
    public void FollowRules_FromThePullListMenu_ShowAsTags()
    {
        var watched = Follow(10, "Spawn");
        var vm = Create();
        vm.Refresh();
        var row = vm.SeriesRows.Single();

        vm.StopAfterCommand.Execute(row);
        _promptAnswer!("#360");
        row = vm.SeriesRows.Single();
        Assert.Equal("Stops after #360", row.StopsAfterTag);

        vm.TogglePauseCommand.Execute(row);
        row = vm.SeriesRows.Single();
        Assert.Equal("Paused", row.PausedTag);
        var menu = vm.BuildContextMenu(row)!;
        Assert.Contains(menu, e => e.Header == "Resume");
        Assert.Contains(menu, e => e.Header == "Pause when it ends" && e.IsChecked);

        vm.TogglePauseCommand.Execute(row);
        Assert.Null(vm.SeriesRows.Single().PausedTag);
        using var check = NewContext();
        Assert.Equal("360", check.WatchedSeries.Single(w => w.Id == watched.Id).StopAfterIssue);
    }

    [Fact]
    public void ABadStopAfterNumber_IsRejected()
    {
        Follow(10, "Spawn");
        var vm = Create();
        vm.Refresh();

        vm.StopAfterCommand.Execute(vm.SeriesRows.Single());
        _promptAnswer!("soon");

        Assert.Contains(_toasts, t => t.IsError);
        Assert.Null(vm.SeriesRows.Single().StopAfterIssue);
    }

    [Fact]
    public void ArrivedIssues_ShowInTheQueue_AndOnThisWeek_WithRead()
    {
        var watched = Follow(10, "Spawn");
        int issueId;
        using (var context = NewContext())
        {
            var series = new Series { Name = "Spawn" };
            context.Series.Add(series);
            context.SaveChanges();
            var issue = new Issue { SeriesId = series.Id, Number = "350" };
            context.Issues.Add(issue);
            context.SaveChanges();
            issueId = issue.Id;
            context.WantedIssues.Add(new WantedIssue
            {
                WatchedSeriesId = watched.Id, Provider = ComicProvider.Metron, ExternalIssueId = 1, IssueNumber = "350",
                Status = WantedIssueStatus.Imported, ImportedAt = new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc), IssueId = issue.Id, CreatedAt = DateTime.UtcNow,
            });
            context.WantedIssues.Add(new WantedIssue
            {
                WatchedSeriesId = watched.Id, Provider = ComicProvider.Metron, ExternalIssueId = 2, IssueNumber = "349",
                Status = WantedIssueStatus.Ignored, CreatedAt = DateTime.UtcNow,
            });
            context.SaveChanges();
        }

        var vm = Create();
        vm.Refresh();

        var arrived = Assert.Single(vm.ThisWeekArrived);
        vm.ReadArrivedRowCommand.Execute(arrived);
        Assert.Equal(new[] { issueId }, _opened);

        Assert.Equal(1, vm.QueueChips.Single(c => c.Filter == QueueFilter.Arrived).Count);
        Assert.Equal(1, vm.QueueChips.Single(c => c.Filter == QueueFilter.Ignored).Count);
        Assert.Equal(1, vm.QueueChips.Single(c => c.Filter == QueueFilter.All).Count);
        Assert.Equal(1, vm.QueueCount);
        Assert.False(vm.QueueChips.Single(c => c.Filter == QueueFilter.Downloading).IsAllowed);

        vm.QueueFilter = QueueFilter.Ignored;
        var ignored = vm.QueueItems.OfType<QueueIssueViewModel>().Single();
        vm.WantAgainCommand.Execute(ignored);
        using var check = NewContext();
        Assert.Equal(WantedIssueStatus.Wanted, check.WantedIssues.Single(w => w.IssueNumber == "349").Status);
    }

    [Fact]
    public void AWantedIssueAddedToTheLibrary_IsMarkedInYourLibrary_WithoutIHaveThis()
    {
        var watched = Follow(10, "Absolute Batman");
        Release(1, 10, "Absolute Batman", "12", Today);
        int issueId;
        using (var context = NewContext())
        {
            context.WantedIssues.Add(new WantedIssue { WatchedSeriesId = watched.Id, Provider = ComicProvider.Metron, ExternalIssueId = 1, IssueNumber = "12", Status = WantedIssueStatus.Wanted, CreatedAt = DateTime.UtcNow });
            var series = new Series { Name = "Absolute Batman (2024)" };
            context.Series.Add(series);
            context.SaveChanges();
            var issue = new Issue { SeriesId = series.Id, Number = "12" };
            context.Issues.Add(issue);
            context.SaveChanges();
            issueId = issue.Id;
            context.ComicMetadataExternalIds.Add(new ComicMetadataExternalId { EntityKind = ComicMetadataEntityKind.Issue, EntityId = issue.Id, Provider = ComicProvider.Metron, ExternalId = "1" });
            context.SaveChanges();
        }

        var alerts = new List<Paperbunkr.App.Models.ActivityAlert>();
        var previousSink = Paperbunkr.App.Services.WantedNotices.Sink;
        Paperbunkr.App.Services.WantedNotices.Sink = alerts.Add;
        try
        {
            var vm = Create();
            vm.Refresh();

            var queued = vm.QueueChips.Single(c => c.Filter == QueueFilter.Arrived);
            Assert.Equal("In your library", queued.Label);
            Assert.Equal(1, queued.Count);
            Assert.Equal("1 wanted issue is now in your library", Assert.Single(alerts).Title);
            var tile = Assert.Single(vm.ThisWeekPull);
            Assert.True(tile.IsOwned);
            Assert.Equal("In your library", tile.StatusText);
            Assert.False(tile.CanRequest);
            Assert.Equal(issueId, Assert.Single(vm.ThisWeekArrived).IssueId);

            vm.Refresh();
            Assert.Single(alerts);
        }
        finally
        {
            Paperbunkr.App.Services.WantedNotices.Sink = previousSink;
        }
    }

    [Fact]
    public void ReleaseChips_FilterTheShelfByFormat_AndNewNumberOnes()
    {
        Release(3, 20, "Absolute Flash", "1", Today.AddDays(1));
        Release(4, 30, "Batman: Year One", "1", Today.AddDays(1), type: "Trade Paperback");
        Release(5, 40, "Saga", "72", Today.AddDays(1));
        var vm = Create();
        vm.Refresh();
        vm.ActiveTab = WantedTab.Releases;

        Assert.True(vm.HasReleaseFormats);
        Assert.Equal(3, vm.ReleaseCount);

        vm.ReleaseChip = WantedScreenViewModel.ReleaseChipNewSeries;
        Assert.Equal("Absolute Flash #1", Assert.Single(vm.ReleaseDays.SelectMany(d => d.Rows)).Title);

        vm.ReleaseChip = nameof(ReleaseFormat.Collected);
        Assert.Equal("Batman: Year One #1", Assert.Single(vm.ReleaseDays.SelectMany(d => d.Rows)).Title);
    }
}
