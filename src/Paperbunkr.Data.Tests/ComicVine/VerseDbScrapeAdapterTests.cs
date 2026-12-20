using System.Net;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.ComicVine.Scraping;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tests.ComicVine;

public class VerseDbScrapeAdapterTests
{
    private sealed class JsonHandler(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
    }

    private static VerseDbScrapeAdapter CreateAdapter(string universeProperty)
    {
        var httpClient = new HttpClient(new JsonHandler(
            "{\"data\":{\"id\":42,\"series_id\":7" + universeProperty + "}}"), disposeHandler: true)
        {
            BaseAddress = new Uri(VerseDbClient.ApiBase),
        };
        return new VerseDbScrapeAdapter(new VerseDbClient(httpClient, $"test-token-{Guid.NewGuid():N}"));
    }

    [Fact]
    public async Task GetIssueDetails_MapsAllUniverseIdsAndNames()
    {
        var adapter = CreateAdapter(",\"universes\":[{\"id\":11,\"name\":\"Earth-616\"},{\"id\":12,\"name\":\"Ultimate Universe\"}]");

        ComicVineIssueDetails details = (await adapter.GetIssueDetailsAsync(42))!;

        Assert.Collection(details.Universes,
            universe => { Assert.Equal(11, universe.ExternalId); Assert.Equal("Earth-616", universe.Name); },
            universe => { Assert.Equal(12, universe.ExternalId); Assert.Equal("Ultimate Universe", universe.Name); });
    }

    [Theory]
    [InlineData("")]
    [InlineData(",\"universes\":null")]
    [InlineData(",\"universes\":[]")]
    public async Task GetIssueDetails_MissingOrNullUniversesProducesEmptyList(string universeProperty)
    {
        var adapter = CreateAdapter(universeProperty);

        ComicVineIssueDetails details = (await adapter.GetIssueDetailsAsync(42))!;

        Assert.Empty(details.Universes);
    }
}
