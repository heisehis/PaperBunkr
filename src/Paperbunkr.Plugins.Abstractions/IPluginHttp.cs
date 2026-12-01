namespace Paperbunkr.Plugins;

public sealed class PluginNetworkException : Exception
{
    public PluginNetworkException(string message) : base(message)
    {
    }
}

public interface IPluginHttp
{
    Task<string> GetStringAsync(string url, CancellationToken cancellationToken = default);

    Task<byte[]> GetBytesAsync(string url, CancellationToken cancellationToken = default);

    Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken = default);
}

public sealed class UnavailablePluginHttp : IPluginHttp
{
    public static UnavailablePluginHttp Instance { get; } = new();

    private static PluginNetworkException Refused() => new("Environment.Http needs Plugin API 4.5.");

    public Task<string> GetStringAsync(string url, CancellationToken cancellationToken = default) => Task.FromException<string>(Refused());

    public Task<byte[]> GetBytesAsync(string url, CancellationToken cancellationToken = default) => Task.FromException<byte[]>(Refused());

    public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken = default) => Task.FromException<HttpResponseMessage>(Refused());
}
