using Paperbunkr.Plugins.Abstractions.Native;

namespace ThrowingNative;

public sealed class ThrowingNativePlugin : INativePluginModule
{
    public ThrowingNativePlugin()
    {
        throw new InvalidOperationException("Simulated native plugin load failure.");
    }

    public void Initialize(INativePluginEnvironment environment)
    {
    }

    public void RegisterCommands(INativeCommandRegistrar registrar)
    {
    }
}
