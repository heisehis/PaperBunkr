using Paperbunkr.Data.Entities;
using Paperbunkr.Plugins.Abstractions.Native;
using Paperbunkr.Plugins.Hooks;

namespace Paperbunkr.Plugins.Native;

internal sealed class NativeCommandRegistrar : INativeCommandRegistrar
{
    private readonly string _pluginKey;
    private readonly List<NativeCommand> _commands = new();

    public NativeCommandRegistrar(string pluginKey)
    {
        _pluginKey = pluginKey;
    }

    public IReadOnlyList<NativeCommand> Commands => _commands;

    public void OnStartup(
        string key,
        string name,
        Func<INativePluginEnvironment, Task<object?>> handler,
        string? description = null)
    {
        _commands.Add(new NativeCommand(globals => handler((INativePluginEnvironment)globals.Environment))
        {
            PluginKey = _pluginKey,
            Hook = PluginHooks.Startup,
            Key = key,
            Name = name,
            Description = description,
        });
    }

    public void OnLibrary(
        string key,
        string name,
        Func<INativePluginEnvironment, IReadOnlyList<Issue>, Task<object?>> handler,
        string? description = null,
        bool confirmWrites = false,
        string? shortcut = null)
    {
        _commands.Add(new NativeCommand(globals =>
        {
            var books = ((BooksHookGlobals)globals).Books;
            return handler((INativePluginEnvironment)globals.Environment, books);
        })
        {
            PluginKey = _pluginKey,
            Hook = PluginHooks.Library,
            Key = key,
            Name = name,
            Description = description,
            Shortcut = shortcut,
            ConfirmWrites = confirmWrites,
        });
    }
}
