using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Tests.Acquisition;

public class WantedRedesignTests : AcquisitionTestBase
{
    private static readonly DateTime Today = new(2026, 12, 2);

    private PullListRelease Release(int id, int seriesId, string series, string number, DateTime store, DateTime? foc = null)
    {
        var release = new PullListRelease { ExternalIssueId = id, SeriesId = seriesId, SeriesName = series, IssueNumber = number, StoreDate = store, FocDate = foc, FetchedAt = DateTime.UtcNow };
        Context.PullListReleases.Add(release);
        Context.SaveChanges();
        return release;
    }

    private void SeriesInfo(int id, string name, string? type, string? publisher = "Image", string? status = null)
    {
        Context.ReleaseSeries.Add(new ReleaseSeriesInfo { SeriesId = id, Name = name, SeriesType = type, Publisher = publisher, Status = status, FetchedAt = DateTime.UtcNow });
        Context.SaveChanges();
    }

    private WatchedSeries Follow(int metronSeriesId, string name, int? localSeriesId = null) =>
        WantedService.TrackVolume(Context, Volume(metronSeriesId, name), localSeriesId, watchFutureReleases: true, ComicProvider.Metron);

    [Theory]
    [InlineData("Ongoing Series", ReleaseFormat.Ongoing)]
    [InlineData("Cancelled Series", ReleaseFormat.Ongoing)]
    [InlineData("Limited Series", ReleaseFormat.Limited)]
    [InlineData("Mini-Series", ReleaseFormat.Limited)]
    [InlineData("One-Shot", ReleaseFormat.OneShot)]
    [InlineData("Trade Paperback", ReleaseFormat.Collected)]
    [InlineData("Hard Cover", ReleaseFormat.Collected)]
    [InlineData("Graphic Novel", ReleaseFormat.Collected)]
    [InlineData("Omnibus", ReleaseFormat.Collected)]
    [InlineData("Annual Series", ReleaseFormat.Other)]
    [InlineData(null, ReleaseFormat.Unknown)]
    public void SeriesTypes_MapToTheReleaseChips(string? type, ReleaseFormat expected) =>
        Assert.Equal(expected, NewIssueRules.FormatOf(type));

    [Fact]
    public void ANewNumberOne_IsIssueOneOfAnOngoingLimitedOrOneShotSeries_OrOfAnUnknownType()
    {
        Assert.True(NewIssueRules.IsNewNumberOne("1", "Ongoing Series"));
        Assert.True(NewIssueRules.IsNewNumberOne("1", null));
        Assert.True(NewIssueRules.IsNewNumberOne("1", "One-Shot"));
        Assert.False(NewIssueRules.IsNewNumberOne("1", "Trade Paperback"));
        Assert.False(NewIssueRules.IsNewNumberOne("2", "Ongoing Series"));
    }

    [Fact]
    public void TheDigest_ListsThisWeeksPull_NewNumberOnes_OrderDeadlines_AndTheCost()
    {
        Follow(10, "Spawn");
        SeriesInfo(10, "Spawn", "Ongoing Series");
        SeriesInfo(20, "Absolute Flash", "Ongoing Series", "DC Comics");
        SeriesInfo(30, "Batman: Year One", "Trade Paperback", "DC Comics");
        var spawn = Release(1, 10, "Spawn", "350", Today, foc: Today.AddDays(-20));
        spawn.Price = 3.99m;
        spawn.PriceCurrency = "USD";
        Release(2, 10, "Spawn", "351", Today.AddDays(28), foc: Today.AddDays(5));
        Release(3, 20, "Absolute Flash", "1", Today.AddDays(1));
        Release(4, 30, "Batman: Year One", "1", Today.AddDays(1));
        Release(5, 20, "Absolute Flash", "2", Today.AddDays(29), foc: Today.AddDays(6));
        Context.SaveChanges();

        var digest = WeeklyDigest.Build(Context, Today, DateTime.UtcNow);

        Assert.Equal(new DateTime(2026, 11, 30), digest.WeekStart);
        Assert.Equal("350", Assert.Single(digest.PullList).Release.IssueNumber);
        Assert.Equal("Absolute Flash", Assert.Single(digest.NewNumberOnes).Release.SeriesName);
        Assert.Equal("351", Assert.Single(digest.OrderBy).Release.IssueNumber);
        Assert.Equal("$3.99", WeeklyDigest.FormatCost(digest.Cost!));
    }

