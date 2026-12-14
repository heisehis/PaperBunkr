using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Tests.Acquisition;

public class PullListServiceTests : AcquisitionTestBase
{
    private static readonly DateTime Today = new(2026, 9, 23);

    [Fact]
    public async Task IncompleteSeriesInfo_IsRetriedAfterBackoff_WithoutDuplicateRows()
    {
        var source = new FakeSource();
        source.Entries.Add(Entry(1, 10, "Spawn", "1", Today));
        await PullListService.RefreshAsync(Context, source, Today, CancellationToken.None);
        var row = Context.ReleaseSeries.Single();
        Assert.Null(row.Publisher);
        row.FetchedAt = DateTime.UtcNow.AddDays(-2);
        Context.SaveChanges();
        source.Series[10] = new PullListSeriesInfo(10, "Spawn", "Image", 1992, 4321);
        await PullListService.RefreshAsync(Context, source, Today, CancellationToken.None);
        Assert.Equal("Image", Context.ReleaseSeries.Single().Publisher);
        Assert.Equal(4321, Context.ReleaseSeries.Single().ComicVineId);
        Assert.Equal(2, source.SeriesLookups.Count);
    }

    private sealed class FakeSource : IPullListSource
    {
        public ComicProvider Kind { get; set; } = ComicProvider.Metron;
        public List<PullListEntry> Entries { get; } = new();
        public Dictionary<int, PullListSeriesInfo> Series { get; } = new();
        public List<int> SeriesLookups { get; } = new();
        public (DateTime From, DateTime To)? Window { get; private set; }
        public int? RateLimitAfterLookups { get; set; }

        public Task<IReadOnlyList<PullListEntry>> GetReleasesAsync(DateTime from, DateTime to, CancellationToken cancellationToken)
        {
            Window = (from, to);
            return Task.FromResult<IReadOnlyList<PullListEntry>>(Entries.ToList());
        }

        public Task<PullListSeriesInfo?> GetSeriesInfoAsync(int seriesId, CancellationToken cancellationToken)
        {
            if (RateLimitAfterLookups is int limit && SeriesLookups.Count >= limit)
            {
                throw new ComicVineException("rate limited", 107);
            }

            SeriesLookups.Add(seriesId);
            return Task.FromResult(Series.TryGetValue(seriesId, out var info) ? info : null);
        }
    }

    private static PullListEntry Entry(int issueId, int seriesId, string series, string number, DateTime store) =>
        new(issueId, seriesId, series, number, store, null, null);

    private int TrackSpawn(ComicProvider provider, int volumeId, bool follow, out Series local)
    {
        local = new Series { Name = "Spawn" };
        Context.Series.Add(local);
        Context.SaveChanges();
        return WantedService.TrackVolume(Context, Volume(volumeId, "Spawn"), local.Id, follow, provider).Id;
    }

    [Fact]
    public async Task Refresh_FetchesTheWindowAroundToday_StoresIt_AndLooksUpEachSeriesOnce()
    {
        var source = new FakeSource();
        source.Entries.Add(Entry(1, 10, "Spawn", "350", Today.AddDays(7)));
        source.Entries.Add(Entry(2, 10, "Spawn", "351", Today.AddDays(14)));
        source.Entries.Add(Entry(3, 11, "Batman", "1", Today));
        source.Series[10] = new PullListSeriesInfo(10, "Spawn", "Image", 1992, 4321);
        source.Series[11] = new PullListSeriesInfo(11, "Batman", "DC Comics", 2016, null);

        int count = await PullListService.RefreshAsync(Context, source, Today, CancellationToken.None);

        Assert.Equal(3, count);
        Assert.Equal((Today.AddDays(-PullListService.DaysBack), Today.AddDays(PullListService.DaysAhead)), source.Window);
        Assert.Equal(3, Context.PullListReleases.Count());
        Assert.Equal("Image", Context.ReleaseSeries.Single(m => m.SeriesId == 10).Publisher);
        Assert.Equal(4321, Context.ReleaseSeries.Single(m => m.SeriesId == 10).ComicVineId);
        Assert.NotNull(Context.GetOrCreateAcquisitionSettings().PullListRefreshedAt);

        await PullListService.RefreshAsync(Context, source, Today, CancellationToken.None);
        Assert.Equal(2, source.SeriesLookups.Count);
        Assert.Equal(3, Context.PullListReleases.Count());
    }

