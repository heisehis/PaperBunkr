namespace Paperbunkr.Plugins.Abstractions.Native;

public interface INativePluginModule
{
    void Initialize(INativePluginEnvironment environment);

    void RegisterCommands(INativeCommandRegistrar registrar);
}
