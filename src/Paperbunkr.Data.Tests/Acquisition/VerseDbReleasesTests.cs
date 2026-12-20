using System.Net;
using System.Text;
using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tests.Acquisition;

public class VerseDbReleasesTests : AcquisitionTestBase
{
    private static readonly DateTime Today = new(2026, 12, 14);

    private sealed class Pages(params string[] bodies) : HttpMessageHandler
    {
        public List<string> Requests { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!.PathAndQuery);
            string body = bodies[Math.Min(Requests.Count - 1, bodies.Length - 1)];
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    private sealed class Source(ComicProvider kind, params PullListEntry[] entries) : IPullListSource
    {
        public bool Fail { get; init; }

        public ComicProvider Kind => kind;

        public Task<IReadOnlyList<PullListEntry>> GetReleasesAsync(DateTime from, DateTime to, CancellationToken cancellationToken) =>
            Fail ? throw new ComicVineException("down") : Task.FromResult<IReadOnlyList<PullListEntry>>(entries);

        public Task<PullListSeriesInfo?> GetSeriesInfoAsync(int seriesId, CancellationToken cancellationToken) => Task.FromResult<PullListSeriesInfo?>(null);
    }

    private static PullListEntry Entry(int id, int seriesId, string name, string number = "1") =>
        new(id, seriesId, name, number, Today.AddDays(2), null, null, null, new PullListSeriesInfo(seriesId, name, "Pub", 2026, null, null, "Ongoing"));

    [Fact]
    public async Task ReleaseSource_ReadsEveryPage_AndTheEmbeddedSeries()
    {
        string date = Today.AddDays(2).ToString("yyyy-MM-dd");
        string Page(int id, string next) =>
            $"{{\"data\":[{{\"id\":{id},\"series_id\":7,\"issue_number\":\"3\",\"release_date\":\"{date}\",\"series\":{{\"id\":7,\"name\":\"Saga\",\"start_year\":2012,\"publisher_name\":\"Image\",\"publication_type\":\"limited_series\"}}}}],\"links\":{{\"next\":{next}}}}}";
        var handler = new Pages(Page(9901, "\"x\""), Page(9902, "null"));
        var source = new VerseDbReleaseSource(new VerseDbClient(new HttpClient(handler), "release-test-token-" + Guid.NewGuid()));

        var entries = await source.GetReleasesAsync(Today, Today.AddDays(7), CancellationToken.None);

        Assert.Equal(new[] { 9901, 9902 }, entries.Select(e => e.IssueId));
        Assert.Equal("Image", entries[0].Series!.Publisher);
        Assert.Equal("Limited Series", entries[0].Series!.SeriesType);
        Assert.Contains("release_date_from=2026-12-14", handler.Requests[0]);
        Assert.Contains("page=2", handler.Requests[1]);
    }

    [Fact]
    public async Task RunWeekly_KeepsBothProviders_AndMergesTheSameIssue()
    {
        var metron = new Source(ComicProvider.Metron, Entry(1, 10, "Saga"));
        var verse = new Source(ComicProvider.VerseDB, Entry(500, 90, "Saga"), Entry(501, 91, "Manga Only"));

        await PullListService.RunWeeklyAsync(Context, metron, Today, CancellationToken.None, verse);
        await PullListService.RunWeeklyAsync(Context, metron, Today, CancellationToken.None, verse);

        Assert.Equal(3, Context.PullListReleases.Count());
        Assert.Equal(ComicProvider.Metron, PullListService.ListProvider(Context));
        var merged = ReleaseMerge.Collapse(Context.PullListReleases.ToList());
        Assert.Equal(2, merged.Count);
        var both = Assert.Single(merged, m => m.Twin is not null);
        Assert.Equal("Metron + VerseDB", ReleaseMerge.Badge(both, true));
        Assert.Equal("VerseDB", ReleaseMerge.Badge(Assert.Single(merged, m => m.Twin is null), true));
    }

    [Fact]
    public async Task RunWeekly_KeepsVerseDbRows_WhenVerseDbFails_AndDropsThemWhenDisconnected()
    {
        var metron = new Source(ComicProvider.Metron, Entry(1, 10, "Saga"));
        await PullListService.RunWeeklyAsync(Context, metron, Today, CancellationToken.None, new Source(ComicProvider.VerseDB, Entry(501, 91, "Manga Only")));

        var failed = await PullListService.RunWeeklyAsync(Context, metron, Today, CancellationToken.None, new Source(ComicProvider.VerseDB) { Fail = true });

        Assert.Equal("down", failed.SecondaryError);
        Assert.Equal(2, Context.PullListReleases.Count());

        await PullListService.RunWeeklyAsync(Context, metron, Today, CancellationToken.None);

        Assert.Equal(ComicProvider.Metron, Assert.Single(Context.PullListReleases.ToList()).Provider);
    }

    [Fact]
    public async Task FollowedSeries_OnBothProviders_IsWantedOnce()
    {
        WantedService.TrackVolume(Context, new ComicVineVolume(10, "Saga", "Image", 2026, 0, null), null, true, ComicProvider.Metron);
        WantedService.TrackVolume(Context, new ComicVineVolume(90, "Saga", "Image", 2026, 0, null), null, true, ComicProvider.VerseDB);

        var result = await PullListService.RunWeeklyAsync(Context, new Source(ComicProvider.Metron, Entry(1, 10, "Saga")), Today, CancellationToken.None,
            new Source(ComicProvider.VerseDB, Entry(500, 90, "Saga")));

        Assert.Equal(ComicProvider.Metron, Assert.Single(result.NewWants).Provider);
        Assert.Single(Context.WantedIssues.ToList());
    }
}
