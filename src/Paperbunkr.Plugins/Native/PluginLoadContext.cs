using System.Reflection;
using System.Runtime.Loader;
using Paperbunkr.Plugins.Abstractions.Native;

namespace Paperbunkr.Plugins.Native;

public sealed class PluginLoadContext : AssemblyLoadContext
{
    private readonly AssemblyDependencyResolver _resolver;

    public PluginLoadContext(string pluginAssemblyPath) : base(isCollectible: false)
    {
        _resolver = new AssemblyDependencyResolver(pluginAssemblyPath);
    }

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        if (Default.Assemblies.Any(a => a.GetName().Name == assemblyName.Name))
        {
            return null;
        }

        string? assemblyPath = _resolver.ResolveAssemblyToPath(assemblyName);
        return assemblyPath is not null ? LoadFromAssemblyPath(assemblyPath) : null;
    }

    protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
    {
        string? libraryPath = _resolver.ResolveUnmanagedDllToPath(unmanagedDllName);
        return libraryPath is not null ? LoadUnmanagedDllFromPath(libraryPath) : IntPtr.Zero;
    }

    public static (INativePluginModule Module, IReadOnlyList<NativeCommand> Commands) LoadPlugin(
        string assemblyPath, string pluginKey, INativePluginEnvironment environment)
    {
        var context = new PluginLoadContext(assemblyPath);
        Assembly assembly = context.LoadFromAssemblyPath(assemblyPath);

        var moduleTypes = assembly.GetTypes()
            .Where(t => typeof(INativePluginModule).IsAssignableFrom(t) && !t.IsAbstract && !t.IsInterface)
            .ToList();

        if (moduleTypes.Count != 1)
        {
            throw new InvalidOperationException(
                $"Expected exactly one INativePluginModule implementation in '{assemblyPath}', found {moduleTypes.Count}.");
        }

        var module = (INativePluginModule)Activator.CreateInstance(moduleTypes[0])!;
        module.Initialize(environment);

        var registrar = new NativeCommandRegistrar(pluginKey);
        module.RegisterCommands(registrar);

        return (module, registrar.Commands);
    }
}
