using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Scraper;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views.Preferences;
using Paperbunkr.Data;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.ComicVine.Scraping;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class ScraperTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_scraper_{Guid.NewGuid():N}.db");
    private readonly List<ActivityRun> _runs = new();
    private readonly List<int> _writeBacks = new();

    public ScraperTests()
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
        new(new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options);

    private OrganizeScrapeSettingsViewModel CreateSettingsVm() => new(NewContext, () => { });

    [Fact]
    public void Settings_LoadWithCeDefaults_AndSaveRoundTripsEveryField()
    {
        var vm = CreateSettingsVm();
        vm.Load();
        Assert.True(vm.ConfirmIssueMatch);
        Assert.False(vm.AutoChooseTopMatch);
        Assert.Equal("100", vm.MaxSearchResults);
        Assert.All(vm.FieldToggles, t => Assert.True(t.IsEnabled));

        vm.AutoChooseTopMatch = true;
        vm.IgnoreBlankValues = true;
        vm.IgnoreBeforeYear = "1990";
        vm.IgnoredPublishers = "Panini\nAbril";
        vm.IgnoredSearchTerms = "annual";
        vm.ImprintOverrides = "Vertigo --> DC Comics";
        vm.FieldToggles.Single(t => t.Field == ScrapeField.Summary).IsEnabled = false;
        vm.SaveCommand.Execute(null);

        Assert.True(vm.HasInfoStatus);
        var reloaded = CreateSettingsVm();
        reloaded.Load();
        Assert.True(reloaded.AutoChooseTopMatch);
        Assert.Equal("1990", reloaded.IgnoreBeforeYear);
        Assert.Contains("Panini", reloaded.IgnoredPublishers);
        Assert.Contains("Vertigo --> DC Comics", reloaded.ImprintOverrides);
        Assert.False(reloaded.FieldToggles.Single(t => t.Field == ScrapeField.Summary).IsEnabled);
        Assert.True(reloaded.FieldToggles.Single(t => t.Field == ScrapeField.Title).IsEnabled);
    }

    [Fact]
    public void Phase3Settings_LoadWithCeDefaults_AndSaveRoundTrips()
    {
        var vm = CreateSettingsVm();
        vm.Load();
        Assert.True(vm.ConvertImprints);
        Assert.True(vm.ForceSeriesArt);
        Assert.True(vm.ShowCovers);
        Assert.Equal("1000", vm.ScrapeDelayMs);
        Assert.Equal(string.Empty, vm.PublisherAliases);

        vm.ConvertImprints = false;
        vm.ForceSeriesArt = false;
        vm.ShowCovers = false;
        vm.ScrapeDelayMs = "5000";
        vm.PublisherAliases = "Marvel UK --> Marvel";
        vm.SaveCommand.Execute(null);

        Assert.True(vm.HasInfoStatus);
        var reloaded = CreateSettingsVm();
        reloaded.Load();
        Assert.False(reloaded.ConvertImprints);
        Assert.False(reloaded.ForceSeriesArt);
        Assert.False(reloaded.ShowCovers);
        Assert.Equal("5000", reloaded.ScrapeDelayMs);
        Assert.Contains("Marvel UK --> Marvel", reloaded.PublisherAliases);
    }

    [Fact]
    public void ABadPublisherAliasLine_IsRefusedWithTheExpectedShape()
    {
        var vm = CreateSettingsVm();
        vm.Load();
        vm.PublisherAliases = "Marvel UK";

        vm.SaveCommand.Execute(null);

        Assert.True(vm.HasErrorStatus);
        Assert.Contains("-->", vm.StatusMessage);
    }

    [Theory]
    [InlineData("MaxSearchResults", "abc")]
    [InlineData("MaxSearchResults", "0")]
    [InlineData("IgnoreBeforeYear", "-5")]
    [InlineData("NeverIgnoreThreshold", "99999999")]
    public void ABadNumber_IsRefused_AndNothingIsWritten(string property, string value)
    {
        var vm = CreateSettingsVm();
        vm.Load();
        typeof(OrganizeScrapeSettingsViewModel).GetProperty(property)!.SetValue(vm, value);

        vm.SaveCommand.Execute(null);

        Assert.True(vm.HasErrorStatus);
        using var context = NewContext();
        Assert.Empty(context.ScrapeSettingsRows);
    }

    [Fact]
    public void ABadImprintLine_IsRefusedWithTheExpectedShape()
    {
        var vm = CreateSettingsVm();
        vm.Load();
        vm.ImprintOverrides = "Vertigo";

        vm.SaveCommand.Execute(null);

        Assert.True(vm.HasErrorStatus);
        Assert.Contains("-->", vm.StatusMessage);
    }

    private sealed class FakeComicVine : IScrapeComicVine
    {
        public int SearchCalls;
        public string? ImageUrl;
        public bool ThrowOnSearch;

        public Task<IReadOnlyList<ComicVineVolumeSearchResult>> SearchVolumesAsync(string query, int page = 1, CancellationToken cancellationToken = default)
        {
            SearchCalls++;
            if (ThrowOnSearch)
            {
                throw new ComicVineException("simulated failure", apiStatusCode: 100);
            }

            IReadOnlyList<ComicVineVolumeSearchResult> found = page == 1
                ? new[] { new ComicVineVolumeSearchResult(1, "Batman", "1990", "DC Comics", 50, ImageUrl) }
                : Array.Empty<ComicVineVolumeSearchResult>();
            return Task.FromResult(found);
        }

        public Task<ComicVineVolumeDetails?> GetVolumeDetailsAsync(int volumeId, CancellationToken cancellationToken = default) => Task.FromResult<ComicVineVolumeDetails?>(null);

        public Task<IReadOnlyList<ComicVineIssueSummary>> SearchIssuesAsync(int volumeId, int page = 1, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ComicVineIssueSummary>>(Array.Empty<ComicVineIssueSummary>());

        public Task<ComicVineIssueDetails?> GetIssueDetailsAsync(int issueId, CancellationToken cancellationToken = default) => Task.FromResult<ComicVineIssueDetails?>(null);
    }

    private ScrapeCoordinator Coordinator(FakeComicVine? comicVine, Func<int, string?>? getCoverPath = null) => new(
        new NativePluginModalHostViewModel(),
        NewContext,
        new ActivityService(dispatch: a => a(), recordRun: _runs.Add),
        _writeBacks.Add,
        (_, _) => comicVine is null ? null : (IScrapeComicVine)comicVine,
        getCoverPath);

    private int SeedIssue()
    {
        using var context = NewContext();
        var issue = new Issue { Series = new Series { Name = "Batman" }, Number = "3", FilePath = "C:/x/batman3.cbz" };
        context.Issues.Add(issue);
        context.SaveChanges();
        return issue.Id;
    }

    [Fact]
    public async Task WithoutAComicVineKey_TheScrapeSaysWhereToAddOne_AndDoesNothing()
    {
        var id = SeedIssue();
        using (var context = NewContext())
        {
            new ScrapeSettings { DefaultProvider = ComicProvider.ComicVine }.Save(context);
        }

        var message = await Coordinator(null).ScrapeIssuesAsync(new[] { id });

        Assert.Equal(ScrapeCoordinator.NoKeyMessage, message);
        Assert.Empty(_runs);
        Assert.Empty(_writeBacks);
    }

    [Fact]
    public async Task AnUnattendedScrape_NeverAsks_AndIsOneActivityJobEvenWhenTheCoverGateDeclines()
    {
        var id = SeedIssue();
        using (var context = NewContext())
        {
            new ScrapeSettings { AutoChooseTopMatch = true, DefaultProvider = ComicProvider.ComicVine }.Save(context);
        }

        var message = await Coordinator(new FakeComicVine()).ScrapeIssuesAsync(new[] { id }, isInteractive: false);

        Assert.Contains("Applied a ComicVine match to 0 of 1", message);
        Assert.Contains("1 no match found", message);
        Assert.DoesNotContain("failed", message);
        using var check = NewContext();
        Assert.Null(check.Issues.Single(i => i.Id == id).Publisher);
        Assert.Equal(new[] { id }, _writeBacks);
        var run = Assert.Single(_runs);
        Assert.Equal(ActivityJobKind.Scrape, run.Kind);
        Assert.Equal(ActivityRunStatus.Succeeded, run.Status);
        Assert.Equal(0, run.ItemsProcessed);
        Assert.Equal(0, run.ItemsFailed);
    }

    [Fact]
    public async Task AnUnattendedScrape_SummarizesARealSearchFailure_SeparatelyFromNoMatchFound()
    {
        var id = SeedIssue();
        using (var context = NewContext())
        {
            new ScrapeSettings { AutoChooseTopMatch = true, DefaultProvider = ComicProvider.ComicVine }.Save(context);
        }

        var message = await Coordinator(new FakeComicVine { ThrowOnSearch = true }).ScrapeIssuesAsync(new[] { id }, isInteractive: false);

        Assert.Contains("Applied a ComicVine match to 0 of 1", message);
        Assert.Contains("1 failed", message);
        Assert.DoesNotContain("no match found", message);
        var run = Assert.Single(_runs);
        Assert.Equal(ActivityRunStatus.Succeeded, run.Status);
        Assert.Equal(0, run.ItemsProcessed);
        Assert.Equal(1, run.ItemsFailed);
    }

    private static byte[] TopLightBottomDarkCover(int size = 64)
    {
        using var image = new Image<Rgba32>(size, size);
        var light = new Rgba32(240, 240, 240);
        var dark = new Rgba32(15, 15, 15);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                image[x, y] = y < size / 2 ? light : dark;
            }
        }

        using var stream = new MemoryStream();
        image.SaveAsPng(stream);
        return stream.ToArray();
    }

    private sealed class FakeImageHandler : HttpMessageHandler
    {
        private readonly byte[] _bytes;

        public FakeImageHandler(byte[] bytes) => _bytes = bytes;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent(_bytes) });
    }

    [Fact]
    public async Task AnUnattendedScrape_AppliesWhenAutoChooseIsOn_AndTheCoverGateConfirmsTheMatch()
    {
        var id = SeedIssue();
        using (var context = NewContext())
        {
            new ScrapeSettings { AutoChooseTopMatch = true, DefaultProvider = ComicProvider.ComicVine }.Save(context);
        }

        byte[] coverBytes = TopLightBottomDarkCover();
        string localCoverPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_scraper_cover_{Guid.NewGuid():N}.png");
        File.WriteAllBytes(localCoverPath, coverBytes);
        HttpClient originalCoverHttp = ScrapeOrchestrator.CoverHttp;
        ScrapeOrchestrator.CoverHttp = new HttpClient(new FakeImageHandler(coverBytes));

        string message;
        try
        {
            message = await Coordinator(new FakeComicVine { ImageUrl = "http://fake.test/cover.png" }, getCoverPath: _ => localCoverPath)
                .ScrapeIssuesAsync(new[] { id }, isInteractive: false);
        }
        finally
        {
            ScrapeOrchestrator.CoverHttp = originalCoverHttp;
            try { File.Delete(localCoverPath); } catch (IOException) { }
        }

        Assert.Contains("Applied a ComicVine match to 1 of 1", message);
        using var check = NewContext();
        Assert.Equal("DC Comics", check.Issues.Single(i => i.Id == id).Publisher);
        Assert.Equal(new[] { id }, _writeBacks);
        var run = Assert.Single(_runs);
        Assert.Equal(ActivityJobKind.Scrape, run.Kind);
        Assert.Equal(ActivityRunStatus.Succeeded, run.Status);
    }

    [Fact]
    public async Task AnUnattendedScrape_WithAutoChooseOff_SkipsInsteadOfOpeningADialog()
    {
        var id = SeedIssue();

        var message = await Coordinator(new FakeComicVine()).ScrapeIssuesAsync(new[] { id }, isInteractive: false);

        Assert.Contains("0 of 1", message);
        using var check = NewContext();
        Assert.Null(check.Issues.Single(i => i.Id == id).Publisher);
    }

    [Fact]
    public async Task ScrapeUnscraped_OnlyTouchesComicsWithNeitherAVolumeNorARecordedSource()
    {
        var unscraped = SeedIssue();
        int scraped;
        using (var context = NewContext())
        {
            var issue = new Issue { Series = new Series { Name = "Done" }, Number = "1", FilePath = "C:/x/done.cbz", Volume = "12345" };
            context.Issues.Add(new Issue { Series = new Series { Name = "Yearless" }, Number = "1", FilePath = "C:/x/yearless.cbz", MetadataSource = ComicProvider.Metron });
            context.Issues.Add(issue);
            context.SaveChanges();
            scraped = issue.Id;
            new ScrapeSettings { AutoChooseTopMatch = true, DefaultProvider = ComicProvider.ComicVine }.Save(context);
        }

        var comicVine = new FakeComicVine();
        await Coordinator(comicVine).ScrapeUnscrapedAsync(CancellationToken.None);

        Assert.Equal(1, comicVine.SearchCalls);
        Assert.Equal(new[] { unscraped }, _writeBacks);
        Assert.NotEqual(scraped, unscraped);
    }

    [Fact]
    public async Task TheSeriesPanel_InvokesOnScraped_OnceTheBatchFinishes()
    {
        TestAppBuilder.EnsureInitialized();
        int seriesId;
        using (var context = NewContext())
        {
            var series = new Series { Name = "Batman" };
            context.Series.Add(series);
            context.SaveChanges();
            seriesId = series.Id;
        }

        int reloadCount = 0;
        var coordinator = Coordinator(new FakeComicVine());
        Series seriesEntity;
        using (var context = NewContext())
        {
            seriesEntity = context.Series.Single(s => s.Id == seriesId);
        }

        var control = coordinator.CreateSeriesPanel(seriesEntity, () => reloadCount++);
        var vm = Assert.IsType<SeriesScraperPanelViewModel>(control!.DataContext);
        Assert.Equal(0, reloadCount);

        await vm.ScrapeCommand.ExecuteAsync(null);

        Assert.Equal(1, reloadCount);
        Assert.Equal("No issues in this series to scrape.", vm.StatusMessage);
    }

    [Fact]
    public void TheSeriesPanel_IsOfferedForComics_ButNotForTheMangaFamily()
    {
        TestAppBuilder.EnsureInitialized();
        var coordinator = Coordinator(new FakeComicVine());

        Assert.NotNull(coordinator.CreateSeriesPanel(new Series { Name = "Batman", ContentType = ContentType.Comic }));
        Assert.NotNull(coordinator.CreateSeriesPanel(new Series { Name = "Unclassified", ContentType = ContentType.Unknown }));
        Assert.Null(coordinator.CreateSeriesPanel(new Series { Name = "One Piece", ContentType = ContentType.Manga }));
    }

    [Fact]
    public void TheNewViews_Construct()
    {
        TestAppBuilder.EnsureInitialized();
        var vm = CreateSettingsVm();
        vm.Load();

        Assert.NotNull(new OrganizeScrapeSection { DataContext = vm }.Content);
        Assert.NotNull(new AcquisitionSection { DataContext = new AcquisitionSettingsViewModel(NewContext, () => { }) }.Content);
        Assert.NotNull(new ScrapeBatchHeaderView { DataContext = new ScrapeBatchHeaderViewModel(3, () => { }) }.Content);
        Assert.NotNull(new ComicVineIssueReviewDialogView
        {
            DataContext = new ComicVineIssueReviewDialogViewModel("Batman #3", new[] { new ComicVineIssueSummary(1, "3", "The Beginning", null) }, null, readOnlyPeek: false, _ => { }),
        }.Content);
        Assert.NotNull(new ComicVineMatchReviewDialogView
        {
            DataContext = new ComicVineMatchReviewDialogViewModel(
                "Batman #3", "Batman", new[] { (new ComicVineVolumeSearchResult(1, "Batman", "1990", "DC Comics", 50, null), 42.0) },
                (_, _) => Task.FromResult<IReadOnlyList<(ComicVineVolumeSearchResult, double)>>(Array.Empty<(ComicVineVolumeSearchResult, double)>()), _ => { }, loadIssues: _ => Task.FromResult<IReadOnlyList<ComicVineIssueSummary>>(Array.Empty<ComicVineIssueSummary>())),
        }.Content);
        Assert.NotNull(new ScrapeBatchSummaryDialogView
        {
            DataContext = new ScrapeBatchSummaryDialogViewModel(
                new ScrapeBatchResult(new[] { new ScrapeBookOutcome(1, "Batman #3", ScrapeOutcomeKind.Applied, "Matched \"Batman\"") }), () => { }),
        }.Content);
    }

    [Fact]
    public void AReScrapeStartsOnTheSourceMostOfTheComicsCameFrom_ElseTheDefault()
    {
        static Issue Book(ComicProvider? source) => new() { MetadataSource = source };

        Assert.Equal(ComicProvider.Metron, ScrapeCoordinator.StartingProvider(new[] { Book(ComicProvider.Metron), Book(ComicProvider.Metron), Book(ComicProvider.ComicVine) }, ComicProvider.ComicVine));
        Assert.Equal(ComicProvider.ComicVine, ScrapeCoordinator.StartingProvider(new[] { Book(null), Book(null) }, ComicProvider.ComicVine));
        Assert.Equal(ComicProvider.Metron, ScrapeCoordinator.StartingProvider(new[] { Book(null) }, ComicProvider.Metron));
        Assert.Equal(ComicProvider.ComicVine, ScrapeCoordinator.StartingProvider(new[] { Book(ComicProvider.Metron), Book(ComicProvider.ComicVine) }, ComicProvider.ComicVine));
        Assert.Equal(ComicProvider.Metron, ScrapeCoordinator.StartingProvider(new[] { Book(ComicProvider.Metron), Book(null), Book(null) }, ComicProvider.ComicVine));
    }

    [Fact]
    public async Task Metron_is_the_default_source_and_ComicVine_gets_what_it_found_nothing_for()
    {
        var id = SeedIssue();
        using (var context = NewContext())
        {
            new ScrapeSettings { AutoChooseTopMatch = true }.Save(context);
        }

        var asked = new List<ComicProvider>();
        var comicVine = new FakeComicVine();
        var coordinator = new ScrapeCoordinator(
            new NativePluginModalHostViewModel(), NewContext, new ActivityService(dispatch: a => a(), recordRun: _runs.Add), _writeBacks.Add,
            (provider, _) => { asked.Add(provider); return comicVine; });

        await coordinator.ScrapeIssuesAsync(new[] { id }, isInteractive: false);

        Assert.Equal(ComicProvider.Metron, asked[0]);
        Assert.Contains(ComicProvider.ComicVine, asked);
        Assert.Equal(2, comicVine.SearchCalls);
    }

    [Fact]
    public async Task The_ComicVine_fallback_can_be_switched_off()
    {
        var id = SeedIssue();
        using (var context = NewContext())
        {
            new ScrapeSettings { AutoChooseTopMatch = true, FallBackToComicVine = false }.Save(context);
        }

        var comicVine = new FakeComicVine();
        await Coordinator(comicVine).ScrapeIssuesAsync(new[] { id }, isInteractive: false);

        Assert.Equal(1, comicVine.SearchCalls);
    }
}