    [Fact]
    public async Task Refresh_LooksUpFollowedSeriesFirst_StopsAtTheCap_AndKeepsWhatItHasWhenRateLimited()
    {
        TrackSpawn(ComicProvider.ComicVine, 4321, follow: true, out _);
        var source = new FakeSource();
        source.Entries.Add(Entry(1, 20, "Aardvark", "1", Today.AddDays(7)));
        source.Entries.Add(Entry(2, 21, "Batman", "1", Today.AddDays(7)));
        source.Entries.Add(Entry(3, 22, "Spawn", "350", Today.AddDays(7)));

        await PullListService.RefreshAsync(Context, source, Today, CancellationToken.None, maxSeriesLookups: 1);
        Assert.Equal(new[] { 22 }, source.SeriesLookups);

        source.RateLimitAfterLookups = 2;
        await PullListService.RefreshAsync(Context, source, Today, CancellationToken.None);
        Assert.Equal(2, source.SeriesLookups.Count);
        Assert.Equal(2, Context.ReleaseSeries.Count());
    }

    [Fact]
    public async Task FetchRange_StoresOnlyThatRange_AndLeavesTheRestOfTheCacheAlone()
    {
        PullListService.Store(Context, ComicProvider.Metron, new[] { Entry(1, 10, "Spawn", "350", Today), Entry(2, 10, "Spawn", "351", Today.AddDays(7)) }, DateTime.UtcNow);
        var source = new FakeSource();
        source.Entries.Add(Entry(3, 11, "Batman", "1", Today.AddDays(70)));
        source.Series[11] = new PullListSeriesInfo(11, "Batman", "DC Comics", 2016, null);

        int count = await PullListService.FetchRangeAsync(Context, source, Today.AddDays(66), Today.AddDays(72), CancellationToken.None);

        Assert.Equal(1, count);
        Assert.Equal((Today.AddDays(66), Today.AddDays(72)), source.Window);
        Assert.Equal(3, Context.PullListReleases.Count());
        Assert.Equal("DC Comics", Context.ReleaseSeries.Single(m => m.SeriesId == 11).Publisher);
        Assert.Null(Context.GetOrCreateAcquisitionSettings().PullListRefreshedAt);
    }

    [Fact]
    public async Task FetchRange_DropsCachedReleasesInsideTheRangeThatTheSourceNoLongerReturns()
    {
        PullListService.Store(Context, ComicProvider.Metron, new[] { Entry(1, 10, "Spawn", "350", Today.AddDays(70)), Entry(2, 10, "Spawn", "351", Today) }, DateTime.UtcNow);
        var source = new FakeSource();

        await PullListService.FetchRangeAsync(Context, source, Today.AddDays(66), Today.AddDays(72), CancellationToken.None);

        Assert.Equal(2, Assert.Single(Context.PullListReleases).ExternalIssueId);
    }

    [Fact]
    public async Task FetchRange_CapsSeriesLookups()
    {
        var source = new FakeSource();
        for (int i = 0; i < 5; i++)
        {
            source.Entries.Add(Entry(i + 1, 100 + i, $"Series {i}", "1", Today.AddDays(70)));
        }

        await PullListService.FetchRangeAsync(Context, source, Today.AddDays(66), Today.AddDays(72), CancellationToken.None, maxSeriesLookups: 2);

        Assert.Equal(2, source.SeriesLookups.Count);
    }

    [Fact]
    public void Store_DropsReleasesTheSourceNoLongerReturns()
    {
        PullListService.Store(Context, ComicProvider.Metron, new[] { Entry(1, 10, "Spawn", "350", Today), Entry(2, 10, "Spawn", "351", Today.AddDays(7)) }, DateTime.UtcNow);
        PullListService.Store(Context, ComicProvider.Metron, new[] { Entry(2, 10, "Spawn", "351", Today.AddDays(8)) }, DateTime.UtcNow);

        var remaining = Assert.Single(Context.PullListReleases);
        Assert.Equal(2, remaining.ExternalIssueId);
        Assert.Equal(Today.AddDays(8), remaining.StoreDate);
    }

