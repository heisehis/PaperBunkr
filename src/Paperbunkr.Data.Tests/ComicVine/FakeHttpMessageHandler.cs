using System.Net;

namespace Paperbunkr.Data.Tests.ComicVine;

internal sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly Queue<string> _responses;

    public List<string> RequestedUrls { get; } = new();

    public FakeHttpMessageHandler(params string[] jsonResponses)
    {
        _responses = new Queue<string>(jsonResponses);
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        RequestedUrls.Add(request.RequestUri!.ToString());
        string body = _responses.Count > 0 ? _responses.Dequeue() : _responses.Count == 0 ? "{}" : _responses.Peek();
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body),
        };
        return Task.FromResult(response);
    }
}
