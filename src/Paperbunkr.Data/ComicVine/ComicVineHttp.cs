using System.Net.Http;

namespace Paperbunkr.Data.ComicVine;

public static class ComicVineHttp
{
    public static ComicVineRateLimitHandler Handler { get; } = new(new HttpClientHandler(), new ComicVineRateLimitHandler.Options { ForegroundQuietPeriod = TimeSpan.FromSeconds(15) });

    public static HttpClient Client { get; } = CreateClient();

    public static HttpRequestMessage Get(string url, ComicVineRequestPriority priority = ComicVineRequestPriority.High)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Options.Set(ComicVineRateLimitHandler.PriorityKey, priority);
        return request;
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient(Handler, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Paperbunkr/0.1 (comic library manager)");
        return client;
    }
}
