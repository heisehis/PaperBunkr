using Paperbunkr.Plugins.Abstractions.Native;

namespace MinimalNative;

public sealed class MinimalNativePlugin : INativePluginModule
{
    private bool _initialized;

    public void Initialize(INativePluginEnvironment environment)
    {
        _initialized = true;
    }

    public void RegisterCommands(INativeCommandRegistrar registrar)
    {
        registrar.OnStartup("minimal-native.startup", "Minimal Native Startup",
            _ => Task.FromResult<object?>("native-startup-ran"));

        registrar.OnStartup("minimal-native.was-initialized", "Was Initialized",
            _ => Task.FromResult<object?>(_initialized));

        registrar.OnLibrary("minimal-native.count-books", "Count Selected Books",
            (_, books) => Task.FromResult<object?>(books.Count));
    }
}
