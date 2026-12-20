using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tests;

public sealed class VerseDbClientResponseCachingTests
{
    [Fact]
    public async Task SearchEntities_UsesKindResourceAndCapsPageSize()
    {
        string? pathAndQuery = null;
        var client = Client(request =>
        {
            pathAndQuery = request.RequestUri!.PathAndQuery;
            return Json("{\"data\":[]}");
        });

        await client.SearchEntitiesAsync(ComicMetadataEntityKind.Creator, "Alan Moore", page: 3, limit: 100);

        Assert.Equal("/api/v1/creators?q=Alan%20Moore&page=3&limit=50", pathAndQuery);
    }

    [Fact]
    public async Task SearchEntities_DoesNotRequestAnUnfilteredCatalog()
    {
        bool requested = false;
        var client = Client(_ =>
        {
            requested = true;
            return Json("{\"data\":[]}");
        });

        await client.SearchEntitiesAsync(ComicMetadataEntityKind.Character, "  ");

        Assert.False(requested);
    }

    [Fact]
    public async Task RelatedResponse_UsesApprovedEndpointAndCapsPageSize()
    {
        string? pathAndQuery = null;
        var client = Client(request =>
        {
            pathAndQuery = request.RequestUri!.PathAndQuery;
            return Json("{\"data\":[],\"meta\":{\"current_page\":2,\"last_page\":4,\"total\":178}}");
        });

        VerseDbResponse response = await client.GetRelatedResponseAsync(
            ComicMetadataEntityKind.Publisher, "77", EntityRelationKind.Series, page: 2, limit: 100);

        Assert.Equal("/api/v1/series?publisher_id=77&page=2&limit=50", pathAndQuery);
        Assert.Equal((int)HttpStatusCode.OK, response.CacheMetadata.StatusCode);
    }

    [Fact]
    public async Task ResponseMetadata_PreservesStatusAndCacheDirectives()
    {
        var client = Client(_ =>
        {
            var response = Json("{\"data\":{\"id\":7}}", HttpStatusCode.Accepted);
            response.Headers.TryAddWithoutValidation("Cache-Control", "public, max-age=120, must-revalidate");
            response.Headers.TryAddWithoutValidation("ETag", "\"profile-v7\"");
            response.Headers.Date = DateTimeOffset.UtcNow;
            response.Content.Headers.Expires = DateTimeOffset.UtcNow.AddMinutes(2);
            response.Headers.TryAddWithoutValidation("Age", "4");
            return response;
        });

        VerseDbResponse response = await client.GetResponseAsync("publishers/7");

        Assert.Equal((int)HttpStatusCode.Accepted, response.CacheMetadata.StatusCode);
        Assert.Equal("\"profile-v7\"", response.CacheMetadata.ETag);
        Assert.Contains("max-age=120", response.CacheMetadata.CacheControl);
        Assert.Equal(TimeSpan.FromSeconds(4), response.CacheMetadata.Age);
        Assert.Equal(TimeSpan.FromSeconds(120), response.CacheMetadata.MaxAge);
        Assert.True(response.CacheMetadata.MustRevalidate);
        Assert.False(response.CacheMetadata.NoStore);
        Assert.False(response.CacheMetadata.NoCache);
        Assert.NotNull(response.CacheMetadata.FreshUntil);
    }

    [Fact]
    public async Task NoStoreResponse_IsReturnedForCurrentCallButNeverRetained()
    {
        int call = 0;
        var conditionalHeaders = new List<string?>();
        var client = Client(request =>
        {
            call++;
            conditionalHeaders.Add(request.Headers.IfNoneMatch.ToString());
            return call switch
            {
                1 => Json("{\"data\":{\"name\":\"old\"}}", cacheControl: "max-age=0", etag: "\"old\""),
                2 => Json("{\"data\":{\"name\":\"transient\"}}", cacheControl: "no-store, max-age=600", etag: "\"transient\""),
                _ => Json("{\"data\":{\"name\":\"fresh\"}}", cacheControl: "max-age=600", etag: "\"fresh\""),
            };
        });

        VerseDbResponse first = await client.GetResponseAsync("characters/91");
        VerseDbResponse transient = await client.GetResponseAsync("characters/91");
        VerseDbResponse fresh = await client.GetResponseAsync("characters/91");

        Assert.Equal("old", first.Body?["data"]?["name"]?.GetValue<string>());
        Assert.Equal("transient", transient.Body?["data"]?["name"]?.GetValue<string>());
        Assert.True(transient.CacheMetadata.NoStore);
        Assert.Equal("fresh", fresh.Body?["data"]?["name"]?.GetValue<string>());
        Assert.Equal(3, call);
        Assert.Contains("\"old\"", conditionalHeaders[1]);
        Assert.Equal(string.Empty, conditionalHeaders[2]);
    }

    [Fact]
    public async Task NoCacheResponse_RevalidatesInsteadOfServingFreshBody()
    {
        int call = 0;
        var conditionalHeaders = new List<string?>();
        var client = Client(request =>
        {
            call++;
            conditionalHeaders.Add(request.Headers.IfNoneMatch.ToString());
            if (call == 1) return Json("{\"data\":{\"name\":\"cached\"}}", cacheControl: "no-cache", etag: "\"revalidate\"");
            if (call == 2) return NotModified("no-cache", "\"revalidate\"");
            return Json("{\"data\":{\"name\":\"updated\"}}", cacheControl: "no-cache", etag: "\"revalidate\"");
        });

        VerseDbResponse first = await client.GetResponseAsync("teams/12");
        VerseDbResponse second = await client.GetResponseAsync("teams/12");
        VerseDbResponse third = await client.GetResponseAsync("teams/12");

        Assert.Equal("cached", first.Body?["data"]?["name"]?.GetValue<string>());
        Assert.Equal(HttpStatusCode.NotModified, (HttpStatusCode)second.CacheMetadata.StatusCode);
        Assert.Equal("cached", second.Body?["data"]?["name"]?.GetValue<string>());
        Assert.Equal("updated", third.Body?["data"]?["name"]?.GetValue<string>());
        Assert.Equal(3, call);
        Assert.Contains("\"revalidate\"", conditionalHeaders[1]);
        Assert.Contains("\"revalidate\"", conditionalHeaders[2]);
    }

    private static VerseDbClient Client(Func<HttpRequestMessage, HttpResponseMessage> respond) =>
        new(new HttpClient(new DelegateHandler(respond)), "test-" + Guid.NewGuid().ToString("N"));

    private static HttpResponseMessage Json(
        string body,
        HttpStatusCode status = HttpStatusCode.OK,
        string? cacheControl = null,
        string? etag = null)
    {
        var response = new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        if (cacheControl is not null) response.Headers.TryAddWithoutValidation("Cache-Control", cacheControl);
        if (etag is not null) response.Headers.TryAddWithoutValidation("ETag", etag);
        return response;
    }

    private static HttpResponseMessage NotModified(string cacheControl, string etag)
    {
        var response = new HttpResponseMessage(HttpStatusCode.NotModified);
        response.Headers.TryAddWithoutValidation("Cache-Control", cacheControl);
        response.Headers.TryAddWithoutValidation("ETag", etag);
        return response;
    }

    private sealed class DelegateHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