    [Fact]
    public void AFollowedMetronSeries_GetsItsUpcomingReleasesAsWants_ButNotLastWeeks()
    {
        int watchedId = TrackSpawn(ComicProvider.Metron, 10, follow: true, out _);
        PullListService.Store(Context, ComicProvider.Metron, new[]
        {
            Entry(1, 10, "Spawn", "349", Today.AddDays(-5)),
            Entry(2, 10, "Spawn", "350", Today.AddDays(7)),
            Entry(3, 99, "Batman", "1", Today.AddDays(7)),
        }, DateTime.UtcNow);

        int requested = PullListService.PromoteFollowedReleases(Context, Today);

        Assert.Equal(1, requested);
        var wanted = Assert.Single(Context.WantedIssues);
        Assert.Equal(watchedId, wanted.WatchedSeriesId);
        Assert.Equal("350", wanted.IssueNumber);
        Assert.Equal(ComicProvider.Metron, wanted.Provider);
        Assert.Equal(2, wanted.ExternalIssueId);
        Assert.Equal(Today.AddDays(7), wanted.StoreDate);
        Assert.Single(Upcoming());

        Assert.Equal(0, PullListService.PromoteFollowedReleases(Context, Today));
    }

    private List<WantedIssue> Upcoming() => WantedService.Upcoming(Context, Today).ToList();

    [Fact]
    public async Task RunWeekly_FetchesTheListAndRequestsFollowedReleases_WithAcquisitionOffAndNoProwlarr()
    {
        Assert.False(Context.GetOrCreateAcquisitionSettings().Enabled);
        Assert.Equal(string.Empty, Context.GetOrCreateAcquisitionSettings().ProwlarrUrl);
        TrackSpawn(ComicProvider.Metron, 10, follow: true, out _);
        var source = new FakeSource();
        source.Entries.Add(Entry(2, 10, "Spawn", "350", Today.AddDays(1)));
        source.Entries.Add(Entry(3, 99, "Batman", "1", Today.AddDays(1)));

        var result = await PullListService.RunWeeklyAsync(Context, source, Today, CancellationToken.None);

        Assert.True(result.HasSource);
        Assert.Equal(2, result.Releases);
        Assert.Equal("350", Assert.Single(result.NewWants).IssueNumber);
        Assert.Equal(2, Context.PullListReleases.Count());
        Assert.NotNull(Context.GetOrCreateAcquisitionSettings().PullListRefreshedAt);
        Assert.Equal((Today.AddDays(-PullListService.DaysBack), Today.AddDays(PullListService.DaysAhead)), source.Window);
    }

    [Fact]
    public async Task RunWeekly_WithNoSourceConnected_DoesNothing()
    {
        var result = await PullListService.RunWeeklyAsync(Context, null, Today, CancellationToken.None);

        Assert.False(result.HasSource);
        Assert.Empty(Context.PullListReleases);
        Assert.Null(Context.GetOrCreateAcquisitionSettings().PullListRefreshedAt);
    }

    [Fact]
    public void AFollowedComicVineSeries_IsRecognisedThroughMetronsComicVineId()
    {
        int watchedId = TrackSpawn(ComicProvider.ComicVine, 4321, follow: true, out _);
        Context.ReleaseSeries.Add(new ReleaseSeriesInfo { Provider = ComicProvider.Metron, SeriesId = 10, Name = "Spawn", ComicVineId = 4321, FetchedAt = DateTime.UtcNow });
        Context.ReleaseSeries.Add(new ReleaseSeriesInfo { Provider = ComicProvider.Metron, SeriesId = 12, Name = "Spawn", ComicVineId = 9999, FetchedAt = DateTime.UtcNow });
        Context.SaveChanges();
        PullListService.Store(Context, ComicProvider.Metron, new[] { Entry(1, 10, "Spawn", "350", Today.AddDays(7)), Entry(2, 12, "Spawn", "1", Today.AddDays(7)) }, DateTime.UtcNow);

        Assert.Equal(1, PullListService.PromoteFollowedReleases(Context, Today));

        var wanted = Assert.Single(Context.WantedIssues);
        Assert.Equal(watchedId, wanted.WatchedSeriesId);
        Assert.Equal(ComicProvider.Metron, wanted.Provider);
        Assert.Equal("350", wanted.IssueNumber);
    }