    [Fact]
    public void AReleaseYouRequested_IsOnYourPull_EvenWithoutFollowingTheSeries()
    {
        var watched = WantedService.TrackVolume(Context, Volume(20, "Absolute Flash"), null, watchFutureReleases: false, ComicProvider.Metron);
        var release = Release(3, 20, "Absolute Flash", "1", Today.AddDays(1));
        WantedService.RequestFromRelease(Context, watched, release);

        var digest = WeeklyDigest.Build(Context, Today, DateTime.UtcNow);

        Assert.True(Assert.Single(digest.PullList).IsRequested);
    }

    [Fact]
    public void ThePullSheet_GroupsByPublisher_WithOrderDates()
    {
        SeriesInfo(10, "Spawn", "Ongoing Series", "Image");
        SeriesInfo(20, "Absolute Flash", "Ongoing Series", "DC Comics");
        var items = new[]
        {
            new DigestRelease(Release(1, 10, "Spawn", "351", Today.AddDays(28), Today.AddDays(5)), Context.ReleaseSeries.Find(ComicProvider.Metron, 10), true, false),
            new DigestRelease(Release(2, 20, "Absolute Flash", "2", Today.AddDays(29), Today.AddDays(6)), Context.ReleaseSeries.Find(ComicProvider.Metron, 20), true, false),
        };

        string text = PullSheetFormatter.Format(items, Today);

        Assert.Equal("Pull sheet - Dec 2, 2026\n\nDC Comics\nAbsolute Flash #2 - order by Tue Dec 8\n\nImage\nSpawn #351 - order by Mon Dec 7\n", text);
    }

    [Fact]
    public async Task StopAfter_CapsPromotion_AndPausesOnceTheLastIssueIsWanted()
    {
        var watched = Follow(10, "Spawn");
        FollowRules.SetStopAfter(Context, watched.Id, "#351");
        PullListService.Store(Context, ComicProvider.Metron, new[]
        {
            new PullListEntry(1, 10, "Spawn", "351", Today.AddDays(7), null, null),
            new PullListEntry(2, 10, "Spawn", "352", Today.AddDays(14), null, null),
        }, DateTime.UtcNow);

        var made = PullListService.PromoteFollowedReleasesDetailed(Context, Today);
        var paused = FollowRules.Apply(Context);

        Assert.Equal("351", Assert.Single(made).IssueNumber);
        Assert.Equal(watched.Id, Assert.Single(paused).Id);
        using var check = NewContext();
        var row = check.WatchedSeries.Single();
        Assert.True(row.IsPaused);
        Assert.Equal(WatchedSeriesPauseReason.StoppedAfter, row.PausedReason);
        await Task.CompletedTask;
    }

    [Fact]
    public void AnEndedSeries_IsPausedWhenItsRuleIsOn_AndResumingTurnsTheRuleOff()
    {
        var series = new Series { Name = "Saga", Status = SeriesStatus.Completed };
        Context.Series.Add(series);
        Context.SaveChanges();
        var watched = Follow(10, "Saga", series.Id);

        Assert.Single(FollowRules.Apply(Context));
        Assert.Equal(WatchedSeriesPauseReason.SeriesEnded, Context.WatchedSeries.Single().PausedReason);

        FollowRules.SetPaused(Context, watched.Id, paused: false);

        var row = Context.WatchedSeries.Single();
        Assert.False(row.IsPaused);
        Assert.False(row.PauseWhenEnded);
        Assert.Empty(FollowRules.Apply(Context));
    }

    [Fact]
    public void AMetronOnlyFollow_UsesTheCachedSeriesStatus()
    {
        Follow(10, "Saga");
        SeriesInfo(10, "Saga", "Ongoing Series", status: "Completed");

        Assert.Single(FollowRules.Apply(Context));
    }

    [Fact]
    public void ManualPause_StopsPromotion_UntilResumed()
    {
        var watched = Follow(10, "Spawn");
        FollowRules.SetPaused(Context, watched.Id, paused: true);
        PullListService.Store(Context, ComicProvider.Metron, new[] { new PullListEntry(1, 10, "Spawn", "351", Today.AddDays(7), null, null) }, DateTime.UtcNow);

        Assert.Empty(PullListService.PromoteFollowedReleasesDetailed(Context, Today));

        FollowRules.SetPaused(Context, watched.Id, paused: false);
        Assert.Single(PullListService.PromoteFollowedReleasesDetailed(Context, Today));
    }

