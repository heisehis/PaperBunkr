namespace Paperbunkr.Plugins;

internal static class PluginSandboxDenylist
{
    public static readonly string[] AssemblyPrefixes =
    {
        "Microsoft.EntityFrameworkCore", "Microsoft.Data.Sqlite", "SQLitePCLRaw",
    };

    public static bool IsDenied(string assemblyName) =>
        AssemblyPrefixes.Any(p => assemblyName.StartsWith(p, StringComparison.OrdinalIgnoreCase));
}