    [Fact]
    public void ANumberTheLibraryOwnsOrTheSeriesAlreadyWants_IsNotRequestedAgain()
    {
        int watchedId = TrackSpawn(ComicProvider.Metron, 10, follow: true, out var local);
        Context.Issues.Add(new Issue { SeriesId = local.Id, Number = "350", FilePath = "C:\\x\\350.cbz" });
        Context.SaveChanges();
        var watched = Context.WatchedSeries.Single();
        WantedService.Request(Context, watched, new ComicVineIssue(777, "351", null, Today.AddDays(14), null, null, 10));
        PullListService.Store(Context, ComicProvider.Metron, new[]
        {
            Entry(1, 10, "Spawn", "350", Today.AddDays(7)),
            Entry(2, 10, "Spawn", "351", Today.AddDays(14)),
            Entry(3, 10, "Spawn", "352", Today.AddDays(21)),
        }, DateTime.UtcNow);

        Assert.Equal(1, PullListService.PromoteFollowedReleases(Context, Today));
        Assert.Equal(new[] { "351", "352" }, Context.WantedIssues.Where(w => w.WatchedSeriesId == watchedId).AsEnumerable().Select(w => w.IssueNumber).OrderBy(n => n));
    }

    [Fact]
    public void AWantFromTheWeeklyList_HidesTheSameNumberFromAComicVineCatalogsMissingList()
    {
        TrackSpawn(ComicProvider.ComicVine, 4321, follow: true, out _);
        var watched = Context.WatchedSeries.Single();
        WantedService.RefreshCatalog(Context, watched, new[]
        {
            new ComicVineIssue(5001, "350", null, Today.AddDays(7), null, null, 4321),
            new ComicVineIssue(5002, "351", null, Today.AddDays(14), null, null, 4321),
        });
        var release = new PullListRelease { ExternalIssueId = 1, SeriesId = 10, SeriesName = "Spawn", IssueNumber = "350", StoreDate = Today.AddDays(7) };

        Assert.NotNull(WantedService.RequestFromRelease(Context, watched, release));

        var missing = WantedService.GetMissing(Context, watched);
        Assert.Equal("351", Assert.Single(missing).IssueNumber);
        Assert.Equal(1, WantedService.PromoteFollowedUpcoming(Context, Today));
        Assert.Equal(2, Context.WantedIssues.Count());
    }

    [Fact]
    public void IsDue_RefetchesAboutTwiceADay_AndAnHourApartForManualRuns()
    {
        var now = new DateTime(2026, 9, 23, 12, 0, 0, DateTimeKind.Utc);
        Assert.True(PullListService.IsDue(Context, now, manual: false));

        Context.GetOrCreateAcquisitionSettings().PullListRefreshedAt = now.AddMinutes(-30);
        Context.SaveChanges();
        Assert.False(PullListService.IsDue(Context, now, manual: false));
        Assert.False(PullListService.IsDue(Context, now, manual: true));

        Context.GetOrCreateAcquisitionSettings().PullListRefreshedAt = now.AddHours(-2);
        Context.SaveChanges();
        Assert.False(PullListService.IsDue(Context, now, manual: false));
        Assert.True(PullListService.IsDue(Context, now, manual: true));

        Context.GetOrCreateAcquisitionSettings().PullListRefreshedAt = now.AddHours(-13);
        Context.SaveChanges();
        Assert.True(PullListService.IsDue(Context, now, manual: false));
    }