    [Fact]
    public async Task Prices_AreFetchedOnlyForYourPull_AndARateLimitStopsQuietly()
    {
        Follow(10, "Spawn");
        Release(1, 10, "Spawn", "350", Today);
        Release(2, 10, "Spawn", "351", Today.AddDays(7));
        Release(3, 99, "Batman", "1", Today);
        var source = new PriceSource { [1] = new PullListIssuePrice(3.99m, "USD"), [2] = new PullListIssuePrice(4.99m, "USD") };
        source.RateLimitAfter = 1;

        int priced = await ReleasePriceFetcher.FetchAsync(Context, source, Today.AddDays(-7), Today.AddDays(28), CancellationToken.None);

        Assert.Equal(1, priced);
        Assert.Equal(new[] { 1, 2 }, source.Asked);
        using var check = NewContext();
        Assert.Equal(3.99m, check.PullListReleases.Single(r => r.ExternalIssueId == 1).Price);
        Assert.Null(check.PullListReleases.Single(r => r.ExternalIssueId == 2).PriceFetchedAt);
        Assert.Null(check.PullListReleases.Single(r => r.ExternalIssueId == 3).PriceFetchedAt);
    }

    [Fact]
    public void TheWeeksCost_UsesTheMostCommonCurrency_AndSaysWhenPricesAreMissing()
    {
        DigestRelease D(decimal? price, string? currency) => new(new PullListRelease { Price = price, PriceCurrency = currency }, null, true, false);

        var cost = WeeklyDigest.CostOf(new[] { D(3.99m, "USD"), D(4.99m, "USD"), D(5m, "CAD"), D(null, null) })!;

        Assert.Equal(8.98m, cost.Total);
        Assert.Equal("$8.98 (some prices missing)", WeeklyDigest.FormatCost(cost));
        Assert.Null(WeeklyDigest.CostOf(new[] { D(null, null) }));
    }

    [Fact]
    public void MetronPriceParsing_ReadsStringAndNumberPrices_DefaultingToDollars()
    {
        Assert.Equal(new PullListIssuePrice(3.99m, "USD"), MetronClient.ParsePrice(new System.Text.Json.Nodes.JsonObject { ["price"] = "3.99" }));
        Assert.Equal(new PullListIssuePrice(4.99m, "GBP"), MetronClient.ParsePrice(new System.Text.Json.Nodes.JsonObject { ["price"] = 4.99, ["price_currency"] = "gbp" }));
        Assert.Null(MetronClient.ParsePrice(new System.Text.Json.Nodes.JsonObject { ["price"] = null }));
        Assert.Null(MetronClient.ParsePrice(new System.Text.Json.Nodes.JsonObject { ["price"] = "0.00" }));
    }

    [Fact]
    public async Task GapRequests_UseTheTrackedSeries_SkipWhatIsWanted_AndReportNumbersNotInTheCatalog()
    {
        var series = new Series { Name = "Hellboy" };
        Context.Series.Add(series);
        Context.SaveChanges();
        var watched = WantedService.TrackVolume(Context, Volume(100, "Hellboy"), series.Id, watchFutureReleases: false);
        WantedService.Request(Context, watched, CvIssue(503, "3", volumeId: 100));
        var client = new FakeComicVine();
        client.IssuesByVolume[100] = new List<ComicVineIssue> { CvIssue(502, "2"), CvIssue(503, "3") };

        var plan = GapRequestService.Plan(Context, series.Id, "Hellboy", new[] { 2, 3, 9 });
        var result = await GapRequestService.RequestAsync(Context, plan, _ => client, CancellationToken.None);

        Assert.Equal(new[] { "2", "9" }, plan.ToAdd);
        Assert.Equal(1, plan.AlreadyWanted);
        Assert.Equal(new GapRequestResult(1, 1), result);
        Assert.Equal(new[] { "2", "3" }, Context.WantedIssues.Select(w => w.IssueNumber).OrderBy(n => n).ToArray());
    }

    [Fact]
    public void AGapInASeriesWithNoProviderLink_CantBeMatched()
    {
        var series = new Series { Name = "Mystery" };
        Context.Series.Add(series);
        Context.SaveChanges();

        var plan = GapRequestService.Plan(Context, series.Id, "Mystery", new[] { 4 });
        var preview = new RequestPreview(new[] { plan.ToPreviewGroup() });

        Assert.False(plan.CanMatch);
        Assert.Equal(0, preview.ToAddCount);
        Assert.Contains("can't be matched", preview.Message);
        Assert.StartsWith("Mystery: not linked", preview.Lines().Single());
    }

    [Fact]
    public void ThePreview_ListsNumbers_AndWhatIsAlreadyThere()
    {
        var preview = new RequestPreview(new[]
        {
            new RequestPreviewGroup("Spawn", new[] { "1", "2" }, AlreadyWanted: 1, AlreadyOwned: 3),
            new RequestPreviewGroup("Saga", new[] { "5" }, 0, 0),
        });

        Assert.Equal("Request 3 issues", preview.ConfirmLabel);
        Assert.Equal("3 issues from 2 series will be added to Wanted.", preview.Message);
        Assert.Equal("Spawn: #1, #2 · 1 already wanted · 3 already yours", preview.Lines()[0]);
    }

