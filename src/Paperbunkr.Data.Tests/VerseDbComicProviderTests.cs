using System.Net;
using System.Text;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tests;

public sealed class VerseDbComicProviderTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, (HttpStatusCode, string)> respond) : HttpMessageHandler
    {
        public List<string> Requests { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!.PathAndQuery);
            var (status, body) = respond(request);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    private static VerseDbComicProvider Provider(StubHandler handler) =>
        new(new VerseDbClient(new HttpClient(handler), Guid.NewGuid().ToString("N")));

    [Fact]
    public async Task SearchVolumes_MapsSeriesFields()
    {
        var handler = new StubHandler(_ => (HttpStatusCode.OK, """
            {"data":[{"id":21,"display_name":"Saga (2012)","name":"Saga","start_year":2012,"end_year":null,"publisher_name":"Image","cached_issues_count":66,
            "images":{"cover_md":"https://img/saga.jpg"},"status":"Ongoing"}]}
            """));

        var volumes = await Provider(handler).SearchVolumesAsync("saga", CancellationToken.None);

        var volume = Assert.Single(volumes);
        Assert.Equal(21, volume.Id);
        Assert.Equal("Saga (2012)", volume.Name);
        Assert.Equal("Image", volume.Publisher);
        Assert.Equal(2012, volume.StartYear);
        Assert.Equal(66, volume.CountOfIssues);
        Assert.Equal("Ongoing", volume.Status);
    }

    [Fact]
    public async Task GetVolumeIssues_ReadsNumbersAndReleaseDates()
    {
        var handler = new StubHandler(_ => (HttpStatusCode.OK, """
            {"data":[
              {"id":900,"issue_number":"1","name":"Chapter One","release_date":"2012-03-14","cover_date":"2012-05-01","images":{"cover_md":"https://img/1.jpg"}},
              {"id":901,"issue_number":"2","name":null,"release_date":"2026-12-30","cover_date":null,"cover_url":"https://img/2.jpg"},
              {"id":902,"issue_number":null,"name":"Bad"}
            ]}
            """));

        var issues = await Provider(handler).GetVolumeIssuesAsync(21, CancellationToken.None);

        Assert.Equal(2, issues.Count);
        Assert.Equal(new DateTime(2012, 3, 14), issues[0].StoreDate);
        Assert.Equal("Chapter One", issues[0].Name);
        Assert.Equal(new DateTime(2026, 12, 30), issues[1].StoreDate);
        Assert.Equal("https://img/2.jpg", issues[1].ImageUrl);
        Assert.Equal(21, issues[1].VolumeId);
    }

    [Fact]
    public async Task ApiFailure_BecomesAComicVineException()
    {
        var handler = new StubHandler(_ => (HttpStatusCode.TooManyRequests, "{}"));

        await Assert.ThrowsAsync<ComicVineException>(() => Provider(handler).GetVolumeIssuesAsync(21, CancellationToken.None));
    }

    [Fact]
    public void Kind_IsVerseDb() => Assert.Equal(ComicProvider.VerseDB, Provider(new StubHandler(_ => (HttpStatusCode.OK, "{}"))).Kind);
}
