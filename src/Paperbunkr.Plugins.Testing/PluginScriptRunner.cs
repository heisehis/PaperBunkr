using Paperbunkr.Plugins.Hooks;

namespace Paperbunkr.Plugins.Testing;

public sealed class PluginScriptRunner
{
    public PluginScriptRunner(string pluginFolder, FakePluginEnvironment? environment = null)
    {
        Environment = environment ?? new FakePluginEnvironment();
        string folder = Path.GetFullPath(pluginFolder);

        Root = Path.Combine(Path.GetTempPath(), "paperbunkr-plugin-runner-" + Guid.NewGuid().ToString("N"));
        CopyDirectory(folder, Path.Combine(Root, Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar))));
        Engine.Discover(Root, Environment);
    }

    public PluginEngine Engine { get; } = new();

    public FakePluginEnvironment Environment { get; }

    public string Root { get; }

    public string? Problem =>
        Engine.PackageApiInfo.Values.Select(i => i.BlockedReason).FirstOrDefault(r => r is not null)
        ?? Engine.AllCommands.FirstOrDefault(c => c.IsBroken)?.CompileError;

    public async Task<object?> RunAsync<TGlobals>(string commandKey, Func<IPluginEnvironment, TGlobals> globals)
        where TGlobals : PluginGlobals
    {
        Command command = Engine.AllCommands.FirstOrDefault(c => c.Key == commandKey)
            ?? throw new InvalidOperationException($"No command '{commandKey}' was discovered. {Problem}");
        if (command.IsBroken)
        {
            throw new InvalidOperationException($"Command '{commandKey}' didn't compile: {command.CompileError}");
        }

        return await command.InvokeAsync(globals(command.Environment ?? Environment)).ConfigureAwait(false);
    }

    private static void CopyDirectory(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from))
        {
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        }

        foreach (string dir in Directory.GetDirectories(from))
        {
            string name = Path.GetFileName(dir);
            if (name is "bin" or "obj")
            {
                continue;
            }

            CopyDirectory(dir, Path.Combine(to, name));
        }
    }
}
