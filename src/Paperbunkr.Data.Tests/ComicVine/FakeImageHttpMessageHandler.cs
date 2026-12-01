using System.Net;

namespace Paperbunkr.Data.Tests.ComicVine;

internal sealed class FakeImageHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<string, byte[]> _bytesFor;

    public FakeImageHttpMessageHandler(byte[] bytes)
    {
        _bytesFor = _ => bytes;
    }

    public FakeImageHttpMessageHandler(Func<string, byte[]> bytesFor)
    {
        _bytesFor = bytesFor;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(_bytesFor(request.RequestUri!.ToString())),
        };
        return Task.FromResult(response);
    }
}
