using Paperbunkr.Plugins.Hooks;

namespace Paperbunkr.Plugins.Native;

public sealed class NativeCommand : Command
{
    private readonly Func<PluginGlobals, Task<object?>> _handler;

    public NativeCommand(Func<PluginGlobals, Task<object?>> handler)
    {
        _handler = handler;
    }

    protected override Task<object?> OnInvokeAsync(PluginGlobals globals) => _handler(globals);
}
