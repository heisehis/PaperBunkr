using Paperbunkr.Data.Entities;

namespace Paperbunkr.Plugins.Abstractions.Native;

public interface INativeCommandRegistrar
{
    void OnStartup(
        string key,
        string name,
        Func<INativePluginEnvironment, Task<object?>> handler,
        string? description = null);

    void OnLibrary(
        string key,
        string name,
        Func<INativePluginEnvironment, IReadOnlyList<Issue>, Task<object?>> handler,
        string? description = null,
        bool confirmWrites = false,
        string? shortcut = null);
}