    [Fact]
    public void CacheCovers_OnlyTheWindowAroundToday_AndOnlyWhileTheCacheIsFresh()
    {
        var now = new DateTime(2026, 12, 2, 9, 0, 0, DateTimeKind.Utc);
        var today = new DateTime(2026, 12, 2);
        var thisWeek = (From: new DateTime(2026, 11, 30), To: new DateTime(2026, 12, 6));

        Assert.True(PullListService.CacheCovers(now.AddHours(-3), now, today, thisWeek.From, thisWeek.To));
        Assert.True(PullListService.CacheCovers(now.AddHours(-3), now, today, new DateTime(2026, 12, 28), new DateTime(2026, 12, 30)));
        Assert.False(PullListService.CacheCovers(now.AddHours(-3), now, today, new DateTime(2026, 11, 23), new DateTime(2026, 11, 29)));
        Assert.False(PullListService.CacheCovers(now.AddHours(-3), now, today, new DateTime(2026, 12, 28), new DateTime(2027, 1, 3)));

        Assert.False(PullListService.CacheCovers(null, now, today, thisWeek.From, thisWeek.To));
        Assert.False(PullListService.CacheCovers(new DateTime(2026, 10, 10, 20, 32, 29, DateTimeKind.Utc), now, today, thisWeek.From, thisWeek.To));
        Assert.False(PullListService.CacheCovers(now - PullListService.CacheTrustAge, now, today, thisWeek.From, thisWeek.To));
    }

    [Fact]
    public void AHiddenRelease_IsNeverRequested_AndStaysHiddenThroughARefresh()
    {
        TrackSpawn(ComicProvider.Metron, 10, follow: true, out _);
        PullListService.Store(Context, ComicProvider.Metron, new[] { Entry(1, 10, "Spawn", "350", Today.AddDays(7)), Entry(2, 10, "Spawn", "351", Today.AddDays(14)) }, DateTime.UtcNow);
        Context.PullListReleases.Single(r => r.ExternalIssueId == 1).IsHidden = true;
        Context.SaveChanges();

        var created = PullListService.PromoteFollowedReleasesDetailed(Context, Today);

        var wanted = Assert.Single(created);
        Assert.Equal("351", wanted.IssueNumber);
        Assert.Equal("Spawn", wanted.WatchedSeries!.Name);

        PullListService.Store(Context, ComicProvider.Metron, new[] { Entry(1, 10, "Spawn", "350", Today.AddDays(9)), Entry(2, 10, "Spawn", "351", Today.AddDays(14)) }, DateTime.UtcNow);
        Assert.True(Context.PullListReleases.Single(r => r.ExternalIssueId == 1).IsHidden);
    }

    [Fact]
    public void ASeriesWithoutACover_TakesTheFirstIssuesCover_ButNeverReplacesOneItHas()
    {
        var metron = WantedService.TrackVolume(Context, new ComicVineVolume(10, "Spawn", "Image", 1992, 300, null), null, false, ComicProvider.Metron);
        WantedService.RefreshCatalog(Context, metron, new[]
        {
            new ComicVineIssue(2, "2", null, Today.AddDays(-30), null, "https://x/second.jpg", 10),
            new ComicVineIssue(1, "1", null, Today.AddDays(-60), null, "https://x/first.jpg", 10),
            new ComicVineIssue(3, "3", null, Today.AddDays(-5), null, null, 10),
        });
        Assert.Equal("https://x/first.jpg", metron.CoverImageUrl);

        var comicVine = WantedService.TrackVolume(Context, new ComicVineVolume(20, "Batman", "DC", 2016, 50, "https://cv/volume.jpg"), null, false);
        WantedService.RefreshCatalog(Context, comicVine, new[] { new ComicVineIssue(9, "1", null, Today, null, "https://cv/issue.jpg", 20) });
        Assert.Equal("https://cv/volume.jpg", comicVine.CoverImageUrl);
    }