    [Fact]
    public void Readiness_NeedsAcquisitionOnAndProwlarr_ForADownloadService()
    {
        Assert.False(AcquisitionReadiness.HasDownloadService(Context));
        Assert.False(AcquisitionReadiness.HasReleaseSource(Context));

        var settings = Context.GetOrCreateAcquisitionSettings();
        settings.ProwlarrUrl = "http://localhost:9696";
        Context.SaveChanges();
        CredentialStore.Set(Context, "Prowlarr", CredentialKind.ApiKey, "key");
        Assert.True(AcquisitionReadiness.IsDownloadServiceConfigured(Context));
        Assert.False(AcquisitionReadiness.HasDownloadService(Context));

        settings.Enabled = true;
        Context.SaveChanges();
        Assert.True(AcquisitionReadiness.HasDownloadService(Context));
    }

    [Fact]
    public async Task ARefresh_SavesTheListAndItsTime_EvenWhenSeriesLookupsKeepFailing()
    {
        var source = new FlakySource { Entries = Enumerable.Range(1, 6).Select(i => new PullListEntry(i, 100 + i, $"Series {i}", "1", Today, null, null)).ToList() };

        int count = await PullListService.RefreshAsync(Context, source, Today, CancellationToken.None);

        Assert.Equal(6, count);
        Assert.Equal(6, Context.PullListReleases.Count());
        Assert.NotNull(Context.GetOrCreateAcquisitionSettings().PullListRefreshedAt);
        Assert.Equal(PullListService.MaxConsecutiveLookupFailures, source.Lookups);
    }

    [Fact]
    public async Task SeriesCachedBeforeTypesExisted_AreLookedUpAgainRightAway()
    {
        Context.ReleaseSeries.Add(new ReleaseSeriesInfo { SeriesId = 10, Name = "Spawn", Publisher = "Image", ComicVineId = 4321, FetchedAt = PullListService.SeriesTypesIntroducedUtc.AddHours(-1) });
        Context.ReleaseSeries.Add(new ReleaseSeriesInfo { SeriesId = 11, Name = "Saga", Publisher = "Image", ComicVineId = 99, Status = "Ongoing", FetchedAt = DateTime.UtcNow });
        Context.SaveChanges();
        var source = new FlakySource
        {
            Entries = new List<PullListEntry> { new(1, 10, "Spawn", "351", Today, null, null), new(2, 11, "Saga", "72", Today, null, null) },
            Info = new PullListSeriesInfo(10, "Spawn", "Image", 1992, 4321, null, "Ongoing Series", "Ongoing"),
        };

        await PullListService.RefreshAsync(Context, source, Today, CancellationToken.None);

        Assert.Equal(1, source.Lookups);
        Assert.Equal("Ongoing Series", Context.ReleaseSeries.Single(s => s.SeriesId == 10).SeriesType);
    }

    private sealed class FlakySource : IPullListSource
    {
        public ComicProvider Kind => ComicProvider.Metron;
        public List<PullListEntry> Entries { get; init; } = new();
        public PullListSeriesInfo? Info { get; init; }
        public int Lookups { get; private set; }

        public Task<IReadOnlyList<PullListEntry>> GetReleasesAsync(DateTime from, DateTime to, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PullListEntry>>(Entries);

        public Task<PullListSeriesInfo?> GetSeriesInfoAsync(int seriesId, CancellationToken cancellationToken)
        {
            Lookups++;
            return Info is null ? throw new ComicVineException("Metron returned HTTP 503.") : Task.FromResult<PullListSeriesInfo?>(Info);
        }
    }

    private sealed class PriceSource : Dictionary<int, PullListIssuePrice>, IPullListSource
    {
        public ComicProvider Kind => ComicProvider.Metron;
        public List<int> Asked { get; } = new();
        public int? RateLimitAfter { get; set; }

        public Task<IReadOnlyList<PullListEntry>> GetReleasesAsync(DateTime from, DateTime to, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PullListEntry>>(Array.Empty<PullListEntry>());

        public Task<PullListSeriesInfo?> GetSeriesInfoAsync(int seriesId, CancellationToken cancellationToken) => Task.FromResult<PullListSeriesInfo?>(null);

        public Task<PullListIssuePrice?> GetIssuePriceAsync(int issueId, CancellationToken cancellationToken)
        {
            Asked.Add(issueId);
            if (RateLimitAfter is int limit && Asked.Count > limit)
            {
                throw new ComicVineException("Metron is rate limiting requests.", 107);
            }

            return Task.FromResult(TryGetValue(issueId, out var price) ? price : null);
        }
    }
}
