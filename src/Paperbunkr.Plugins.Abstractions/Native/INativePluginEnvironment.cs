using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Plugins.Abstractions.Native;

public interface INativePluginEnvironment : IPluginEnvironment
{
    Func<PaperbunkrDbContext> CreateDbContext { get; }

    Func<ActivityJobKind, string, bool, IPluginActivityHandle> StartActivityJob { get; }
}

public interface IPluginActivityHandle : IDisposable
{
    CancellationToken CancellationToken { get; }

    void Report(int done, int total, string? detail = null);

    void Report(string detail);

    void Succeed(string summary);

    void Fail(string summary);
}