    [Fact]
    public void CachedCovers_GivesTheNewestReleaseCoverPerSeries_AndNothingForSeriesNotInTheList()
    {
        Context.PullListReleases.AddRange(
            new PullListRelease { ExternalIssueId = 1, SeriesId = 10, SeriesName = "Spawn", IssueNumber = "349", StoreDate = Today.AddDays(-7), CoverImageUrl = "https://x/old.jpg" },
            new PullListRelease { ExternalIssueId = 2, SeriesId = 10, SeriesName = "Spawn", IssueNumber = "350", StoreDate = Today.AddDays(7), CoverImageUrl = "https://x/new.jpg" },
            new PullListRelease { ExternalIssueId = 3, SeriesId = 11, SeriesName = "Batman", IssueNumber = "1", StoreDate = Today, CoverImageUrl = null });
        Context.SaveChanges();

        var covers = PullListService.CachedCovers(Context, new[] { 10, 11, 12 });

        Assert.Equal("https://x/new.jpg", covers[10]);
        Assert.False(covers.ContainsKey(11));
        Assert.False(covers.ContainsKey(12));
    }

    [Fact]
    public async Task AComicVineList_IsKeptApartFromMetrons_WithItsOwnSeriesInfoAndALowerLookupCap()
    {
        PullListService.Store(Context, ComicProvider.Metron, new[] { Entry(1, 10, "Spawn", "350", Today.AddDays(7)) }, DateTime.UtcNow);
        Context.ReleaseSeries.Add(new ReleaseSeriesInfo { Provider = ComicProvider.Metron, SeriesId = 10, Name = "Spawn", FetchedAt = DateTime.UtcNow });
        Context.SaveChanges();

        var source = new FakeSource { Kind = ComicProvider.ComicVine };
        for (int i = 0; i < PullListService.MaxComicVineSeriesLookupsPerRefresh + 15; i++)
        {
            source.Entries.Add(Entry(100 + i, 10 + i, $"Series {i:00}", "1", Today.AddDays(7)));
            source.Series[10 + i] = new PullListSeriesInfo(10 + i, $"Series {i:00}", "DC", 2020, null);
        }

        await PullListService.RefreshAsync(Context, source, Today, CancellationToken.None);

        Assert.Equal(PullListService.MaxComicVineSeriesLookupsPerRefresh, source.SeriesLookups.Count);
        Assert.All(Context.PullListReleases, r => Assert.Equal(ComicProvider.ComicVine, r.Provider));
        Assert.Equal(ComicProvider.ComicVine, PullListService.ListProvider(Context));
        Assert.Contains(Context.ReleaseSeries, m => m.Provider == ComicProvider.Metron && m.SeriesId == 10);
        Assert.Contains(Context.ReleaseSeries, m => m.Provider == ComicProvider.ComicVine && m.SeriesId == 10);
    }

    [Fact]
    public void AFollowedComicVineSeries_IsMatchedByVolumeIdAgainstAComicVineList_AndTheWantIsComicVines()
    {
        int watchedId = TrackSpawn(ComicProvider.ComicVine, 4321, follow: true, out _);
        TrackSpawnOnMetronToo();
        PullListService.Store(Context, ComicProvider.ComicVine, new[]
        {
            Entry(1, 4321, "Spawn", "350", Today.AddDays(7)),
            Entry(2, 555, "Batman", "1", Today.AddDays(7)),
        }, DateTime.UtcNow);

        int requested = PullListService.PromoteFollowedReleases(Context, Today);

        Assert.Equal(1, requested);
        var wanted = Assert.Single(Context.WantedIssues);
        Assert.Equal(watchedId, wanted.WatchedSeriesId);
        Assert.Equal(ComicProvider.ComicVine, wanted.Provider);
        Assert.Equal(1, wanted.ExternalIssueId);
    }

    private void TrackSpawnOnMetronToo()
    {
        var other = new Series { Name = "Unrelated" };
        Context.Series.Add(other);
        Context.SaveChanges();
        WantedService.TrackVolume(Context, Volume(4321, "Unrelated"), other.Id, watchFutureReleases: true, ComicProvider.Metron);
    }

    [Fact]
    public void AMetronTrackedSeries_IsNotMatchedByAComicVineList()
    {
        TrackSpawn(ComicProvider.Metron, 10, follow: true, out _);
        PullListService.Store(Context, ComicProvider.ComicVine, new[] { Entry(1, 10, "Spawn", "350", Today.AddDays(7)) }, DateTime.UtcNow);

        Assert.Equal(0, PullListService.PromoteFollowedReleases(Context, Today));
        Assert.Empty(Context.WantedIssues);
    }
}
