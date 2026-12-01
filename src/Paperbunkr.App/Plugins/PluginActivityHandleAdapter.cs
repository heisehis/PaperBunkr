using System.Threading;
using Paperbunkr.App.Services;
using Paperbunkr.Plugins.Abstractions.Native;

namespace Paperbunkr.App.Plugins;

internal sealed class PluginActivityHandleAdapter : IPluginActivityHandle
{
    private readonly IActivityJobHandle _inner;

    public PluginActivityHandleAdapter(IActivityJobHandle inner)
    {
        _inner = inner;
    }

    public CancellationToken CancellationToken => _inner.CancellationToken;

    public void Report(int done, int total, string? detail = null) => _inner.Report(done, total, detail);

    public void Report(string detail) => _inner.Report(detail);

    public void Succeed(string summary) => _inner.Succeed(summary);

    public void Fail(string summary) => _inner.Fail(summary);

    public void Dispose() => _inner.Dispose();
}
