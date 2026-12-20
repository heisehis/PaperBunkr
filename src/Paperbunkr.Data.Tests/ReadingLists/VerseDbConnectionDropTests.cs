using System.Net;
using System.Text;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.ReadingLists.Sources;

namespace Paperbunkr.Data.Tests.ReadingLists;

public class VerseDbConnectionDropTests
{
    private sealed class Dropping(int failures) : HttpMessageHandler
    {
        public int Sends { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            ++Sends <= failures
                ? throw new HttpRequestException("connection reset")
                : Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"data\":[]}", Encoding.UTF8, "application/json") });
    }

    private static VerseDbReadingListSource Source(HttpMessageHandler handler) =>
        new(new VerseDbClient(new HttpClient(handler), "drop-test-token-" + Guid.NewGuid()));

    [Fact]
    public async Task Search_RetriesOnce_AfterADroppedConnection()
    {
        var handler = new Dropping(1);

        Assert.Empty(await Source(handler).SearchAsync("crisis", CancellationToken.None));
        Assert.Equal(2, handler.Sends);
    }

    [Fact]
    public async Task Search_ReportsAReadingListError_WhenVerseDbStaysUnreachable()
    {
        var error = await Assert.ThrowsAsync<ReadingListSourceException>(() => Source(new Dropping(10)).SearchAsync("crisis", CancellationToken.None));

        Assert.Equal("VerseDB could not be reached.", error.Message);
    }
}
